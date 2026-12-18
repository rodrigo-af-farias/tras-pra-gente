using TrazPraGente.App.ViewModels;

namespace TrazPraGente.App.Views;

public partial class GrupoDetalhePage : ContentPage
{
    private readonly GrupoDetalheViewModel _viewModel;

    public GrupoDetalhePage(GrupoDetalheViewModel viewModel)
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
}
