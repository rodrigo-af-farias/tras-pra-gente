using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.App.Views;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed partial class ContatosViewModel(
    IApiService apiService,
    IUserSessionService sessionService) : BaseViewModel
{
    private bool _dadosCarregados;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAbaContatos))]
    [NotifyPropertyChangedFor(nameof(IsAbaGrupos))]
    [NotifyPropertyChangedFor(nameof(IsAbaConvidar))]
    [NotifyPropertyChangedFor(nameof(AbaContatosBg))]
    [NotifyPropertyChangedFor(nameof(AbaContatosText))]
    [NotifyPropertyChangedFor(nameof(AbaGruposBg))]
    [NotifyPropertyChangedFor(nameof(AbaGruposText))]
    [NotifyPropertyChangedFor(nameof(AbaConvidarBg))]
    [NotifyPropertyChangedFor(nameof(AbaConvidarText))]
    private string _abaSelecionada = "contatos";

    [ObservableProperty]
    private string _meuCodigoContato = "---";

    [ObservableProperty]
    private string _codigoBusca = string.Empty;

    [ObservableProperty]
    private string _novoNomeGrupo = string.Empty;

    [ObservableProperty]
    private string? _mensagemSucesso;

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color ActiveBg => IsDark ? Color.FromArgb("#EA580C") : Color.FromArgb("#F97316");
    private static Color InactiveBg => IsDark ? Color.FromArgb("#1E1E1E") : Colors.White;
    private static Color InactiveText => IsDark ? Color.FromArgb("#A1A1AA") : Color.FromArgb("#71717A");

    public bool IsAbaContatos => AbaSelecionada == "contatos";
    public bool IsAbaGrupos => AbaSelecionada == "grupos";
    public bool IsAbaConvidar => AbaSelecionada == "convidar";

    public Color AbaContatosBg => IsAbaContatos ? ActiveBg : InactiveBg;
    public Color AbaContatosText => IsAbaContatos ? Colors.White : InactiveText;
    public Color AbaGruposBg => IsAbaGrupos ? ActiveBg : InactiveBg;
    public Color AbaGruposText => IsAbaGrupos ? Colors.White : InactiveText;
    public Color AbaConvidarBg => IsAbaConvidar ? ActiveBg : InactiveBg;
    public Color AbaConvidarText => IsAbaConvidar ? Colors.White : InactiveText;

    public bool TemMensagemSucesso => !string.IsNullOrWhiteSpace(MensagemSucesso);
    public bool TemPendencias => SolicitacoesRecebidas.Count > 0;
    public bool SemContatos => _dadosCarregados && Contatos.Count == 0 && !TemPendencias;
    public bool SemGrupos => _dadosCarregados && Grupos.Count == 0;

    public ObservableCollection<ConexaoDto> SolicitacoesRecebidas { get; } = new();
    public ObservableCollection<ConexaoDto> Contatos { get; } = new();
    public ObservableCollection<GrupoDto> Grupos { get; } = new();

    partial void OnMensagemSucessoChanged(string? value)
        => OnPropertyChanged(nameof(TemMensagemSucesso));

    [RelayCommand]
    private void SelecionarAba(string aba)
    {
        if (string.IsNullOrWhiteSpace(aba))
        {
            return;
        }

        MensagemSucesso = null;
        ErrorMessage = null;
        AbaSelecionada = aba.ToLowerInvariant();
    }

    [RelayCommand]
    private async Task CarregarDadosAsync()
    {
        OnPropertyChanged(nameof(AbaContatosBg));
        OnPropertyChanged(nameof(AbaContatosText));
        OnPropertyChanged(nameof(AbaGruposBg));
        OnPropertyChanged(nameof(AbaGruposText));
        OnPropertyChanged(nameof(AbaConvidarBg));
        OnPropertyChanged(nameof(AbaConvidarText));

        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;

            if (sessionService.UsuarioAtual is null)
            {
                var perfil = await apiService.ObterPerfilAtualAsync();
                sessionService.DefinirUsuario(perfil);
            }

            MeuCodigoContato = sessionService.UsuarioAtual?.CodigoContato ?? "---";

            var conexoesTask = apiService.ListarConexoesAsync();
            var gruposTask = apiService.ListarGruposAsync();

            await Task.WhenAll(conexoesTask, gruposTask);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                SolicitacoesRecebidas.Clear();
                Contatos.Clear();

                foreach (var conexao in conexoesTask.Result)
                {
                    if (conexao.Status == StatusConexao.Pendente && !conexao.EnviadaPorMim)
                    {
                        SolicitacoesRecebidas.Add(conexao);
                    }
                    else if (conexao.Status == StatusConexao.Aceito)
                    {
                        Contatos.Add(conexao);
                    }
                }

                Grupos.Clear();
                foreach (var grupo in gruposTask.Result)
                {
                    Grupos.Add(grupo);
                }

                _dadosCarregados = true;
                OnPropertyChanged(nameof(TemPendencias));
                OnPropertyChanged(nameof(SemContatos));
                OnPropertyChanged(nameof(SemGrupos));
            });
        });
    }

    [RelayCommand]
    private async Task CopiarCodigoAsync()
    {
        if (string.IsNullOrWhiteSpace(MeuCodigoContato) || MeuCodigoContato == "---")
        {
            return;
        }

        await Clipboard.Default.SetTextAsync(MeuCodigoContato);
        MensagemSucesso = "Código copiado para a área de transferência!";
    }

    [RelayCommand]
    private async Task CopiarLinkConviteAsync()
    {
        await RunSafeAsync(async () =>
        {
            var convite = await apiService.CriarConviteLinkAsync();
            await Clipboard.Default.SetTextAsync(convite.Url);
            MensagemSucesso = "Link de convite copiado (uso único, válido por 48h)!";
        });
    }

    [RelayCommand]
    private async Task RevogarLinksAsync()
    {
        await RunSafeAsync(async () =>
        {
            await apiService.RevogarConvitesLinkAsync();
            MensagemSucesso = "Todos os seus links de convite pendentes foram revogados.";
        });
    }

    [RelayCommand]
    private async Task ConvidarWhatsAppAsync()
    {
        await RunSafeAsync(async () =>
        {
            var convite = await apiService.CriarConviteLinkAsync();
            var texto = $"Oi! Vamos nos conectar no app Traz pra Gente. Clique no link para enviar seu pedido de conexão (válido por 48h): {convite.Url}";
            var whatsappUri = new Uri($"https://wa.me/?text={Uri.EscapeDataString(texto)}");

            if (await Launcher.Default.CanOpenAsync(whatsappUri))
            {
                await Launcher.Default.OpenAsync(whatsappUri);
            }
            else
            {
                await Share.Default.RequestAsync(new ShareTextRequest
                {
                    Title = "Convidar para o Traz pra Gente",
                    Text = texto
                });
            }
        });
    }

    [RelayCommand]
    private async Task EnviarConviteAsync()
    {
        if (string.IsNullOrWhiteSpace(CodigoBusca))
        {
            ErrorMessage = "Informe o código do contato (ex: CARLOS#849).";
            return;
        }

        await RunSafeAsync(async () =>
        {
            var resultado = await apiService.SolicitarConexaoAsync(CodigoBusca.Trim());
            CodigoBusca = string.Empty;

            if (resultado.Status == StatusConexao.Aceito)
            {
                MensagemSucesso = $"{resultado.Contato.Nome} agora faz parte dos seus contatos!";
            }
            else
            {
                MensagemSucesso = $"Convite enviado para {resultado.Contato.Nome}.";
            }

            await CarregarDadosInternalAsync();
        });
    }

    [RelayCommand]
    private async Task AceitarConexaoAsync(ConexaoDto? conexao)
    {
        if (conexao is null)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            await apiService.ResponderConexaoAsync(conexao.Id, aceitar: true);
            await CarregarDadosInternalAsync();
        });
    }

    [RelayCommand]
    private async Task RecusarConexaoAsync(ConexaoDto? conexao)
    {
        if (conexao is null)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            await apiService.ResponderConexaoAsync(conexao.Id, aceitar: false);
            await CarregarDadosInternalAsync();
        });
    }

    [RelayCommand]
    private async Task RemoverConexaoAsync(ConexaoDto? conexao)
    {
        if (conexao is null)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await page.DisplayAlertAsync(
                "Remover contato",
                $"Deseja remover {conexao.Contato.Nome} dos seus contatos?\n\nVocê também deixará de aparecer na lista dele(a).",
                "Remover",
                "Cancelar");

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            await apiService.RemoverConexaoAsync(conexao.Id);
            MensagemSucesso = $"{conexao.Contato.Nome} foi removido dos seus contatos.";
            await CarregarDadosInternalAsync();
        });
    }

    [RelayCommand]
    private async Task CriarGrupoAsync()
    {
        if (string.IsNullOrWhiteSpace(NovoNomeGrupo))
        {
            ErrorMessage = "Informe o nome do grupo (ex: Casa, Churrasco).";
            return;
        }

        await RunSafeAsync(async () =>
        {
            await apiService.CriarGrupoAsync(new CriarGrupoRequest
            {
                Nome = NovoNomeGrupo.Trim()
            });

            NovoNomeGrupo = string.Empty;
            MensagemSucesso = "Grupo criado com sucesso!";
            await CarregarDadosInternalAsync();
        });
    }

    [RelayCommand]
    private Task AbrirGrupoAsync(GrupoDto? grupo)
    {
        if (grupo is null || IsBusy || Shell.Current is null)
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync($"{nameof(GrupoDetalhePage)}?grupoId={grupo.Id}");
    }

    private async Task CarregarDadosInternalAsync()
    {
        var conexoesTask = apiService.ListarConexoesAsync();
        var gruposTask = apiService.ListarGruposAsync();

        await Task.WhenAll(conexoesTask, gruposTask);

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            SolicitacoesRecebidas.Clear();
            Contatos.Clear();

            foreach (var conexao in conexoesTask.Result)
            {
                if (conexao.Status == StatusConexao.Pendente && !conexao.EnviadaPorMim)
                {
                    SolicitacoesRecebidas.Add(conexao);
                }
                else if (conexao.Status == StatusConexao.Aceito)
                {
                    Contatos.Add(conexao);
                }
            }

            Grupos.Clear();
            foreach (var grupo in gruposTask.Result)
            {
                Grupos.Add(grupo);
            }

            _dadosCarregados = true;
            OnPropertyChanged(nameof(TemPendencias));
            OnPropertyChanged(nameof(SemContatos));
            OnPropertyChanged(nameof(SemGrupos));
        });
    }
}
