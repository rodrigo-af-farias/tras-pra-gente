using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed partial class AmigosViewModel(
    IApiService apiService,
    IUserSessionService sessionService) : BaseViewModel
{
    [ObservableProperty]
    private string _meuCodigoAmigo = "---";

    [ObservableProperty]
    private string _codigoBusca = string.Empty;

    [ObservableProperty]
    private string _novoNomeGrupo = string.Empty;

    [ObservableProperty]
    private string? _mensagemSucesso;

    public bool TemMensagemSucesso => !string.IsNullOrWhiteSpace(MensagemSucesso);
    public bool TemPendencias => SolicitacoesRecebidas.Count > 0;

    public ObservableCollection<ConexaoDto> SolicitacoesRecebidas { get; } = new();
    public ObservableCollection<ConexaoDto> Amigos { get; } = new();
    public ObservableCollection<GrupoDto> Grupos { get; } = new();

    partial void OnMensagemSucessoChanged(string? value)
        => OnPropertyChanged(nameof(TemMensagemSucesso));

    [RelayCommand]
    private async Task CarregarDadosAsync()
    {
        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;

            if (sessionService.UsuarioAtual is null)
            {
                var perfil = await apiService.ObterPerfilAtualAsync();
                sessionService.DefinirUsuario(perfil);
            }

            MeuCodigoAmigo = sessionService.UsuarioAtual?.CodigoAmigo ?? "---";

            var conexoesTask = apiService.ListarConexoesAsync();
            var gruposTask = apiService.ListarGruposAsync();

            await Task.WhenAll(conexoesTask, gruposTask);

            SolicitacoesRecebidas.Clear();
            Amigos.Clear();

            foreach (var conexao in conexoesTask.Result)
            {
                if (conexao.Status == StatusConexao.Pendente && !conexao.EnviadaPorMim)
                {
                    SolicitacoesRecebidas.Add(conexao);
                }
                else if (conexao.Status == StatusConexao.Aceito)
                {
                    Amigos.Add(conexao);
                }
            }

            Grupos.Clear();
            foreach (var grupo in gruposTask.Result)
            {
                Grupos.Add(grupo);
            }

            OnPropertyChanged(nameof(TemPendencias));
        });
    }

    [RelayCommand]
    private async Task CopiarCodigoAsync()
    {
        if (string.IsNullOrWhiteSpace(MeuCodigoAmigo) || MeuCodigoAmigo == "---")
        {
            return;
        }

        await Clipboard.Default.SetTextAsync(MeuCodigoAmigo);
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
            ErrorMessage = "Informe o código do amigo (ex: CARLOS#849).";
            return;
        }

        await RunSafeAsync(async () =>
        {
            var resultado = await apiService.SolicitarConexaoAsync(CodigoBusca.Trim());
            CodigoBusca = string.Empty;

            if (resultado.Status == StatusConexao.Aceito)
            {
                MensagemSucesso = $"{resultado.Amigo.Nome} agora faz parte dos seus amigos!";
            }
            else
            {
                MensagemSucesso = $"Convite enviado para {resultado.Amigo.Nome}.";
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

    private async Task CarregarDadosInternalAsync()
    {
        var conexoesTask = apiService.ListarConexoesAsync();
        var gruposTask = apiService.ListarGruposAsync();

        await Task.WhenAll(conexoesTask, gruposTask);

        SolicitacoesRecebidas.Clear();
        Amigos.Clear();

        foreach (var conexao in conexoesTask.Result)
        {
            if (conexao.Status == StatusConexao.Pendente && !conexao.EnviadaPorMim)
            {
                SolicitacoesRecebidas.Add(conexao);
            }
            else if (conexao.Status == StatusConexao.Aceito)
            {
                Amigos.Add(conexao);
            }
        }

        Grupos.Clear();
        foreach (var grupo in gruposTask.Result)
        {
            Grupos.Add(grupo);
        }

        OnPropertyChanged(nameof(TemPendencias));
    }
}
