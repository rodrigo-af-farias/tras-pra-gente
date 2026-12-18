using TrazPraGente.App.Services;

namespace TrazPraGente.App;

public partial class App : Application
{
    private readonly IThemeService _themeService;
    private bool _temaAplicado;

    public App(IThemeService themeService)
    {
        InitializeComponent();
        _themeService = themeService;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
        window.Activated += (_, _) =>
        {
            if (_temaAplicado)
            {
                return;
            }

            _temaAplicado = true;
            MainThread.BeginInvokeOnMainThread(_themeService.AplicarTemaSalvo);
        };
        return window;
    }
}
