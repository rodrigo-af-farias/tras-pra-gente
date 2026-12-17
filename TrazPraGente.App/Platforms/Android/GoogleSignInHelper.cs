using Android.App;
using Android.Content;
using Android.Gms.Auth.Api.SignIn;
using Android.Gms.Common.Apis;
using Android.Gms.Extensions;
using Firebase.Auth;

namespace TrazPraGente.App.Platforms.Android;

/// <summary>
/// Executa o fluxo nativo de Google Sign-In no Android e troca o ID Token do Google
/// por uma sessão autenticada no Firebase Auth.
/// </summary>
public static class GoogleSignInHelper
{
    private const int GoogleSignInRequestCode = 9001;

    // Web Client ID (client_type: 3) do projeto Firebase traz-pra-gente (google-services.json).
    private const string FirebaseWebClientId = "430933091192-0i631g0kmnbud44hdeeirojuqlfljo3t.apps.googleusercontent.com";

    private static TaskCompletionSource<string>? _idTokenTcs;

    public static async Task<IAuthResult> SignInWithGoogleAsync(CancellationToken cancellationToken = default)
    {
        var activity = Platform.CurrentActivity
            ?? throw new InvalidOperationException("Atividade Android atual indisponível para iniciar o login.");

        var gso = new GoogleSignInOptions.Builder(GoogleSignInOptions.DefaultSignIn)
            .RequestIdToken(FirebaseWebClientId)
            .RequestEmail()
            .Build();

        var googleClient = GoogleSignIn.GetClient(activity, gso);

        _idTokenTcs?.TrySetCanceled();
        _idTokenTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var reg = cancellationToken.Register(() => _idTokenTcs?.TrySetCanceled(cancellationToken));

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            activity.StartActivityForResult(googleClient.SignInIntent, GoogleSignInRequestCode);
        });

        var idToken = await _idTokenTcs.Task;
        var credential = GoogleAuthProvider.GetCredential(idToken, null);
        return await FirebaseAuth.Instance.SignInWithCredentialAsync(credential);
    }

    public static async Task SignOutGoogleAsync()
    {
        var activity = Platform.CurrentActivity;
        if (activity is null)
        {
            return;
        }

        try
        {
            var gso = new GoogleSignInOptions.Builder(GoogleSignInOptions.DefaultSignIn)
                .RequestIdToken(FirebaseWebClientId)
                .RequestEmail()
                .Build();

            var googleClient = GoogleSignIn.GetClient(activity, gso);
            await googleClient.SignOutAsync();
        }
        catch
        {
            // Ignora falha ao deslogar do cache do Google Play Services.
        }
    }

    public static void HandleActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != GoogleSignInRequestCode || _idTokenTcs is null)
        {
            return;
        }

        if (data is null)
        {
            _idTokenTcs.TrySetException(new InvalidOperationException("Login com Google cancelado."));
            return;
        }

        try
        {
            var task = GoogleSignIn.GetSignedInAccountFromIntent(data);
            var account = task.GetResult(Java.Lang.Class.FromType(typeof(ApiException))) as GoogleSignInAccount;

            if (string.IsNullOrWhiteSpace(account?.IdToken))
            {
                _idTokenTcs.TrySetException(new InvalidOperationException(
                    "Não foi possível obter o token Google. Verifique se o SHA-1 de debug está cadastrado no Firebase Console."));
                return;
            }

            _idTokenTcs.TrySetResult(account.IdToken);
        }
        catch (ApiException ex)
        {
            var detalhe = ex.StatusCode switch
            {
                12501 => "Login com Google cancelado.",
                10 => "Erro de configuração SHA-1 no Firebase Console (código 10). Cadastre o SHA-1 de debug no Firebase Console e aguarde 1 minuto.",
                12500 => "Erro de configuração OAuth no Firebase/Google Cloud (código 12500). Verifique o e-mail de suporte na Tela de Consentimento OAuth.",
                _ => $"Falha no Google Sign-In (código {ex.StatusCode}: {ex.Message})."
            };

            _idTokenTcs.TrySetException(new InvalidOperationException(detalhe, ex));
        }
        catch (Exception ex)
        {
            _idTokenTcs.TrySetException(new InvalidOperationException("Erro ao processar retorno do Google Sign-In.", ex));
        }
    }
}
