using TrazPraGente.App.ViewModels;

namespace TrazPraGente.App.Views;

public partial class MercadoPage : ContentPage
{
    private readonly MercadoViewModel _viewModel;

    public MercadoPage(MercadoViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _viewModel.InicializarAsync();
        }
        catch
        {
            // Evita crash em lifecycle async void.
        }
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        try
        {
            await _viewModel.EncerrarAsync();
        }
        catch
        {
            // Evita crash em lifecycle async void.
        }
    }
}
