using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.App.Views;

namespace TrazPraGente.App.ViewModels;

public sealed partial class PerfilViewModel(
    IApiService apiService,
    IUserSessionService sessionService,
    IFirebaseAuthService authService,
    ISignalRService signalRService,
    IThemeService themeService) : BaseViewModel
{
    [ObservableProperty]
    private string _nome = "Usuário";

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _codigoContato = "---";

    [ObservableProperty]
    private string _planoTexto = "Plano Gratuito";

    [ObservableProperty]
    private string? _mensagemSucesso;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTemaSistema))]
    [NotifyPropertyChangedFor(nameof(IsTemaClaro))]
    [NotifyPropertyChangedFor(nameof(IsTemaEscuro))]
    [NotifyPropertyChangedFor(nameof(SistemaBg))]
    [NotifyPropertyChangedFor(nameof(SistemaTextColor))]
    [NotifyPropertyChangedFor(nameof(ClaroBg))]
    [NotifyPropertyChangedFor(nameof(ClaroTextColor))]
    [NotifyPropertyChangedFor(nameof(EscuroBg))]
    [NotifyPropertyChangedFor(nameof(EscuroTextColor))]
    private AppTheme _temaSelecionado = themeService.TemaAtual;

    public bool TemMensagemSucesso => !string.IsNullOrWhiteSpace(MensagemSucesso);
    public bool IsTemaSistema => TemaSelecionado == AppTheme.Unspecified;
    public bool IsTemaClaro => TemaSelecionado == AppTheme.Light;
    public bool IsTemaEscuro => TemaSelecionado == AppTheme.Dark;

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color ActiveBg => IsDark ? Color.FromArgb("#B8501A") : Color.FromArgb("#C85A17");
    private static Color InactiveBg => IsDark ? Color.FromArgb("#1E1E1E") : Colors.White;
    private static Color InactiveText => IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#71717A");

    public Color SistemaBg => IsTemaSistema ? ActiveBg : InactiveBg;
    public Color SistemaTextColor => IsTemaSistema ? Colors.White : InactiveText;
    public Color ClaroBg => IsTemaClaro ? ActiveBg : InactiveBg;
    public Color ClaroTextColor => IsTemaClaro ? Colors.White : InactiveText;
    public Color EscuroBg => IsTemaEscuro ? ActiveBg : InactiveBg;
    public Color EscuroTextColor => IsTemaEscuro ? Colors.White : InactiveText;

    partial void OnMensagemSucessoChanged(string? value)
        => OnPropertyChanged(nameof(TemMensagemSucesso));

    [RelayCommand]
    private async Task CarregarPerfilAsync()
    {
        MensagemSucesso = null;
        TemaSelecionado = themeService.TemaAtual;

        if (sessionService.UsuarioAtual is { } emCache)
        {
            AplicarPerfil(emCache);
            return;
        }

        await RunSafeAsync(async () =>
        {
            var perfil = await apiService.ObterPerfilAtualAsync();
            sessionService.DefinirUsuario(perfil);
            AplicarPerfil(perfil);
        });
    }

    private void AplicarPerfil(Shared.DTOs.UsuarioDto perfil)
    {
        Nome = perfil.Nome;
        Email = perfil.Email ?? "E-mail privado";
        CodigoContato = perfil.CodigoContato;
        PlanoTexto = $"Plano {perfil.Plano}";
    }

    [RelayCommand]
    private void SelecionarTema(string modo)
    {
        var tema = modo switch
        {
            "claro" => AppTheme.Light,
            "escuro" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        themeService.DefinirTema(tema);
        TemaSelecionado = tema;

        // Reavalia cores inativas para refletir imediatamente o novo tema.
        OnPropertyChanged(nameof(SistemaBg));
        OnPropertyChanged(nameof(SistemaTextColor));
        OnPropertyChanged(nameof(ClaroBg));
        OnPropertyChanged(nameof(ClaroTextColor));
        OnPropertyChanged(nameof(EscuroBg));
        OnPropertyChanged(nameof(EscuroTextColor));
    }

    [RelayCommand]
    private async Task CopiarCodigoAsync()
    {
        if (string.IsNullOrWhiteSpace(CodigoContato) || CodigoContato == "---")
        {
            return;
        }

        await Clipboard.Default.SetTextAsync(CodigoContato);
        MensagemSucesso = "Código copiado!";
    }

    [RelayCommand]
    private Task AbrirHistoricoAsync()
        => Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync(nameof(HistoricoPage));

    [RelayCommand]
    private async Task SairAsync()
    {
        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Sair da conta",
                    "Deseja encerrar sua sessão neste dispositivo?",
                    "Sair",
                    "Cancelar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            await signalRService.DesconectarAsync();
            await authService.SignOutAsync();
            sessionService.Limpar();

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.GoToAsync("//LoginPage");
                }
            });
        });
    }
}
