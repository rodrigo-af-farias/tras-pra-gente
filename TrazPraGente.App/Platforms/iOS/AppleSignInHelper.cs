using Firebase.Auth;

namespace TrazPraGente.App.Platforms.iOS;

/// <summary>
/// Executa o fluxo nativo "Sign in with Apple" no iOS e troca o IdToken da Apple
/// por uma sessão autenticada no Firebase Auth.
/// </summary>
public static class AppleSignInHelper
{
    public static async Task<AuthDataResult> SignInWithAppleAsync(CancellationToken cancellationToken = default)
    {
        var result = await AppleSignInAuthenticator.AuthenticateAsync(new AppleSignInAuthenticator.Options
        {
            IncludeEmailScope = true,
            IncludeFullNameScope = true
        });

        if (string.IsNullOrWhiteSpace(result?.IdToken))
        {
            throw new InvalidOperationException("Não foi possível obter o token de autenticação da Apple.");
        }

        var auth = Auth.DefaultInstance
            ?? throw new InvalidOperationException("Firebase Auth iOS não foi inicializado.");

        var credential = OAuthProvider.GetCredential("apple.com", result.IdToken, null);
        return await auth.SignInWithCredentialAsync(credential);
    }
}
