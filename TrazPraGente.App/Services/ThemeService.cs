namespace TrazPraGente.App.Services;

public interface IThemeService
{
    AppTheme TemaAtual { get; }
    void AplicarTemaSalvo();
    void DefinirTema(AppTheme tema);
}

public sealed class ThemeService : IThemeService
{
    private const string ThemePreferenceKey = "TrazPraGente.UserAppTheme";

    public AppTheme TemaAtual
    {
        get
        {
            var salvo = Preferences.Default.Get(ThemePreferenceKey, (int)AppTheme.Unspecified);
            return Enum.IsDefined(typeof(AppTheme), salvo) ? (AppTheme)salvo : AppTheme.Unspecified;
        }
    }

    public void AplicarTemaSalvo()
    {
        var tema = TemaAtual;
        if (tema != AppTheme.Unspecified && Application.Current is not null)
        {
            Application.Current.UserAppTheme = tema;
        }
    }

    public void DefinirTema(AppTheme tema)
    {
        Preferences.Default.Set(ThemePreferenceKey, (int)tema);
        if (Application.Current is not null)
        {
            Application.Current.UserAppTheme = tema;
        }
    }
}
