using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TrazPraGente.App.Services;
using TrazPraGente.App.Views;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed record PedidoEncerradoMessage(Guid PedidoId);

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
    public Color StatusBadgeBackground => IsNoMercado ? Color.FromArgb("#F59E0B") : Color.FromArgb("#D1FAE5");
    public Color StatusBadgeTextColor => IsNoMercado ? Colors.White : Color.FromArgb("#064E3B");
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
    private IReadOnlyList<PedidoResponse>? _cacheRecebidos;
    private IReadOnlyList<PedidoResponse>? _cacheEnviados;
    private bool _estaVisivel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAbaMeusPedidos))]
    [NotifyPropertyChangedFor(nameof(AbaRecebidosBackground))]
    [NotifyPropertyChangedFor(nameof(AbaRecebidosTextColor))]
    [NotifyPropertyChangedFor(nameof(AbaEnviadosBackground))]
    [NotifyPropertyChangedFor(nameof(AbaEnviadosTextColor))]
    private bool _isAbaPraEuTrazer = true;

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color InactiveTabBg => IsDark ? Color.FromArgb("#1E293B") : Colors.White;
    private static Color InactiveTabText => IsDark ? Color.FromArgb("#94A3B8") : Color.FromArgb("#64748B");

    public Color AbaRecebidosBackground => IsAbaPraEuTrazer ? Color.FromArgb("#10B981") : InactiveTabBg;
    public Color AbaRecebidosTextColor => IsAbaPraEuTrazer ? Colors.White : InactiveTabText;
    public Color AbaEnviadosBackground => IsAbaMeusPedidos ? Color.FromArgb("#10B981") : InactiveTabBg;
    public Color AbaEnviadosTextColor => IsAbaMeusPedidos ? Colors.White : InactiveTabText;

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
        _estaVisivel = true;

        WeakReferenceMessenger.Default.Unregister<PedidoEncerradoMessage>(this);
        WeakReferenceMessenger.Default.Register<PedidoEncerradoMessage>(this, (_, msg) =>
        {
            RemoverPedidoLocal(msg.PedidoId);
        });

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
        _estaVisivel = false;
        signalRService.NovoPedidoRecebido -= OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
    }

    private void RemoverPedidoLocal(Guid pedidoId)
    {
        if (_cacheRecebidos is not null)
        {
            _cacheRecebidos = _cacheRecebidos.Where(p => p.Id != pedidoId).ToList();
        }

        if (_cacheEnviados is not null)
        {
            _cacheEnviados = _cacheEnviados.Where(p => p.Id != pedidoId).ToList();
        }

        if (!_estaVisivel)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            var existente = Pedidos.FirstOrDefault(p => p.Id == pedidoId);
            if (existente is not null)
            {
                Pedidos.Remove(existente);
                OnPropertyChanged(nameof(TemPedidos));
                OnPropertyChanged(nameof(SemPedidos));
            }
        });
    }

    private void AplicarListaNaTela(IReadOnlyList<PedidoResponse> lista, bool abaRecebidos)
    {
        if (!_estaVisivel)
        {
            return;
        }

        Pedidos.Clear();
        foreach (var pedido in lista)
        {
            Pedidos.Add(new PedidoCardItem(pedido, abaRecebidos));
        }

        OnPropertyChanged(nameof(TemPedidos));
        OnPropertyChanged(nameof(SemPedidos));
    }

    [RelayCommand]
    private async Task CarregarPedidosAsync()
    {
        var abaAtual = IsAbaPraEuTrazer;
        var cacheAtual = abaAtual ? _cacheRecebidos : _cacheEnviados;
        if (cacheAtual is not null && !IsRefreshing)
        {
            AplicarListaNaTela(cacheAtual, abaAtual);
        }

        await RunSafeAsync(async () =>
        {
            var lista = abaAtual
                ? await apiService.ListarPedidosRecebidosAsync()
                : await apiService.ListarPedidosEnviadosAsync();

            if (abaAtual)
            {
                _cacheRecebidos = lista;
            }
            else
            {
                _cacheEnviados = lista;
            }

            if (IsAbaPraEuTrazer == abaAtual)
            {
                await MainThread.InvokeOnMainThreadAsync(() => AplicarListaNaTela(lista, abaAtual));
            }
        }, showBusy: !IsRefreshing && cacheAtual is null);

        IsRefreshing = false;
    }

    [RelayCommand]
    private void SelecionarAba(string aba)
    {
        var querRecebidos = string.Equals(aba, "recebidos", StringComparison.OrdinalIgnoreCase);
        if (IsAbaPraEuTrazer == querRecebidos)
        {
            return;
        }

        IsAbaPraEuTrazer = querRecebidos;

        var cache = querRecebidos ? _cacheRecebidos : _cacheEnviados;
        if (cache is not null)
        {
            AplicarListaNaTela(cache, querRecebidos);
        }
        else
        {
            AplicarListaNaTela(Array.Empty<PedidoResponse>(), querRecebidos);
        }

        _ = CarregarPedidosAsync();
    }

    [RelayCommand]
    private Task AbrirNovoPedidoAsync() => Shell.Current.GoToAsync(nameof(NovoPedidoPage));

    [RelayCommand]
    private Task AbrirAmigosAsync() => Shell.Current.GoToAsync(nameof(AmigosPage));

    [RelayCommand]
    private Task AbrirPerfilAsync() => Shell.Current.GoToAsync(nameof(PerfilPage));

    [RelayCommand]
    private Task AbrirMercadoAsync(PedidoCardItem? item)
    {
        if (item is null || IsBusy || Shell.Current is null)
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync($"{nameof(MercadoPage)}?pedidoId={item.Id}");
    }

    private void OnNovoPedidoRecebido(PedidoResponse pedido)
        => MainThread.BeginInvokeOnMainThread(async () => await CarregarPedidosAsync());

    private void OnStatusPedidoAtualizado(PedidoStatusAtualizadoEvent evento)
        => MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (evento.Status is StatusPedido.Concluido or StatusPedido.Cancelado)
            {
                RemoverPedidoLocal(evento.PedidoId);
            }

            await CarregarPedidosAsync();
        });
}
