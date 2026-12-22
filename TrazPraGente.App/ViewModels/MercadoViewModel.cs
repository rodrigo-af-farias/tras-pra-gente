using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed partial class MercadoItemViewModel(PedidoItemDto dto, bool ehGrupo) : ObservableObject
{
    public Guid Id { get; } = dto.Id;
    public string Descricao { get; } = dto.Descricao;
    public string? Quantidade { get; } = dto.Quantidade;
    public string? Observacao { get; } = dto.Observacao;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Pendente))]
    [NotifyPropertyChangedFor(nameof(CardOpacity))]
    [NotifyPropertyChangedFor(nameof(CardStroke))]
    [NotifyPropertyChangedFor(nameof(CheckStroke))]
    [NotifyPropertyChangedFor(nameof(CheckBackground))]
    [NotifyPropertyChangedFor(nameof(DescricaoDecorations))]
    [NotifyPropertyChangedFor(nameof(MostrarCompradoPor))]
    [NotifyPropertyChangedFor(nameof(MostrarCheckbox))]
    [NotifyPropertyChangedFor(nameof(MostrarBotaoRemover))]
    private bool _comprado = dto.Comprado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarCheckbox))]
    private bool _modoCompraAtivo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarBotaoRemover))]
    private bool _podeRemover;

    public bool MostrarCheckbox => ModoCompraAtivo || Comprado;
    public bool MostrarBotaoRemover => PodeRemover && !(ehGrupo && Comprado);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Pendente))]
    [NotifyPropertyChangedFor(nameof(CardStroke))]
    [NotifyPropertyChangedFor(nameof(CheckStroke))]
    [NotifyPropertyChangedFor(nameof(CheckBackground))]
    private bool _emFalta = dto.EmFalta;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarCompradoPor))]
    [NotifyPropertyChangedFor(nameof(CompradoPorTexto))]
    private string? _compradoPorNome = dto.CompradoPorNome;

    public bool MostrarCompradoPor => ehGrupo && Comprado && !string.IsNullOrWhiteSpace(CompradoPorNome);
    public string CompradoPorTexto => string.IsNullOrWhiteSpace(CompradoPorNome)
        ? string.Empty
        : $"Comprado por {CompradoPorNome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? CompradoPorNome}";

    public bool Pendente => !Comprado && !EmFalta;
    public double CardOpacity => Comprado ? 0.65 : 1.0;

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color BrandAccent => Color.FromArgb("#C2591A");

    public Brush CardStroke => new SolidColorBrush(EmFalta
        ? Color.FromArgb("#F59E0B")
        : (IsDark ? Color.FromArgb("#2E2E32") : Color.FromArgb("#E4E4E7")));

    public Brush CheckStroke => new SolidColorBrush(EmFalta
        ? Color.FromArgb("#F59E0B")
        : BrandAccent);

    public Color CheckBackground => Comprado
        ? BrandAccent
        : (EmFalta ? Color.FromArgb("#F59E0B") : Colors.Transparent);

    public TextDecorations DescricaoDecorations => Comprado
        ? TextDecorations.Strikethrough
        : TextDecorations.None;

    public string DetalheTexto
    {
        get
        {
            var partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(Quantidade))
            {
                partes.Add(Quantidade);
            }

            if (!string.IsNullOrWhiteSpace(Observacao))
            {
                partes.Add(Observacao);
            }

            return string.Join(" • ", partes);
        }
    }

    public bool TemDetalhe => !string.IsNullOrWhiteSpace(DetalheTexto);
}

