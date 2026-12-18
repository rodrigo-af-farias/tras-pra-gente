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

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Falha ao aplicar migrations pendentes na inicialização da API.");
    }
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

app.MapGet("/convite/{token}", async (string token, AppDbContext dbContext, CancellationToken cancellationToken) =>
    {
        var tokenLimpo = token.Trim();
        var convite = await dbContext.ConvitesLink
            .AsNoTracking()
            .Include(c => c.CriadoPor)
            .FirstOrDefaultAsync(c => c.Token == tokenLimpo, cancellationToken);

        var valido = convite is not null
            && !convite.Revogado
            && convite.ExpiraEm > DateTime.UtcNow
            && convite.UsosAtuais < convite.MaxUsos;

        var deepLink = $"trazpragente://convite?token={Uri.EscapeDataString(tokenLimpo)}";
        var nomeHtml = System.Net.WebUtility.HtmlEncode(convite?.CriadoPor.Nome ?? "Um contato");

        var html = valido
            ? $$"""
              <!DOCTYPE html>
              <html lang="pt-BR">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>Convite — Traz pra Gente</title>
                <style>
                  body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #0f172a; color: #f8fafc; margin: 0; display: flex; min-height: 100vh; align-items: center; justify-content: center; padding: 20px; }
                  .card { background: #1e293b; border: 1px solid #334155; border-radius: 20px; max-width: 420px; width: 100%; padding: 28px; text-align: center; }
                  h1 { font-size: 24px; margin: 12px 0 8px; }
                  p { color: #94a3b8; font-size: 15px; line-height: 1.5; }
                  .btn { display: inline-block; margin-top: 20px; background: #10b981; color: #fff; text-decoration: none; font-weight: 700; padding: 14px 24px; border-radius: 14px; font-size: 16px; }
                </style>
                <script>window.onload = function() { window.location.href = '{{deepLink}}'; };</script>
              </head>
              <body>
                <div class="card">
                  <div style="font-size:44px;">🛒</div>
                  <h1>Traz pra Gente</h1>
                  <p><strong>{{nomeHtml}}</strong> enviou um link para vocês se conectarem no app.</p>
                  <a class="btn" href="{{deepLink}}">Abrir no Traz pra Gente</a>
                  <p style="font-size:13px;margin-top:18px;">Ao abrir o app, seu pedido de conexão será enviado para aceite.</p>
                </div>
              </body>
              </html>
              """
            : """
              <!DOCTYPE html>
              <html lang="pt-BR">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>Convite indisponível — Traz pra Gente</title>
                <style>
                  body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #0f172a; color: #f8fafc; margin: 0; display: flex; min-height: 100vh; align-items: center; justify-content: center; padding: 20px; }
                  .card { background: #1e293b; border: 1px solid #334155; border-radius: 20px; max-width: 420px; width: 100%; padding: 28px; text-align: center; }
                  h1 { font-size: 22px; margin: 12px 0 8px; }
                  p { color: #94a3b8; font-size: 15px; line-height: 1.5; }
                </style>
              </head>
              <body>
                <div class="card">
                  <div style="font-size:40px;">⏱️</div>
                  <h1>Link indisponível</h1>
                  <p>Este link de convite expirou, já foi utilizado ou foi revogado. Peça um novo link para seu contato.</p>
                </div>
              </body>
              </html>
              """;

        return Results.Content(html, "text/html; charset=utf-8");
    })
    .AllowAnonymous();

app.MapControllers();
app.MapHub<PedidoHub>(SignalRConstants.PedidoHubRoute);

app.Run();

public partial class Program;
