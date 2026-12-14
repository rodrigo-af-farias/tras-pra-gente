using TrazPraGente.App.ViewModels;

namespace TrazPraGente.App.Views;

public partial class NovoPedidoPage : ContentPage
{
    private readonly NovoPedidoViewModel _viewModel;

    public NovoPedidoPage(NovoPedidoViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
        _viewModel.SolicitarFocoItem += OnSolicitarFocoItem;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.CarregarDestinosCommand.Execute(null);
    }

    private void OnItemCompleted(object? sender, EventArgs e)
    {
        _viewModel.AdicionarItemCommand.Execute(null);
    }

    private void OnSolicitarFocoItem()
    {
        MainThread.BeginInvokeOnMainThread(() => ItemDescricaoEntry.Focus());
    }
}
