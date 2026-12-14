using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.App.Views;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed class PedidoCardItem(PedidoResponse pedido, bool ehRecebido)
{
    public PedidoResponse Pedido { get; } = pedido;
    public Guid Id => Pedido.Id;
    public string TituloExibicao => string.IsNullOrWhiteSpace(Pedido.Titulo) ? "Lista Rápida" : Pedido.Titulo;
    public string ContextoPessoa => ehRecebido
        ? $"De: {Pedido.SolicitanteNome}" + (string.IsNullOrWhiteSpace(Pedido.GrupoNome) ? string.Empty : $" • {Pedido.GrupoNome}")
        : $"Para: {Pedido.GrupoNome ?? Pedido.DestinatarioNome ?? "Amigo"}";
    public int TotalItens => Pedido.Itens.Count;
    public int ItensComprados => Pedido.Itens.Count(i => i.Comprado);
    public string ProgressoTexto => $"{ItensComprados}/{TotalItens} itens";
    public bool IsNoMercado => Pedido.Status == StatusPedido.NoMercado;
    public string StatusBadge => Pedido.Status switch
    {
        StatusPedido.Aberto => "Aberto",
        StatusPedido.NoMercado => "No mercado",
        StatusPedido.Concluido => "Concluído",
        StatusPedido.Cancelado => "Cancelado",
        _ => string.Empty
    };
}

public sealed partial class HomeViewModel(
    IApiService apiService,
    IUserSessionService sessionService,
    ISignalRService signalRService) : BaseViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAbaMeusPedidos))]
    private bool _isAbaPraEuTrazer = true;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _saudacao = "Radar do Dia";

    public bool IsAbaMeusPedidos => !IsAbaPraEuTrazer;
    public bool TemPedidos => Pedidos.Count > 0;
    public bool SemPedidos => !TemPedidos && !IsBusy;

    public ObservableCollection<PedidoCardItem> Pedidos { get; } = new();

    public void InicializarTempoReal()
    {
        signalRService.NovoPedidoRecebido -= OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
        signalRService.NovoPedidoRecebido += OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado += OnStatusPedidoAtualizado;
        _ = signalRService.ConectarAsync();

        if (sessionService.UsuarioAtual is { } usuario)
        {
            var primeiroNome = usuario.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? usuario.Nome;
            Saudacao = $"Olá, {primeiroNome}";
        }
    }

    public void EncerrarTempoReal()
    {
        signalRService.NovoPedidoRecebido -= OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
    }

    [RelayCommand]
    private async Task CarregarPedidosAsync()
    {
        await RunSafeAsync(async () =>
        {
            var lista = IsAbaPraEuTrazer
                ? await apiService.ListarPedidosRecebidosAsync()
                : await apiService.ListarPedidosEnviadosAsync();

            Pedidos.Clear();
            foreach (var pedido in lista)
            {
                Pedidos.Add(new PedidoCardItem(pedido, IsAbaPraEuTrazer));
            }

            OnPropertyChanged(nameof(TemPedidos));
            OnPropertyChanged(nameof(SemPedidos));
        }, showBusy: !IsRefreshing);

        IsRefreshing = false;
    }

    [RelayCommand]
    private async Task SelecionarAbaAsync(string aba)
    {
        var querRecebidos = string.Equals(aba, "recebidos", StringComparison.OrdinalIgnoreCase);
        if (IsAbaPraEuTrazer == querRecebidos && Pedidos.Count > 0)
        {
            return;
        }

        IsAbaPraEuTrazer = querRecebidos;
        await CarregarPedidosAsync();
    }

    [RelayCommand]
    private Task AbrirNovoPedidoAsync() => Shell.Current.GoToAsync(nameof(NovoPedidoPage));

    [RelayCommand]
    private Task AbrirAmigosAsync() => Shell.Current.GoToAsync(nameof(AmigosPage));

    [RelayCommand]
    private Task AbrirMercadoAsync(PedidoCardItem? item)
    {
        if (item is null)
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync($"{nameof(MercadoPage)}?pedidoId={item.Id}");
    }

    private void OnNovoPedidoRecebido(PedidoResponse pedido)
        => MainThread.BeginInvokeOnMainThread(async () => await CarregarPedidosAsync());

    private void OnStatusPedidoAtualizado(PedidoStatusAtualizadoEvent evento)
        => MainThread.BeginInvokeOnMainThread(async () => await CarregarPedidosAsync());
}
