using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed partial class DestinoPedidoOption(
    Guid id,
    string nome,
    bool ehGrupo,
    string subtitulo) : ObservableObject
{
    public Guid Id { get; } = id;
    public string Nome { get; } = nome;
    public bool EhGrupo { get; } = ehGrupo;
    public bool EhContato => !EhGrupo;
    public string Subtitulo { get; } = subtitulo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(CardStroke))]
    [NotifyPropertyChangedFor(nameof(CardTitleColor))]
    [NotifyPropertyChangedFor(nameof(CardSubtitleColor))]
    [NotifyPropertyChangedFor(nameof(IconBrush))]
    private bool _selecionado;

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    public Brush IconBrush => new SolidColorBrush(Selecionado
        ? (IsDark ? Color.FromArgb("#E07A47") : Color.FromArgb("#C2591A"))
        : (IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#52525B")));

    public Color CardBackgroundColor => Selecionado
        ? (IsDark ? Color.FromArgb("#28170F") : Color.FromArgb("#FDECE0"))
        : (IsDark ? Color.FromArgb("#1E1E1E") : Colors.White);

    public Brush CardStroke => new SolidColorBrush(Selecionado
        ? (IsDark ? Color.FromArgb("#B8501A") : Color.FromArgb("#C85A17"))
        : (IsDark ? Color.FromArgb("#2E2E32") : Color.FromArgb("#E4E4E7")));

    public Color CardTitleColor => Selecionado
        ? (IsDark ? Color.FromArgb("#F5C4A8") : Color.FromArgb("#7C320C"))
        : (IsDark ? Color.FromArgb("#F4F4F5") : Color.FromArgb("#18181B"));

    public Color CardSubtitleColor => Selecionado
        ? (IsDark ? Color.FromArgb("#E07A47") : Color.FromArgb("#9A4212"))
        : (IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#71717A"));
}

public sealed class ItemRascunho(string descricao, string? quantidade, string? observacao)
{
    public string Descricao { get; } = descricao;
    public string? Quantidade { get; } = quantidade;
    public string? Observacao { get; } = observacao;

    public string ResumoSecundario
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

    public bool TemResumoSecundario => !string.IsNullOrWhiteSpace(ResumoSecundario);
}

public sealed partial class NovoPedidoViewModel(
    IApiService apiService,
    IUserSessionService sessionService) : BaseViewModel
{
    public event Action? SolicitarFocoItem;

    private DestinoPedidoOption? _destinoParaMim;
    private bool _destinosCarregados;
    private readonly List<DestinoPedidoOption> _todosContatos = new();
    private readonly List<DestinoPedidoOption> _todosGrupos = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModoParaMim))]
    [NotifyPropertyChangedFor(nameof(IsModoContato))]
    [NotifyPropertyChangedFor(nameof(IsModoGrupo))]
    [NotifyPropertyChangedFor(nameof(MostrarListaDestinos))]
    [NotifyPropertyChangedFor(nameof(MostrarBuscaDestino))]
    [NotifyPropertyChangedFor(nameof(SemDestinosNaCategoria))]
    [NotifyPropertyChangedFor(nameof(MensagemSemDestinos))]
    [NotifyPropertyChangedFor(nameof(ModoParaMimBg))]
    [NotifyPropertyChangedFor(nameof(ModoParaMimText))]
    [NotifyPropertyChangedFor(nameof(ModoContatoBg))]
    [NotifyPropertyChangedFor(nameof(ModoContatoText))]
    [NotifyPropertyChangedFor(nameof(ModoGrupoBg))]
    [NotifyPropertyChangedFor(nameof(ModoGrupoText))]
    private string _modoDestino = "mim";

    [ObservableProperty]
    private string _filtroDestino = string.Empty;

    [ObservableProperty]
    private string _titulo = string.Empty;

    [ObservableProperty]
    private string _novaDescricao = string.Empty;

    [ObservableProperty]
    private string _novaQuantidade = string.Empty;

    [ObservableProperty]
    private string _novaObservacao = string.Empty;

    [ObservableProperty]
    private DestinoPedidoOption? _destinoSelecionado;

    public ObservableCollection<DestinoPedidoOption> DestinosVisiveis { get; } = new();
    public ObservableCollection<ItemRascunho> Itens { get; } = new();
    public IReadOnlyList<string> ItensRecorrentes { get; } =
    [
        "Pão de sal",
        "Leite",
        "Café",
        "Manteiga",
        "Carvão",
        "Gelo",
        "Água"
    ];

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color ActiveBg => IsDark ? Color.FromArgb("#B8501A") : Color.FromArgb("#C85A17");
    private static Color InactiveBg => IsDark ? Color.FromArgb("#1E1E1E") : Colors.White;
    private static Color InactiveText => IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#71717A");

    public bool IsModoParaMim => ModoDestino == "mim";
    public bool IsModoContato => ModoDestino == "contato";
    public bool IsModoGrupo => ModoDestino == "grupo";

    public Color ModoParaMimBg => IsModoParaMim ? ActiveBg : InactiveBg;
    public Color ModoParaMimText => IsModoParaMim ? Colors.White : InactiveText;
    public Color ModoContatoBg => IsModoContato ? ActiveBg : InactiveBg;
    public Color ModoContatoText => IsModoContato ? Colors.White : InactiveText;
    public Color ModoGrupoBg => IsModoGrupo ? ActiveBg : InactiveBg;
    public Color ModoGrupoText => IsModoGrupo ? Colors.White : InactiveText;

    public bool MostrarListaDestinos => !IsModoParaMim && DestinosVisiveis.Count > 0;
    public bool MostrarBuscaDestino => (IsModoContato && _todosContatos.Count >= 4)
        || (IsModoGrupo && _todosGrupos.Count >= 4);
    public bool SemDestinosNaCategoria => _destinosCarregados && !IsModoParaMim && DestinosVisiveis.Count == 0;
    public string MensagemSemDestinos => IsModoContato
        ? (_todosContatos.Count == 0 ? "Nenhum contato conectado ainda." : "Nenhum contato encontrado.")
        : (_todosGrupos.Count == 0 ? "Nenhum grupo criado ainda." : "Nenhum grupo encontrado.");

    public bool PodeEnviar => Itens.Count > 0 && DestinoSelecionado is not null && !IsBusy;

    partial void OnFiltroDestinoChanged(string value) => AtualizarDestinosVisiveis();

    [RelayCommand]
    private void SelecionarModoDestino(string modo)
    {
        if (string.IsNullOrWhiteSpace(modo))
        {
            return;
        }

        ErrorMessage = null;
        FiltroDestino = string.Empty;
        ModoDestino = modo.ToLowerInvariant();

        if (IsModoParaMim)
        {
            SelecionarDestino(_destinoParaMim);
            DestinosVisiveis.Clear();
            NotificarEstadoDestinos();
            return;
        }

        AtualizarDestinosVisiveis();

        var listaAtual = IsModoContato ? _todosContatos : _todosGrupos;
        var jaSelecionadoNaLista = DestinoSelecionado is not null
            && listaAtual.Any(d => d.Id == DestinoSelecionado.Id && d.EhGrupo == DestinoSelecionado.EhGrupo);

        if (!jaSelecionadoNaLista)
        {
            SelecionarDestino(listaAtual.FirstOrDefault());
        }
    }

    [RelayCommand]
    private async Task CarregarDestinosAsync()
    {
        OnPropertyChanged(nameof(ModoParaMimBg));
        OnPropertyChanged(nameof(ModoParaMimText));
        OnPropertyChanged(nameof(ModoContatoBg));
        OnPropertyChanged(nameof(ModoContatoText));
        OnPropertyChanged(nameof(ModoGrupoBg));
        OnPropertyChanged(nameof(ModoGrupoText));

        if (_destinoParaMim is null && sessionService.UsuarioAtual is { } usuarioEmCache)
        {
            _destinoParaMim = new DestinoPedidoOption(
                usuarioEmCache.Id,
                "Para mim",
                ehGrupo: false,
                "Minha lista");
            SelecionarDestino(_destinoParaMim);
        }

        await RunSafeAsync(async () =>
        {
            if (sessionService.UsuarioAtual is null)
            {
                var perfil = await apiService.ObterPerfilAtualAsync();
                sessionService.DefinirUsuario(perfil);
            }

            var gruposTask = apiService.ListarGruposAsync();
            var conexoesTask = apiService.ListarConexoesAsync();

            await Task.WhenAll(gruposTask, conexoesTask);

            var selecionadoAnteriorId = DestinoSelecionado?.Id;
            var selecionadoAnteriorGrupo = DestinoSelecionado?.EhGrupo;

            var contatosCarregados = conexoesTask.Result
                .Where(c => c.Status == StatusConexao.Aceito)
                .OrderBy(c => c.Contato.Nome)
                .Select(c => new DestinoPedidoOption(
                    c.Contato.Id,
                    c.Contato.Nome,
                    ehGrupo: false,
                    c.Contato.CodigoContato))
                .ToList();

            var gruposCarregados = gruposTask.Result
                .OrderBy(g => g.Nome)
                .Select(g => new DestinoPedidoOption(
                    g.Id,
                    g.Nome,
                    ehGrupo: true,
                    $"{g.Membros.Count} {(g.Membros.Count == 1 ? "pessoa" : "pessoas")}"))
                .ToList();

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (sessionService.UsuarioAtual is { } usuarioAtual)
                {
                    _destinoParaMim = new DestinoPedidoOption(
                        usuarioAtual.Id,
                        "Para mim",
                        ehGrupo: false,
                        "Minha lista");
                }

                _todosContatos.Clear();
                _todosContatos.AddRange(contatosCarregados);

                _todosGrupos.Clear();
                _todosGrupos.AddRange(gruposCarregados);
                _destinosCarregados = true;

                AtualizarDestinosVisiveis();

                if (IsModoParaMim)
                {
                    SelecionarDestino(_destinoParaMim);
                }
                else
                {
                    var listaAtual = IsModoContato ? _todosContatos : _todosGrupos;
                    var restaurado = selecionadoAnteriorId.HasValue
                        ? listaAtual.FirstOrDefault(d => d.Id == selecionadoAnteriorId.Value && d.EhGrupo == selecionadoAnteriorGrupo)
                        : null;

                    SelecionarDestino(restaurado ?? listaAtual.FirstOrDefault());
                }
            });
        });
    }

    private void AtualizarDestinosVisiveis()
    {
        DestinosVisiveis.Clear();

        if (!IsModoParaMim)
        {
            var origem = IsModoContato ? _todosContatos : _todosGrupos;
            var termo = (FiltroDestino ?? string.Empty).Trim();

            var filtrados = string.IsNullOrWhiteSpace(termo)
                ? origem
                : origem.Where(d =>
                    d.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)
                    || d.Subtitulo.Contains(termo, StringComparison.OrdinalIgnoreCase));

            foreach (var item in filtrados)
            {
                DestinosVisiveis.Add(item);
            }
        }

        NotificarEstadoDestinos();
    }

    private void NotificarEstadoDestinos()
    {
        OnPropertyChanged(nameof(MostrarListaDestinos));
        OnPropertyChanged(nameof(MostrarBuscaDestino));
        OnPropertyChanged(nameof(SemDestinosNaCategoria));
        OnPropertyChanged(nameof(MensagemSemDestinos));
    }

    [RelayCommand]
    private void SelecionarDestino(DestinoPedidoOption? destino)
    {
        foreach (var item in _todosContatos)
        {
            item.Selecionado = destino is not null && !destino.EhGrupo && item.Id == destino.Id;
        }

        foreach (var item in _todosGrupos)
        {
            item.Selecionado = destino is not null && destino.EhGrupo && item.Id == destino.Id;
        }

        if (_destinoParaMim is not null)
        {
            _destinoParaMim.Selecionado = destino is not null && !destino.EhGrupo && _destinoParaMim.Id == destino.Id;
        }

        DestinoSelecionado = destino;
        OnPropertyChanged(nameof(PodeEnviar));
    }

    [RelayCommand]
    private void AdicionarItem()
    {
        var descricao = NovaDescricao.Trim();
        if (string.IsNullOrWhiteSpace(descricao))
        {
            return;
        }

        Itens.Insert(0, new ItemRascunho(
            descricao,
            string.IsNullOrWhiteSpace(NovaQuantidade) ? null : NovaQuantidade.Trim(),
            string.IsNullOrWhiteSpace(NovaObservacao) ? null : NovaObservacao.Trim()));

        NovaDescricao = string.Empty;
        NovaQuantidade = string.Empty;
        NovaObservacao = string.Empty;

        OnPropertyChanged(nameof(PodeEnviar));
        SolicitarFocoItem?.Invoke();
    }

    [RelayCommand]
    private void AdicionarItemRecorrente(string? sugestao)
    {
        if (string.IsNullOrWhiteSpace(sugestao))
        {
            return;
        }

        Itens.Insert(0, new ItemRascunho(sugestao.Trim(), null, null));
        OnPropertyChanged(nameof(PodeEnviar));
    }

    [RelayCommand]
    private void RemoverItem(ItemRascunho? item)
    {
        if (item is not null && Itens.Remove(item))
        {
            OnPropertyChanged(nameof(PodeEnviar));
        }
    }

    [RelayCommand]
    private async Task EnviarPedidoAsync()
    {
        if (DestinoSelecionado is null)
        {
            ErrorMessage = "Selecione um contato ou grupo antes de enviar.";
            return;
        }

        if (Itens.Count == 0 && !string.IsNullOrWhiteSpace(NovaDescricao))
        {
            AdicionarItem();
        }

        if (Itens.Count == 0)
        {
            ErrorMessage = "Adicione pelo menos um item ao pedido.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            var request = new CriarPedidoRequest
            {
                Titulo = string.IsNullOrWhiteSpace(Titulo) ? null : Titulo.Trim(),
                DestinatarioId = DestinoSelecionado.EhGrupo ? null : DestinoSelecionado.Id,
                GrupoId = DestinoSelecionado.EhGrupo ? DestinoSelecionado.Id : null,
                Itens = Itens
                    .Reverse()
                    .Select(i => new CriarPedidoItemRequest
                    {
                        Descricao = i.Descricao,
                        Quantidade = i.Quantidade,
                        Observacao = i.Observacao
                    })
                    .ToList()
            };

            await apiService.CriarPedidoAsync(request);
            await Shell.Current.GoToAsync("..");
        });
    }
}
