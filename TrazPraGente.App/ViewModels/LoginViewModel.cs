using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.DTOs;

namespace TrazPraGente.App.ViewModels;

public sealed partial class LoginViewModel(
    IFirebaseAuthService authService,
    IApiService apiService,
    IUserSessionService sessionService,
    IPushService pushService,
    ISignalRService signalRService) : BaseViewModel
{
    public bool MostrarBotaoApple => DeviceInfo.Current.Platform == DevicePlatform.iOS;

    [RelayCommand]
    private async Task VerificarSessaoAsync()
    {
        if (!authService.IsAuthenticated || authService.CurrentUser is null)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            await SincronizarENavegarAsync(authService.CurrentUser);
        });
    }

    [RelayCommand]
    private async Task EntrarComGoogleAsync()
    {
        await RunSafeAsync(async () =>
        {
            var user = await authService.SignInWithGoogleAsync();
            await SincronizarENavegarAsync(user);
        });
    }

    [RelayCommand]
    private async Task EntrarComAppleAsync()
    {
        await RunSafeAsync(async () =>
        {
            var user = await authService.SignInWithAppleAsync();
            await SincronizarENavegarAsync(user);
        });
    }

    private async Task SincronizarENavegarAsync(AuthUserInfo user)
    {
        var perfil = await apiService.SincronizarUsuarioAsync(new SincronizarUsuarioRequest
        {
            Nome = user.Nome,
            Email = user.Email
        });

        sessionService.DefinirUsuario(perfil);
        _ = pushService.RegistrarTokenAsync();
        _ = signalRService.ConectarAsync();

        await Shell.Current.GoToAsync("//HomePage");
    }
}
