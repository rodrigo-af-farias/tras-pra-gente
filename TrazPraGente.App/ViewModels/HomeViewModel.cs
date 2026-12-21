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
    public bool EhGrupo => Pedido.GrupoId.HasValue;
    public string TipoPedidoBadge => Pedido.GrupoId.HasValue
        ? "Grupo"
        : (Pedido.DestinatarioId == Pedido.SolicitanteId ? "Minha lista" : "Direto");
    public string ContextoPessoa => ehRecebido
        ? $"De: {Pedido.SolicitanteNome}" + (string.IsNullOrWhiteSpace(Pedido.GrupoNome) ? string.Empty : $" • {Pedido.GrupoNome}")
        : $"Para: {Pedido.GrupoNome ?? Pedido.DestinatarioNome ?? "Contato"}";
    public int TotalItens => Pedido.Itens.Count;
    public int ItensComprados => Pedido.Itens.Count(i => i.Comprado);
    public string ProgressoTexto => $"{ItensComprados}/{TotalItens} itens";
    public string CompradoresTexto => Pedido.GrupoId.HasValue
        ? HomeViewModel.FormatarCompradores(Pedido.CompradoresAtivos)
        : string.Empty;
    public bool TemCompradoresAtivos => !string.IsNullOrWhiteSpace(CompradoresTexto);
    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    public bool IsNoMercado => Pedido.Status == StatusPedido.NoMercado;
    public Color StatusBadgeBackground => IsNoMercado
        ? Color.FromArgb("#F59E0B")
        : (IsDark ? Color.FromArgb("#2D160B") : Color.FromArgb("#FFEDD5"));
    public Color StatusBadgeTextColor => IsNoMercado
        ? Colors.White
        : (IsDark ? Color.FromArgb("#FB923C") : Color.FromArgb("#9A3412"));
    public string StatusBadge => Pedido.Status switch
    {
        StatusPedido.Aberto => "Aguardando",
        StatusPedido.NoMercado => "No mercado",
        StatusPedido.Concluido => "Concluído",
        StatusPedido.Cancelado => "Cancelado",
        StatusPedido.Recusado => "Recusado",
        _ => string.Empty
    };
}

