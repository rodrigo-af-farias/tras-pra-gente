#if ANDROID || IOS
using Plugin.Firebase.CloudMessaging;
#endif

namespace TrazPraGente.App.Services;

public interface IPushService
{
    Task<string?> RegistrarTokenAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Gerencia o registro do token FCM no dispositivo móvel e o sincroniza com a API.
/// </summary>
public sealed class PushService(IApiService apiService) : IPushService
{
    public async Task<string?> RegistrarTokenAsync(CancellationToken cancellationToken = default)
    {
#if ANDROID || IOS
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

            if (!string.IsNullOrWhiteSpace(token))
            {
                await apiService.AtualizarFcmTokenAsync(token, cancellationToken);
                return token;
            }
        }
        catch
        {
            // Falha silenciosa no registro de push para não bloquear o uso do app.
        }
#else
        _ = apiService;
        await Task.CompletedTask;
#endif
        return null;
    }
}