[QueryProperty(nameof(PedidoIdTexto), "pedidoId")]
public sealed partial class MercadoViewModel(
    IApiService apiService,
    ISignalRService signalRService,
    IUserSessionService sessionService) : BaseViewModel
{
    private Guid _pedidoId;
    private Guid _solicitanteId;
    private Guid? _destinatarioId;
    private bool _ehGrupo;
    private bool _apareceu;
    private IReadOnlyList<UsuarioResumoDto> _compradoresAtivos = Array.Empty<UsuarioResumoDto>();

    [ObservableProperty]
    private string _pedidoIdTexto = string.Empty;

    [ObservableProperty]
    private string _titulo = "Check-list";

    [ObservableProperty]
    private string _subtitulo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemMotivoRecusa))]
    private string? _motivoRecusa;

    [ObservableProperty]
    private string _novaDescricaoItem = string.Empty;

    [ObservableProperty]
    private string _novaQuantidadeItem = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PedidoAtivo))]
    [NotifyPropertyChangedFor(nameof(EstouComprando))]
    [NotifyPropertyChangedFor(nameof(PodeEntrarNoMercado))]
    [NotifyPropertyChangedFor(nameof(PodeFinalizar))]
    [NotifyPropertyChangedFor(nameof(PodeAbandonarCompra))]
    [NotifyPropertyChangedFor(nameof(PodeRecusar))]
    [NotifyPropertyChangedFor(nameof(PodeCancelarPedido))]
    [NotifyPropertyChangedFor(nameof(PodeAdicionarItem))]
    [NotifyPropertyChangedFor(nameof(StatusTexto))]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    private StatusPedido _status = StatusPedido.Aberto;

    public ObservableCollection<MercadoItemViewModel> Itens { get; } = new();

    public bool TemMotivoRecusa => !string.IsNullOrWhiteSpace(MotivoRecusa);
    public string CompradoresTexto => _ehGrupo
        ? HomeViewModel.FormatarCompradores(_compradoresAtivos)
        : string.Empty;
    public bool TemCompradoresAtivos => !string.IsNullOrWhiteSpace(CompradoresTexto);

    public bool PedidoAtivo => Status is StatusPedido.Aberto or StatusPedido.NoMercado;

    private bool SouParticipanteComprador => _ehGrupo
        || (sessionService.UsuarioAtual is { } u && _destinatarioId == u.Id);

    public bool EstouComprando
    {
        get
        {
            if (!PedidoAtivo || sessionService.UsuarioAtual is not { } usuario)
            {
                return false;
            }

            if (_compradoresAtivos.Any(c => c.Id == usuario.Id))
            {
                return true;
            }

            return !_ehGrupo
                && Status == StatusPedido.NoMercado
                && _compradoresAtivos.Count == 0
                && _destinatarioId == usuario.Id;
        }
    }

    public bool PodeEntrarNoMercado => PedidoAtivo && SouParticipanteComprador && !EstouComprando;
    public bool PodeFinalizar => PedidoAtivo && EstouComprando;
    public bool TemItemMarcado => Itens.Any(i => i.Comprado || i.EmFalta);
    public bool PodeClicarFinalizar => PodeFinalizar && TemItemMarcado;
    public double FinalizarOpacity => TemItemMarcado ? 1.0 : 0.45;
    public bool PodeAbandonarCompra => PedidoAtivo && EstouComprando;
    public bool PodeCancelarPedido => PedidoAtivo
        && sessionService.UsuarioAtual is { } usuario
        && _solicitanteId == usuario.Id;
    public bool PodeAdicionarItem => PodeCancelarPedido;
    public bool PodeRecusar => PedidoAtivo
        && !EstouComprando
        && _destinatarioId.HasValue
        && sessionService.UsuarioAtual is { } usuario
        && _destinatarioId.Value == usuario.Id
        && _solicitanteId != usuario.Id;

    public Color StatusColor => Status switch
    {
        StatusPedido.Recusado or StatusPedido.Cancelado => Application.Current?.RequestedTheme == AppTheme.Dark
            ? Color.FromArgb("#E06C75")
            : Color.FromArgb("#9E2A2B"),
        StatusPedido.NoMercado => Color.FromArgb("#F59E0B"),
        StatusPedido.Concluido => Color.FromArgb("#16A34A"),
        _ => Color.FromArgb("#C2591A")
    };

    public string StatusTexto => Status switch
    {
        StatusPedido.Aberto => "Aguardando compra",
        StatusPedido.NoMercado => "No mercado agora",
        StatusPedido.Concluido => "Compra finalizada",
        StatusPedido.Cancelado => "Cancelado",
        StatusPedido.Recusado => "Pedido recusado",
        _ => string.Empty
    };

    public string ProgressoResumo
        => $"{Itens.Count(i => i.Comprado)} de {Itens.Count} comprados";

    partial void OnPedidoIdTextoChanged(string value)
    {
        if (Guid.TryParse(value, out var parsed))
        {
            _pedidoId = parsed;
            if (_apareceu)
            {
                _ = InicializarAsync();
            }
        }
    }

    public async Task InicializarAsync()
    {
        _apareceu = true;
        if (_pedidoId == Guid.Empty)
        {
            return;
        }

        signalRService.ItemAtualizado -= OnItemAtualizado;
        signalRService.ItemAdicionado -= OnItemAdicionado;
        signalRService.ItemRemovido -= OnItemRemovido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
        signalRService.Reconnected -= OnSignalRReconnected;
        signalRService.ItemAtualizado += OnItemAtualizado;
        signalRService.ItemAdicionado += OnItemAdicionado;
        signalRService.ItemRemovido += OnItemRemovido;
        signalRService.StatusPedidoAtualizado += OnStatusPedidoAtualizado;
        signalRService.Reconnected += OnSignalRReconnected;

        WeakReferenceMessenger.Default.Unregister<AppResumedMessage>(this);
        WeakReferenceMessenger.Default.Register<AppResumedMessage>(this, (_, _) =>
        {
            if (_apareceu && _pedidoId != Guid.Empty)
            {
                MainThread.BeginInvokeOnMainThread(async () => await RessincronizarAsync());
            }
        });

        await CarregarPedidoAsync();

        try
        {
            await signalRService.EntrarNoPedidoAsync(_pedidoId);
        }
        catch
        {
            // Se o SignalR falhar momentaneamente, o check-list via REST continua funcional.
        }
    }

    public async Task EncerrarAsync()
    {
        _apareceu = false;
        WeakReferenceMessenger.Default.Unregister<AppResumedMessage>(this);
        signalRService.ItemAtualizado -= OnItemAtualizado;
        signalRService.ItemAdicionado -= OnItemAdicionado;
        signalRService.ItemRemovido -= OnItemRemovido;
        signalRService.StatusPedidoAtualizado -= OnStatusPedidoAtualizado;
        signalRService.Reconnected -= OnSignalRReconnected;

        if (_pedidoId != Guid.Empty)
        {
            try
            {
                await signalRService.SairDoPedidoAsync(_pedidoId);
            }
            catch
            {
                // Ignora erro ao sair do grupo SignalR durante navegação.
            }
        }
    }

    [RelayCommand]
    private async Task CarregarPedidoAsync()
    {
        if (_pedidoId == Guid.Empty)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            var pedido = await apiService.ObterPedidoAsync(_pedidoId);
            _solicitanteId = pedido.SolicitanteId;
            _destinatarioId = pedido.DestinatarioId;
            _ehGrupo = pedido.GrupoId.HasValue;
            _compradoresAtivos = pedido.CompradoresAtivos;
            Titulo = string.IsNullOrWhiteSpace(pedido.Titulo) ? "Lista de Compras" : pedido.Titulo;
            Subtitulo = $"Pedido de {pedido.SolicitanteNome}" +
                (string.IsNullOrWhiteSpace(pedido.GrupoNome) ? string.Empty : $" • {pedido.GrupoNome}");
            MotivoRecusa = pedido.MotivoRecusa;
            Status = pedido.Status;
            NotificarEstadoAcoes();

            Itens.Clear();
            var comprandoAgora = EstouComprando;
            var podeRemoverAgora = PodeAdicionarItem;
            foreach (var item in pedido.Itens)
            {
                var itemVm = new MercadoItemViewModel(item, _ehGrupo)
                {
                    ModoCompraAtivo = comprandoAgora,
                    PodeRemover = podeRemoverAgora
                };
                Itens.Add(itemVm);
            }

            OnPropertyChanged(nameof(ProgressoResumo));
            NotificarEstadoFinalizar();
        });
    }

    [RelayCommand]
    private async Task AdicionarItemAsync()
    {
        if (!PodeAdicionarItem)
        {
            return;
        }

        var descricao = (NovaDescricaoItem ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(descricao))
        {
            ErrorMessage = "Informe o nome do item para adicionar.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            var criado = await apiService.AdicionarItemPedidoAsync(
                _pedidoId,
                new CriarPedidoItemRequest
                {
                    Descricao = descricao,
                    Quantidade = string.IsNullOrWhiteSpace(NovaQuantidadeItem) ? null : NovaQuantidadeItem.Trim()
                });

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (!Itens.Any(i => i.Id == criado.Id))
                {
                    Itens.Add(new MercadoItemViewModel(criado, _ehGrupo)
                    {
                        ModoCompraAtivo = EstouComprando,
                        PodeRemover = PodeAdicionarItem
                    });
                }

                NovaDescricaoItem = string.Empty;
                NovaQuantidadeItem = string.Empty;
                OnPropertyChanged(nameof(ProgressoResumo));
            });
        });
    }

    [RelayCommand]
    private async Task RemoverItemAsync(MercadoItemViewModel? item)
    {
        if (item is null || !item.MostrarBotaoRemover)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Remover item",
                    $"Remover \"{item.Descricao}\" da lista?",
                    "Remover",
                    "Voltar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            await apiService.RemoverItemPedidoAsync(_pedidoId, item.Id);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                var existente = Itens.FirstOrDefault(i => i.Id == item.Id);
                if (existente is not null)
                {
                    Itens.Remove(existente);
                    OnPropertyChanged(nameof(ProgressoResumo));
                }
            });
        });
    }

    [RelayCommand]
    private async Task AlternarCompradoAsync(MercadoItemViewModel? item)
    {
        if (item is null || !PedidoAtivo)
        {
            return;
        }

        if (!EstouComprando)
        {
            if (PodeEntrarNoMercado)
            {
                ErrorMessage = "Você ainda não iniciou esta compra. Inicie a compra para marcar itens.";
            }

            return;
        }

        var compradoAnterior = item.Comprado;
        var faltaAnterior = item.EmFalta;

        await RunSafeAsync(async () =>
        {
            item.Comprado = !compradoAnterior;
            item.EmFalta = false;
            OnPropertyChanged(nameof(ProgressoResumo));

            try
            {
                var atualizado = await apiService.AtualizarStatusItemAsync(
                    _pedidoId,
                    item.Id,
                    new AtualizarStatusItemRequest
                    {
                        Comprado = item.Comprado,
                        EmFalta = false
                    });

                item.Comprado = atualizado.Comprado;
                item.EmFalta = atualizado.EmFalta;
                item.CompradoPorNome = atualizado.CompradoPorNome;
            }
            catch
            {
                item.Comprado = compradoAnterior;
                item.EmFalta = faltaAnterior;
                throw;
            }
            finally
            {
                OnPropertyChanged(nameof(ProgressoResumo));
                NotificarEstadoFinalizar();
            }
        });
    }

    [RelayCommand]
    private async Task MarcarEmFaltaAsync(MercadoItemViewModel? item)
    {
        if (item is null || !EstouComprando)
        {
            return;
        }

        var compradoAnterior = item.Comprado;
        var faltaAnterior = item.EmFalta;

        await RunSafeAsync(async () =>
        {
            item.EmFalta = !faltaAnterior;
            if (item.EmFalta)
            {
                item.Comprado = false;
            }
            OnPropertyChanged(nameof(ProgressoResumo));

            try
            {
                var atualizado = await apiService.AtualizarStatusItemAsync(
                    _pedidoId,
                    item.Id,
                    new AtualizarStatusItemRequest
                    {
                        Comprado = item.Comprado,
                        EmFalta = item.EmFalta
                    });

                item.Comprado = atualizado.Comprado;
                item.EmFalta = atualizado.EmFalta;
                item.CompradoPorNome = atualizado.CompradoPorNome;
            }
            catch
            {
                item.Comprado = compradoAnterior;
                item.EmFalta = faltaAnterior;
                throw;
            }
            finally
            {
                OnPropertyChanged(nameof(ProgressoResumo));
                NotificarEstadoFinalizar();
            }
        });
    }

    [RelayCommand]
    private async Task EstouNoMercadoAsync()
    {
        await RunSafeAsync(async () =>
        {
            var atualizado = await apiService.AtualizarStatusPedidoAsync(
                _pedidoId,
                new AtualizarStatusPedidoRequest { Status = StatusPedido.NoMercado });

            _compradoresAtivos = atualizado.CompradoresAtivos;
            Status = atualizado.Status;
            NotificarEstadoAcoes();
        });
    }

    [RelayCommand]
    private async Task AbandonarCompraAsync()
    {
        if (!PodeAbandonarCompra)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Abandonar compra",
                    "Deseja abandonar a compra? Os itens que você marcou serão desfeitos e o pedido continuará aberto.",
                    "Abandonar",
                    "Voltar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            var atualizado = await apiService.AtualizarStatusPedidoAsync(
                _pedidoId,
                new AtualizarStatusPedidoRequest
                {
                    Status = StatusPedido.Aberto,
                    AbandonarCompra = true
                });

            _compradoresAtivos = atualizado.CompradoresAtivos;
            Status = atualizado.Status;

            foreach (var dto in atualizado.Itens)
            {
                var itemLocal = Itens.FirstOrDefault(i => i.Id == dto.Id);
                if (itemLocal is not null)
                {
                    itemLocal.Comprado = dto.Comprado;
                    itemLocal.EmFalta = dto.EmFalta;
                    itemLocal.CompradoPorNome = dto.CompradoPorNome;
                }
            }

            OnPropertyChanged(nameof(ProgressoResumo));
            NotificarEstadoAcoes();
        });
    }

    [RelayCommand]
    private async Task CancelarPedidoAsync()
    {
        if (!PodeCancelarPedido)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Excluir pedido",
                    "Deseja excluir este pedido? Ele será encerrado e removido das listas ativas.",
                    "Excluir",
                    "Voltar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            var atualizado = await apiService.AtualizarStatusPedidoAsync(
                _pedidoId,
                new AtualizarStatusPedidoRequest { Status = StatusPedido.Cancelado });

            _compradoresAtivos = atualizado.CompradoresAtivos;
            Status = atualizado.Status;
            NotificarEstadoAcoes();
            WeakReferenceMessenger.Default.Send(new PedidoEncerradoMessage(_pedidoId));

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });
        });
    }

    [RelayCommand]
    private async Task FinalizarCompraAsync()
    {
        if (!PodeFinalizar || !TemItemMarcado)
        {
            return;
        }

        var finalizarParcial = _ehGrupo;

        await RunSafeAsync(async () =>
        {
            var atualizado = await apiService.AtualizarStatusPedidoAsync(
                _pedidoId,
                new AtualizarStatusPedidoRequest
                {
                    Status = StatusPedido.Concluido,
                    FinalizarParcial = finalizarParcial
                });

            _compradoresAtivos = atualizado.CompradoresAtivos;
            Status = atualizado.Status;
            NotificarEstadoAcoes();

            if (atualizado.Status == StatusPedido.Concluido)
            {
                WeakReferenceMessenger.Default.Send(new PedidoEncerradoMessage(_pedidoId));
            }

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });
        });
    }

    [RelayCommand]
    private async Task RecusarPedidoAsync()
    {
        if (!PodeRecusar)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is null)
        {
            return;
        }

        var motivo = await MainThread.InvokeOnMainThreadAsync(() =>
            page.DisplayPromptAsync(
                "Recusar pedido",
                "Quer informar o motivo? (opcional)",
                accept: "Recusar",
                cancel: "Voltar",
                placeholder: "Ex: Não consigo passar agora",
                maxLength: 240));

        if (motivo is null)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            var motivoLimpo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
            var atualizado = await apiService.AtualizarStatusPedidoAsync(
                _pedidoId,
                new AtualizarStatusPedidoRequest
                {
                    Status = StatusPedido.Recusado,
                    MotivoRecusa = motivoLimpo
                });

            Status = atualizado.Status;
            MotivoRecusa = atualizado.MotivoRecusa;
            WeakReferenceMessenger.Default.Send(new PedidoEncerradoMessage(_pedidoId));

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });
        });
    }

    private void OnItemAtualizado(PedidoItemAtualizadoEvent evt)
    {
        if (evt.PedidoId != _pedidoId)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            var item = Itens.FirstOrDefault(i => i.Id == evt.ItemId);
            if (item is null)
            {
                return;
            }

            item.Comprado = evt.Comprado;
            item.EmFalta = evt.EmFalta;
            item.CompradoPorNome = evt.CompradoPorNome;
            OnPropertyChanged(nameof(ProgressoResumo));
            NotificarEstadoFinalizar();
        });
    }

    private void OnItemAdicionado(PedidoItemDto dto)
    {
        if (dto.PedidoId != _pedidoId)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Itens.Any(i => i.Id == dto.Id))
            {
                return;
            }

            Itens.Add(new MercadoItemViewModel(dto, _ehGrupo)
            {
                ModoCompraAtivo = EstouComprando,
                PodeRemover = PodeAdicionarItem
            });
            OnPropertyChanged(nameof(ProgressoResumo));
        });
    }

    private void OnItemRemovido(PedidoItemRemovidoEvent evt)
    {
        if (evt.PedidoId != _pedidoId)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            var existente = Itens.FirstOrDefault(i => i.Id == evt.ItemId);
            if (existente is not null)
            {
                Itens.Remove(existente);
                OnPropertyChanged(nameof(ProgressoResumo));
                NotificarEstadoFinalizar();
            }
        });
    }

    private void OnSignalRReconnected()
    {
        if (_apareceu && _pedidoId != Guid.Empty)
        {
            MainThread.BeginInvokeOnMainThread(async () => await RessincronizarAsync());
        }
    }

    private async Task RessincronizarAsync()
    {
        try
        {
            await signalRService.EntrarNoPedidoAsync(_pedidoId);
        }
        catch
        {
        }

        await CarregarPedidoAsync();
    }

    private void OnStatusPedidoAtualizado(PedidoStatusAtualizadoEvent evt)
    {
        if (evt.PedidoId != _pedidoId)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            _compradoresAtivos = evt.CompradoresAtivos;
            Status = evt.Status;
            if (!string.IsNullOrWhiteSpace(evt.MotivoRecusa))
            {
                MotivoRecusa = evt.MotivoRecusa;
            }

            NotificarEstadoAcoes();
        });
    }

    private void NotificarEstadoAcoes()
    {
        var comprandoAgora = EstouComprando;
        var podeRemoverAgora = PodeAdicionarItem;
        foreach (var item in Itens)
        {
            item.ModoCompraAtivo = comprandoAgora;
            item.PodeRemover = podeRemoverAgora;
        }

        OnPropertyChanged(nameof(PedidoAtivo));
        OnPropertyChanged(nameof(EstouComprando));
        OnPropertyChanged(nameof(PodeEntrarNoMercado));
        OnPropertyChanged(nameof(PodeFinalizar));
        OnPropertyChanged(nameof(PodeAbandonarCompra));
        OnPropertyChanged(nameof(PodeRecusar));
        OnPropertyChanged(nameof(PodeCancelarPedido));
        OnPropertyChanged(nameof(PodeAdicionarItem));
        OnPropertyChanged(nameof(CompradoresTexto));
        OnPropertyChanged(nameof(TemCompradoresAtivos));
        NotificarEstadoFinalizar();
    }

    private void NotificarEstadoFinalizar()
    {
        OnPropertyChanged(nameof(TemItemMarcado));
        OnPropertyChanged(nameof(PodeClicarFinalizar));
        OnPropertyChanged(nameof(FinalizarOpacity));
    }
}