public sealed partial class HomeViewModel(
    IApiService apiService,
    IUserSessionService sessionService,
    ISignalRService signalRService,
    IPendingInviteService pendingInviteService) : BaseViewModel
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
    private static Color ActiveTabBg => IsDark ? Color.FromArgb("#B8501A") : Color.FromArgb("#C85A17");
    private static Color InactiveTabBg => IsDark ? Color.FromArgb("#1E1E1E") : Colors.White;
    private static Color InactiveTabText => IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#71717A");

    public Color AbaRecebidosBackground => IsAbaPraEuTrazer ? ActiveTabBg : InactiveTabBg;
    public Color AbaRecebidosTextColor => IsAbaPraEuTrazer ? Colors.White : InactiveTabText;
    public Color AbaEnviadosBackground => IsAbaMeusPedidos ? ActiveTabBg : InactiveTabBg;
    public Color AbaEnviadosTextColor => IsAbaMeusPedidos ? Colors.White : InactiveTabText;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _saudacao = "Radar do Dia";

    public bool IsAbaMeusPedidos => !IsAbaPraEuTrazer;
    public bool TemPedidos => Pedidos.Count > 0;
    public bool AbaAtualCarregada => IsAbaPraEuTrazer ? _cacheRecebidos is not null : _cacheEnviados is not null;
    public bool MostrandoCarregamento => !AbaAtualCarregada && !TemPedidos;
    public bool SemPedidos => AbaAtualCarregada && !TemPedidos;

    public ObservableCollection<PedidoCardItem> Pedidos { get; } = new();

    internal static string FormatarCompradores(IReadOnlyList<UsuarioResumoDto>? compradores)
    {
        if (compradores is null || compradores.Count == 0)
        {
            return string.Empty;
        }

        var nomes = compradores
            .Select(c => c.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? c.Nome)
            .Distinct()
            .ToList();

        return nomes.Count switch
        {
            0 => string.Empty,
            1 => $"{nomes[0]} está comprando",
            2 => $"{nomes[0]} e {nomes[1]} estão comprando",
            _ => $"{string.Join(", ", nomes.Take(nomes.Count - 1))} e {nomes[^1]} estão comprando"
        };
    }

    public void InicializarTempoReal()
    {
        _estaVisivel = true;

        OnPropertyChanged(nameof(AbaRecebidosBackground));
        OnPropertyChanged(nameof(AbaRecebidosTextColor));
        OnPropertyChanged(nameof(AbaEnviadosBackground));
        OnPropertyChanged(nameof(AbaEnviadosTextColor));

        WeakReferenceMessenger.Default.Unregister<PedidoEncerradoMessage>(this);
        WeakReferenceMessenger.Default.Register<PedidoEncerradoMessage>(this, (_, msg) =>
        {
            RemoverPedidoLocal(msg.PedidoId);
        });

        WeakReferenceMessenger.Default.Unregister<AppResumedMessage>(this);
        WeakReferenceMessenger.Default.Register<AppResumedMessage>(this, (_, _) =>
        {
            if (_estaVisivel)
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    await signalRService.ConectarAsync();
                    await CarregarPedidosAsync();
                });
            }
        });

        signalRService.NovoPedidoRecebido -= OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
        signalRService.Reconnected -= OnSignalRReconnected;
        signalRService.NovoPedidoRecebido += OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado += OnStatusPedidoAtualizado;
        signalRService.Reconnected += OnSignalRReconnected;
        _ = signalRService.ConectarAsync();

        pendingInviteService.TokenRecebido -= OnConviteLinkRecebido;
        pendingInviteService.TokenRecebido += OnConviteLinkRecebido;
        _ = ProcessarConviteLinkPendenteAsync();

        if (sessionService.UsuarioAtual is { } usuario)
        {
            var primeiroNome = usuario.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? usuario.Nome;
            Saudacao = $"Olá, {primeiroNome}";
        }
    }

    public void EncerrarTempoReal()
    {
        _estaVisivel = false;
        WeakReferenceMessenger.Default.Unregister<AppResumedMessage>(this);
        signalRService.NovoPedidoRecebido -= OnNovoPedidoRecebido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
        signalRService.Reconnected -= OnSignalRReconnected;
        pendingInviteService.TokenRecebido -= OnConviteLinkRecebido;
    }

    private void OnSignalRReconnected()
    {
        if (_estaVisivel)
        {
            MainThread.BeginInvokeOnMainThread(async () => await CarregarPedidosAsync());
        }
    }

    private void OnConviteLinkRecebido(string _)
        => MainThread.BeginInvokeOnMainThread(async () => await ProcessarConviteLinkPendenteAsync());

    private async Task ProcessarConviteLinkPendenteAsync()
    {
        var token = pendingInviteService.ConsumirTokenPendente();
        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        try
        {
            DetalhesConviteLinkResponse? detalhes = null;
            await RunSafeAsync(async () =>
            {
                detalhes = await apiService.ObterConviteLinkAsync(token);
            });

            if (detalhes is null)
            {
                return;
            }

            var page = Shell.Current?.CurrentPage;
            if (page is null)
            {
                return;
            }

            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Pedido de conexão",
                    $"Enviar pedido de conexão para {detalhes.CriadoPorNome}?\n\n{detalhes.CriadoPorNome} precisará aceitar no aplicativo.",
                    "Enviar pedido",
                    "Cancelar"));

            if (!confirmar)
            {
                return;
            }

            var enviado = false;
            await RunSafeAsync(async () =>
            {
                await apiService.SolicitarConexaoPorLinkAsync(token);
                enviado = true;
            });

            if (enviado)
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                    page.DisplayAlertAsync(
                        "Pedido enviado",
                        $"Pedido de conexão enviado para {detalhes.CriadoPorNome}. Aguarde o aceite.",
                        "OK"));
            }
        }
        catch (ApiException ex)
        {
            var page = Shell.Current?.CurrentPage;
            if (page is not null)
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                    page.DisplayAlertAsync("Link de convite", ex.Message, "OK"));
            }
        }
    }

    private void NotificarEstadoLista()
    {
        OnPropertyChanged(nameof(TemPedidos));
        OnPropertyChanged(nameof(AbaAtualCarregada));
        OnPropertyChanged(nameof(MostrandoCarregamento));
        OnPropertyChanged(nameof(SemPedidos));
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
                NotificarEstadoLista();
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

        NotificarEstadoLista();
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
            Pedidos.Clear();
            NotificarEstadoLista();
        }

        _ = CarregarPedidosAsync();
    }

    [RelayCommand]
    private Task AbrirNovoPedidoAsync() => Shell.Current.GoToAsync(nameof(NovoPedidoPage));

    [RelayCommand]
    private Task AbrirContatosAsync() => Shell.Current.GoToAsync(nameof(ContatosPage));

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
            if (evento.Status is StatusPedido.Concluido or StatusPedido.Cancelado or StatusPedido.Recusado)
            {
                RemoverPedidoLocal(evento.PedidoId);
            }

            await CarregarPedidosAsync();
        });
}
