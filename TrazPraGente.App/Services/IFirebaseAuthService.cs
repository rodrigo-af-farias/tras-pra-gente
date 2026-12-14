namespace TrazPraGente.App.Services;

public sealed record AuthUserInfo(
    string FirebaseUid,
    string Nome,
    string? Email);

public interface IFirebaseAuthService
{
    bool IsAuthenticated { get; }
    AuthUserInfo? CurrentUser { get; }

    Task<AuthUserInfo> SignInWithGoogleAsync(CancellationToken cancellationToken = default);
    Task<AuthUserInfo> SignInWithAppleAsync(CancellationToken cancellationToken = default);
    Task<string?> GetIdTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);
    Task SignOutAsync();
}
