using TrazPraGente.App.ViewModels;

namespace TrazPraGente.App.Views;

public partial class AmigosPage : ContentPage
{
    private readonly AmigosViewModel _viewModel;

    public AmigosPage(AmigosViewModel viewModel)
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
