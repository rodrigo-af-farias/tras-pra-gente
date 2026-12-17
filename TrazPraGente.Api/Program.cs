using System.Security.Claims;
using System.Threading.RateLimiting;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TrazPraGente.Api.Configuration;
using TrazPraGente.Api.Data;
using TrazPraGente.Api.Hubs;
using TrazPraGente.Api.Middleware;
using TrazPraGente.Api.Services;
using TrazPraGente.Shared.Constants;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection não configurada.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3)));

builder.Services.Configure<FirebaseOptions>(
    builder.Configuration.GetSection(FirebaseOptions.SectionName));

var firebaseOptions = builder.Configuration
    .GetSection(FirebaseOptions.SectionName)
    .Get<FirebaseOptions>() ?? new FirebaseOptions();

if (FirebaseApp.DefaultInstance is null)
{
    if (!string.IsNullOrWhiteSpace(firebaseOptions.CredentialsJson))
    {
        var rawJson = firebaseOptions.CredentialsJson.Trim();
        if (!rawJson.StartsWith('{'))
        {
            rawJson = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(rawJson));
        }

        var credential = CredentialFactory
            .FromJson<ServiceAccountCredential>(rawJson)
            .ToGoogleCredential();

        FirebaseApp.Create(new AppOptions
        {
            Credential = credential,
            ProjectId = string.IsNullOrWhiteSpace(firebaseOptions.ProjectId) ? null : firebaseOptions.ProjectId
        });
    }
    else if (!string.IsNullOrWhiteSpace(firebaseOptions.CredentialsPath) && File.Exists(firebaseOptions.CredentialsPath))
    {
        var credential = CredentialFactory
            .FromFile<ServiceAccountCredential>(firebaseOptions.CredentialsPath)
            .ToGoogleCredential();

        FirebaseApp.Create(new AppOptions
        {
            Credential = credential,
            ProjectId = string.IsNullOrWhiteSpace(firebaseOptions.ProjectId) ? null : firebaseOptions.ProjectId
        });
    }
    else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS")))
    {
        FirebaseApp.Create(new AppOptions
        {
            Credential = GoogleCredential.GetApplicationDefault(),
            ProjectId = string.IsNullOrWhiteSpace(firebaseOptions.ProjectId) ? null : firebaseOptions.ProjectId
        });
    }
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        if (!string.IsNullOrWhiteSpace(firebaseOptions.ProjectId))
        {
            var authority = $"https://securetoken.google.com/{firebaseOptions.ProjectId}";
            options.Authority = authority;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = authority,
                ValidateAudience = true,
                ValidAudience = firebaseOptions.ProjectId,
                ValidateLifetime = true,
                NameClaimType = "user_id"
            };
        }

        // Permite envio do JWT via query string (?access_token=...) para conexões WebSocket/SSE do SignalR.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments(SignalRConstants.PedidoHubRoute))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IFcmPushService, FcmPushService>();
builder.Services.AddSignalR();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Muitas requisições",
                Detail = "Limite temporário de requisições atingido. Aguarde alguns segundos e tente novamente."
            },
            cancellationToken);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var partitionKey = httpContext.User.FindFirstValue("user_id")
            ?? httpContext.User.FindFirstValue("sub")
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: partitionKey,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
    Console.WriteLine("Migrations aplicadas com sucesso!");
    return;
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/health", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
    {
        bool databaseConnected;
        try
        {
            databaseConnected = await dbContext.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            databaseConnected = false;
        }

        var payload = new
        {
            status = databaseConnected ? "healthy" : "degraded",
            database = databaseConnected ? "connected" : "unavailable",
            utcNow = DateTime.UtcNow
        };

        return databaseConnected
            ? Results.Ok(payload)
            : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
    })
    .AllowAnonymous();

app.MapControllers();
app.MapHub<PedidoHub>(SignalRConstants.PedidoHubRoute);

app.Run();

public partial class Program;
