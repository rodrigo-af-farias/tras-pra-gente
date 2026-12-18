using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using TrazPraGente.App.Services;
using TrazPraGente.App.ViewModels;
using TrazPraGente.App.Views;

namespace TrazPraGente.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureLifecycleEvents(events =>
            {
#if ANDROID
                events.AddAndroid(android => android.OnCreate((activity, _) =>
                    Plugin.Firebase.Core.Platforms.Android.CrossFirebase.Initialize(
                        activity,
                        () => Platform.CurrentActivity ?? activity)));
#elif IOS
                events.AddiOS(iOS => iOS.FinishedLaunching((_, _) =>
                {
                    Plugin.Firebase.Core.Platforms.iOS.CrossFirebase.Initialize();
                    return false;
                }));
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // Services
        builder.Services.AddSingleton<IFirebaseAuthService, FirebaseAuthService>();
        builder.Services.AddSingleton<IUserSessionService, UserSessionService>();
        builder.Services.AddSingleton<ISignalRService, SignalRService>();
        builder.Services.AddSingleton<IPushService, PushService>();
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<IPendingInviteService, PendingInviteService>();
        builder.Services.AddTransient<AuthenticatedHttpHandler>();

        builder.Services.AddSingleton<IApiService>(sp =>
        {
            var handler = sp.GetRequiredService<AuthenticatedHttpHandler>();
#if DEBUG
            handler.InnerHandler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            };
#else
            handler.InnerHandler = new HttpClientHandler();
#endif
            var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri(AppConfiguration.ApiBaseUrl),
                Timeout = TimeSpan.FromSeconds(75)
            };

            return new ApiService(httpClient);
        });

        // ViewModels
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddTransient<NovoPedidoViewModel>();
        builder.Services.AddTransient<MercadoViewModel>();
        builder.Services.AddTransient<ContatosViewModel>();
        builder.Services.AddTransient<GrupoDetalheViewModel>();
        builder.Services.AddTransient<PerfilViewModel>();
        builder.Services.AddTransient<HistoricoViewModel>();

        // Pages
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<NovoPedidoPage>();
        builder.Services.AddTransient<MercadoPage>();
        builder.Services.AddTransient<ContatosPage>();
        builder.Services.AddTransient<GrupoDetalhePage>();
        builder.Services.AddTransient<PerfilPage>();
        builder.Services.AddTransient<HistoricoPage>();

        return builder.Build();
    }
}
