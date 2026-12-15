#if ANDROID || IOS
using Plugin.Firebase.Auth;
#endif
#if ANDROID
using TrazPraGente.App.Platforms.Android;
#elif IOS
using TrazPraGente.App.Platforms.iOS;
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
#if ANDROID
        var authResult = await GoogleSignInHelper.SignInWithGoogleAsync(cancellationToken);
        var firebaseUser = authResult.User
            ?? throw new InvalidOperationException("Não foi possível obter os dados do usuário autenticado.");

        return new AuthUserInfo(
            firebaseUser.Uid,
            string.IsNullOrWhiteSpace(firebaseUser.DisplayName) ? "Usuário" : firebaseUser.DisplayName,
            firebaseUser.Email);
#else
        if (Auth.CurrentUser is not null)
        {
            return CurrentUser!;
        }

        await Task.CompletedTask;
        throw new InvalidOperationException(
            "Para login com Google no iOS, utilize 'Continuar com Apple' ou adicione o SDK nativo GoogleSignIn no build macOS.");
#endif
    }

    public async Task<AuthUserInfo> SignInWithAppleAsync(CancellationToken cancellationToken = default)
    {
#if IOS
        var authResult = await AppleSignInHelper.SignInWithAppleAsync(cancellationToken);
        var firebaseUser = authResult.User
            ?? throw new InvalidOperationException("Não foi possível obter os dados do usuário Apple.");

        return new AuthUserInfo(
            firebaseUser.Uid,
            string.IsNullOrWhiteSpace(firebaseUser.DisplayName) ? "Usuário Apple" : firebaseUser.DisplayName,
            firebaseUser.Email);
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

    public async Task SignOutAsync()
    {
#if ANDROID
        await GoogleSignInHelper.SignOutGoogleAsync();
#endif
        await Auth.SignOutAsync();
    }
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
