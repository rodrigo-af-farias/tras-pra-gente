using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.Constants;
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
        ? (IsDark ? Color.FromArgb("#FB923C") : Color.FromArgb("#EA580C"))
        : (IsDark ? Color.FromArgb("#2DD4BF") : Color.FromArgb("#0D9488")));

    public Color CardBackgroundColor => Selecionado
        ? (IsDark ? Color.FromArgb("#2D160B") : Color.FromArgb("#FFEDD5"))
        : (IsDark ? Color.FromArgb("#1E1E1E") : Colors.White);

    public Brush CardStroke => new SolidColorBrush(Selecionado
        ? (IsDark ? Color.FromArgb("#EA580C") : Color.FromArgb("#F97316"))
        : (IsDark ? Color.FromArgb("#2E2E32") : Color.FromArgb("#E4E4E7")));

    public Color CardTitleColor => Selecionado
        ? (IsDark ? Color.FromArgb("#FDBA74") : Color.FromArgb("#9A3412"))
        : (IsDark ? Color.FromArgb("#F4F4F5") : Color.FromArgb("#18181B"));

    public Color CardSubtitleColor => Selecionado
        ? (IsDark ? Color.FromArgb("#FB923C") : Color.FromArgb("#C2410C"))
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

    public ObservableCollection<DestinoPedidoOption> Destinos { get; } = new();
    public ObservableCollection<ItemRascunho> Itens { get; } = new();
    public IReadOnlyList<string> TitulosSugeridos => TitulosRapidos.Padrao;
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

    public bool PodeEnviar => Itens.Count > 0 && DestinoSelecionado is not null && !IsBusy;

    [RelayCommand]
    private async Task CarregarDestinosAsync()
    {
        // Mostra e seleciona "Para mim" imediatamente (0ms) se já houver usuário em sessão.
        if (Destinos.Count == 0 && sessionService.UsuarioAtual is { } usuarioEmCache)
        {
            var paraMimInicial = new DestinoPedidoOption(
                usuarioEmCache.Id,
                "Para mim",
                ehGrupo: false,
                "Minha lista");
            Destinos.Add(paraMimInicial);
            SelecionarDestino(paraMimInicial);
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

            var novosDestinos = new List<DestinoPedidoOption>();

            if (sessionService.UsuarioAtual is { } usuarioAtual)
            {
                novosDestinos.Add(new DestinoPedidoOption(
                    usuarioAtual.Id,
                    "Para mim",
                    ehGrupo: false,
                    "Minha lista"));
            }

            foreach (var grupo in gruposTask.Result)
            {
                novosDestinos.Add(new DestinoPedidoOption(
                    grupo.Id,
                    grupo.Nome,
                    ehGrupo: true,
                    $"{grupo.Membros.Count} pessoas"));
            }

            foreach (var conexao in conexoesTask.Result.Where(c => c.Status == StatusConexao.Aceito))
            {
                novosDestinos.Add(new DestinoPedidoOption(
                    conexao.Contato.Id,
                    conexao.Contato.Nome,
                    ehGrupo: false,
                    conexao.Contato.CodigoContato));
            }

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Destinos.Clear();
                foreach (var d in novosDestinos)
                {
                    Destinos.Add(d);
                }

                var restaurado = selecionadoAnteriorId.HasValue
                    ? Destinos.FirstOrDefault(d => d.Id == selecionadoAnteriorId.Value && d.EhGrupo == selecionadoAnteriorGrupo)
                    : null;

                if (restaurado is not null)
                {
                    SelecionarDestino(restaurado);
                }
                else if (Destinos.Count > 0)
                {
                    SelecionarDestino(Destinos[0]);
                }
            });
        }, showBusy: false);
    }

    [RelayCommand]
    private void SelecionarDestino(DestinoPedidoOption? destino)
    {
        if (destino is null)
        {
            return;
        }

        foreach (var item in Destinos)
        {
            item.Selecionado = item.Id == destino.Id && item.EhGrupo == destino.EhGrupo;
        }

        DestinoSelecionado = destino;
        OnPropertyChanged(nameof(PodeEnviar));
    }

    [RelayCommand]
    private void SelecionarTituloRapido(string? tituloSugerido)
    {
        if (!string.IsNullOrWhiteSpace(tituloSugerido))
        {
            Titulo = tituloSugerido;
        }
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
