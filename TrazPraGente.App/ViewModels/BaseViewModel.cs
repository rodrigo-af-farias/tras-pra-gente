using CommunityToolkit.Mvvm.ComponentModel;
using TrazPraGente.App.Services;

namespace TrazPraGente.App.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    private string _busyMessage = "Processando...";

    public bool IsNotBusy => !IsBusy;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    protected async Task RunSafeAsync(Func<Task> action, bool showBusy = true, string? busyMessage = null)
    {
        if (showBusy && IsBusy)
        {
            return;
        }

        try
        {
            ErrorMessage = null;
            if (showBusy)
            {
                BusyMessage = string.IsNullOrWhiteSpace(busyMessage) ? "Processando..." : busyMessage;
                IsBusy = true;
            }

            await action();
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (PlatformNotSupportedException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
#if ANDROID
            Android.Util.Log.Error("TrazPraGente", ex.ToString());
#endif
            System.Diagnostics.Debug.WriteLine(ex);
            ErrorMessage = "Ocorreu um erro inesperado. Tente novamente.";
        }
        finally
        {
            if (showBusy)
            {
                IsBusy = false;
            }
        }
    }
}
