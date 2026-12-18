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
#if ANDROID || IOS
    private bool _tokenListenerRegistrado;
#endif

    public async Task<string?> RegistrarTokenAsync(CancellationToken cancellationToken = default)
    {
#if ANDROID || IOS
        try
        {
#if ANDROID
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    var status = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
                    if (status != PermissionStatus.Granted)
                    {
                        await Permissions.RequestAsync<Permissions.PostNotifications>();
                    }
                });
            }
#endif
            if (!_tokenListenerRegistrado)
            {
                _tokenListenerRegistrado = true;
                CrossFirebaseCloudMessaging.Current.TokenChanged += async (_, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Token))
                    {
                        try
                        {
                            await apiService.AtualizarFcmTokenAsync(e.Token);
#if ANDROID
                            Android.Util.Log.Info("TrazPraGente.Push", $"FCM TokenChanged sincronizado (len={e.Token.Length}).");
#endif
                        }
                        catch (Exception ex)
                        {
#if ANDROID
                            Android.Util.Log.Warn("TrazPraGente.Push", $"Erro ao sincronizar TokenChanged: {ex.Message}");
#endif
                        }
                    }
                };
            }

            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

            if (!string.IsNullOrWhiteSpace(token))
            {
                await apiService.AtualizarFcmTokenAsync(token, cancellationToken);
#if ANDROID
                Android.Util.Log.Info("TrazPraGente.Push", $"FCM token sincronizado com sucesso (len={token.Length}).");
#endif
                return token;
            }
#if ANDROID
            Android.Util.Log.Warn("TrazPraGente.Push", "GetTokenAsync retornou vazio.");
#endif
        }
        catch (Exception ex)
        {
#if ANDROID
            Android.Util.Log.Error("TrazPraGente.Push", $"Falha ao registrar FCM token: {ex}");
#endif
        }
#else
        _ = apiService;
        await Task.CompletedTask;
#endif
        return null;
    }
}
