using TrazPraGente.App.ViewModels;

namespace TrazPraGente.App.Views;

public partial class ContatosPage : ContentPage
{
    private readonly ContatosViewModel _viewModel;

    public ContatosPage(ContatosViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.CarregarDadosCommand.Execute(null);
    }
}
