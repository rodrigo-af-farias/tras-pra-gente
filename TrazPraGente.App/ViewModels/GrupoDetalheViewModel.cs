using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed class GrupoMembroItemViewModel(
    GrupoMembroDto dto,
    bool ehCriadorDoGrupo,
    bool usuarioAtualEhCriador,
    bool ehUsuarioAtual)
{
    public Guid UsuarioId { get; } = dto.UsuarioId;
    public string Nome { get; } = dto.Nome;
    public string CodigoContato { get; } = dto.CodigoContato;
    public bool EhCriador { get; } = ehCriadorDoGrupo;
    public bool PodeRemover { get; } = usuarioAtualEhCriador && !ehUsuarioAtual;
}

[QueryProperty(nameof(GrupoIdTexto), "grupoId")]
public sealed partial class GrupoDetalheViewModel(
    IApiService apiService,
    IUserSessionService sessionService) : BaseViewModel
{
    private Guid _grupoId;
    private bool _apareceu;
    private bool _dadosCarregados;

    [ObservableProperty]
    private string _grupoIdTexto = string.Empty;

    [ObservableProperty]
    private string _tituloPagina = "Gerenciar Grupo";

    [ObservableProperty]
    private string _nomeGrupo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NaoEhCriador))]
    private bool _ehCriador;

    [ObservableProperty]
    private string? _mensagemSucesso;

    public bool NaoEhCriador => _dadosCarregados && !EhCriador;
    public bool TemMensagemSucesso => !string.IsNullOrWhiteSpace(MensagemSucesso);
    public bool TemContatosDisponiveis => ContatosDisponiveis.Count > 0;
    public bool SemContatosDisponiveis => _dadosCarregados && ContatosDisponiveis.Count == 0;

    public ObservableCollection<GrupoMembroItemViewModel> Membros { get; } = new();
    public ObservableCollection<UsuarioResumoDto> ContatosDisponiveis { get; } = new();

    partial void OnMensagemSucessoChanged(string? value)
        => OnPropertyChanged(nameof(TemMensagemSucesso));

    partial void OnGrupoIdTextoChanged(string value)
    {
        if (Guid.TryParse(value, out var parsed))
        {
            _grupoId = parsed;
            if (_apareceu)
            {
                _ = CarregarGrupoAsync();
            }
        }
    }

    public Task InicializarAsync()
    {
        _apareceu = true;
        return _grupoId == Guid.Empty ? Task.CompletedTask : CarregarGrupoAsync();
    }

    [RelayCommand]
    private async Task CarregarGrupoAsync()
    {
        if (_grupoId == Guid.Empty)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;

            if (sessionService.UsuarioAtual is null)
            {
                var perfil = await apiService.ObterPerfilAtualAsync();
                sessionService.DefinirUsuario(perfil);
            }

            var grupoTask = apiService.ObterGrupoAsync(_grupoId);
            var conexoesTask = apiService.ListarConexoesAsync();

            await Task.WhenAll(grupoTask, conexoesTask);

            await AplicarDadosNaTelaAsync(grupoTask.Result, conexoesTask.Result);
        });
    }

    [RelayCommand]
    private async Task SalvarNomeAsync()
    {
        if (!EhCriador)
        {
            return;
        }

        var nomeLimpo = (NomeGrupo ?? string.Empty).Trim();
        if (nomeLimpo.Length < 2)
        {
            ErrorMessage = "O nome do grupo deve ter pelo menos 2 caracteres.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;
            var atualizado = await apiService.AtualizarGrupoAsync(
                _grupoId,
                new AtualizarGrupoRequest { Nome = nomeLimpo });

            NomeGrupo = atualizado.Nome;
            TituloPagina = atualizado.Nome;
            MensagemSucesso = "Nome do grupo atualizado!";
        });
    }

    [RelayCommand]
    private async Task AdicionarMembroAsync(UsuarioResumoDto? contato)
    {
        if (contato is null)
        {
            return;
        }

        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;
            var grupoAtualizado = await apiService.AdicionarMembroGrupoAsync(_grupoId, contato.Id);
            var conexoes = await apiService.ListarConexoesAsync();

            await AplicarDadosNaTelaAsync(grupoAtualizado, conexoes);
            MensagemSucesso = $"{contato.Nome} foi adicionado ao grupo.";
        });
    }

    [RelayCommand]
    private async Task RemoverMembroAsync(GrupoMembroItemViewModel? membro)
    {
        if (membro is null || !membro.PodeRemover)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Remover membro",
                    $"Deseja remover {membro.Nome} deste grupo?",
                    "Remover",
                    "Cancelar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            MensagemSucesso = null;
            await apiService.RemoverMembroGrupoAsync(_grupoId, membro.UsuarioId);

            var grupoTask = apiService.ObterGrupoAsync(_grupoId);
            var conexoesTask = apiService.ListarConexoesAsync();
            await Task.WhenAll(grupoTask, conexoesTask);

            await AplicarDadosNaTelaAsync(grupoTask.Result, conexoesTask.Result);
            MensagemSucesso = $"{membro.Nome} foi removido do grupo.";
        });
    }

    [RelayCommand]
    private async Task ExcluirGrupoAsync()
    {
        if (!EhCriador)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Excluir grupo",
                    $"Deseja excluir o grupo \"{TituloPagina}\"?\n\nTodos os membros serão removidos e os pedidos vinculados a este grupo serão apagados.",
                    "Excluir",
                    "Cancelar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            await apiService.ExcluirGrupoAsync(_grupoId);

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
    private async Task SairDoGrupoAsync()
    {
        var meuId = sessionService.UsuarioAtual?.Id;
        if (EhCriador || !meuId.HasValue)
        {
            return;
        }

        var page = Shell.Current?.CurrentPage;
        if (page is not null)
        {
            var confirmar = await MainThread.InvokeOnMainThreadAsync(() =>
                page.DisplayAlertAsync(
                    "Sair do grupo",
                    $"Deseja sair do grupo \"{TituloPagina}\"?",
                    "Sair",
                    "Cancelar"));

            if (!confirmar)
            {
                return;
            }
        }

        await RunSafeAsync(async () =>
        {
            await apiService.RemoverMembroGrupoAsync(_grupoId, meuId.Value);

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.GoToAsync("..");
                }
            });
        });
    }

    private Task AplicarDadosNaTelaAsync(GrupoDto grupo, IReadOnlyList<ConexaoDto> conexoes)
    {
        var meuId = sessionService.UsuarioAtual?.Id ?? Guid.Empty;
        var souCriador = grupo.CriadoPorId == meuId;
        var idsNoGrupo = grupo.Membros.Select(m => m.UsuarioId).ToHashSet();

        var disponiveis = conexoes
            .Where(c => c.Status == StatusConexao.Aceito && !idsNoGrupo.Contains(c.Contato.Id))
            .Select(c => c.Contato)
            .OrderBy(c => c.Nome)
            .ToList();

        return MainThread.InvokeOnMainThreadAsync(() =>
        {
            TituloPagina = grupo.Nome;
            NomeGrupo = grupo.Nome;
            EhCriador = souCriador;

            Membros.Clear();
            foreach (var membro in grupo.Membros)
            {
                Membros.Add(new GrupoMembroItemViewModel(
                    membro,
                    ehCriadorDoGrupo: membro.UsuarioId == grupo.CriadoPorId,
                    usuarioAtualEhCriador: souCriador,
                    ehUsuarioAtual: membro.UsuarioId == meuId));
            }

            ContatosDisponiveis.Clear();
            foreach (var contato in disponiveis)
            {
                ContatosDisponiveis.Add(contato);
            }

            _dadosCarregados = true;
            OnPropertyChanged(nameof(NaoEhCriador));
            OnPropertyChanged(nameof(TemContatosDisponiveis));
            OnPropertyChanged(nameof(SemContatosDisponiveis));
        });
    }
}
