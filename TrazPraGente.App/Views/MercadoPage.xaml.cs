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
        await _viewModel.InicializarAsync();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        await _viewModel.EncerrarAsync();
    }
}
