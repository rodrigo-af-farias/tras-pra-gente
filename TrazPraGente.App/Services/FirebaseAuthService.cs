#if ANDROID || IOS
using Plugin.Firebase.Auth;
#endif

namespace TrazPraGente.App.Services;

/// <summary>
/// Serviço de autenticação via Firebase Auth (Google no Android; Apple + Google no iOS).
/// </summary>
public sealed class FirebaseAuthService : IFirebaseAuthService
{
#if ANDROID || IOS
    private static IFirebaseAuth Auth => CrossFirebaseAuth.Current;

    public bool IsAuthenticated => Auth.CurrentUser is not null;

    public AuthUserInfo? CurrentUser => Auth.CurrentUser is null
        ? null
        : new AuthUserInfo(
            Auth.CurrentUser.Uid,
            string.IsNullOrWhiteSpace(Auth.CurrentUser.DisplayName) ? "Usuário" : Auth.CurrentUser.DisplayName,
            Auth.CurrentUser.Email);

    public async Task<AuthUserInfo> SignInWithGoogleAsync(CancellationToken cancellationToken = default)
    {
        // Plugin.Firebase.Auth 5.x delega a obtenção do credential/ID token do Google ao fluxo OAuth nativo
        // (configurado após adicionar google-services.json / GoogleService-Info.plist na Fase 5).
        if (Auth.CurrentUser is not null)
        {
            return CurrentUser!;
        }

        await Task.CompletedTask;
        throw new InvalidOperationException(
            "Configure o google-services.json (Android) / GoogleService-Info.plist (iOS) e o Web Client ID do Google no Firebase Console para concluir o login.");
    }

    public async Task<AuthUserInfo> SignInWithAppleAsync(CancellationToken cancellationToken = default)
    {
#if IOS
        var result = await AppleSignInAuthenticator.AuthenticateAsync(new AppleSignInAuthenticator.Options
        {
            IncludeEmailScope = true,
            IncludeFullNameScope = true
        });

        if (string.IsNullOrWhiteSpace(result?.IdToken))
        {
            throw new InvalidOperationException("Não foi possível obter o token de autenticação da Apple.");
        }

        // Após configurar GoogleService-Info.plist na Fase 5, trocar o IdToken da Apple por credencial Firebase.
        if (Auth.CurrentUser is not null)
        {
            return CurrentUser!;
        }

        throw new InvalidOperationException(
            "Token Apple obtido. Configure o GoogleService-Info.plist (Fase 5) para vincular ao Firebase Auth.");
#else
        await Task.CompletedTask;
        throw new PlatformNotSupportedException("Sign in with Apple está disponível apenas no iOS.");
#endif
    }

    public async Task<string?> GetIdTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        if (Auth.CurrentUser is null)
        {
            return null;
        }

        var tokenResult = await Auth.CurrentUser.GetIdTokenResultAsync(forceRefresh);
        return tokenResult?.Token;
    }

    public Task SignOutAsync() => Auth.SignOutAsync();
#else
    private AuthUserInfo? _desktopUser;

    public bool IsAuthenticated => _desktopUser is not null;
    public AuthUserInfo? CurrentUser => _desktopUser;

    public Task<AuthUserInfo> SignInWithGoogleAsync(CancellationToken cancellationToken = default)
    {
        throw new PlatformNotSupportedException(
            "O login nativo com Firebase Google/Apple requer execução em Android ou iOS.");
    }

    public Task<AuthUserInfo> SignInWithAppleAsync(CancellationToken cancellationToken = default)
    {
        throw new PlatformNotSupportedException(
            "Sign in with Apple requer execução em iOS.");
    }

    public Task<string?> GetIdTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    public Task SignOutAsync()
    {
        _desktopUser = null;
        return Task.CompletedTask;
    }
#endif
}
