using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using TrazPraGente.App.Services;
using TrazPraGente.App.Views;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.App.ViewModels;

public sealed class HistoricoPedidoItem(PedidoResponse pedido)
{
    public PedidoResponse Pedido { get; } = pedido;
    public Guid Id => Pedido.Id;
    public string TituloExibicao => string.IsNullOrWhiteSpace(Pedido.Titulo) ? "Lista Rápida" : Pedido.Titulo;
    public string Contexto => !string.IsNullOrWhiteSpace(Pedido.GrupoNome)
        ? $"Grupo: {Pedido.GrupoNome}"
        : (Pedido.DestinatarioId == Pedido.SolicitanteId
            ? "Minha lista"
            : $"{Pedido.SolicitanteNome} → {Pedido.DestinatarioNome ?? "Contato"}");

    public string DataTexto
    {
        get
        {
            var dataLocal = (Pedido.ConcluidoEm ?? Pedido.CriadoEm).ToLocalTime();
            return dataLocal.ToString("dd/MM/yyyy 'às' HH:mm");
        }
    }

    public bool IsRecusado => Pedido.Status == StatusPedido.Recusado;
    public bool FinalizadoIncompleto => Pedido.Status == StatusPedido.Concluido
        && Pedido.Itens.Any(i => !i.Comprado && !i.EmFalta);
    public Color StatusColor => IsRecusado
        ? (Application.Current?.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#E06C75") : Color.FromArgb("#9E2A2B"))
        : Color.FromArgb("#16A34A");
    public string? MotivoRecusa => Pedido.MotivoRecusa;
    public bool TemMotivoRecusa => !string.IsNullOrWhiteSpace(MotivoRecusa);

    public string ResumoItens
    {
        get
        {
            if (IsRecusado)
            {
                var unidade = Pedido.Itens.Count == 1 ? "item" : "itens";
                return $"Recusado • {Pedido.Itens.Count} {unidade}";
            }

            var comprados = Pedido.Itens.Count(i => i.Comprado);
            var faltas = Pedido.Itens.Count(i => i.EmFalta);
            var sufixoFalta = faltas > 0 ? $" • {faltas} em falta" : string.Empty;
            return $"{comprados}/{Pedido.Itens.Count} comprados{sufixoFalta}";
        }
    }
}

public sealed partial class HistoricoViewModel(IApiService apiService) : BaseViewModel
{
    private bool _dadosCarregados;

    public ObservableCollection<HistoricoPedidoItem> Concluidos { get; } = new();

    public bool TemHistorico => Concluidos.Count > 0;
    public bool SemHistorico => _dadosCarregados && !TemHistorico;

    [RelayCommand]
    private async Task CarregarHistoricoAsync()
    {
        await RunSafeAsync(async () =>
        {
            var recebidosTask = apiService.ListarPedidosRecebidosAsync(incluirConcluidos: true);
            var enviadosTask = apiService.ListarPedidosEnviadosAsync(incluirConcluidos: true);

            await Task.WhenAll(recebidosTask, enviadosTask);

            var unificados = recebidosTask.Result
                .Concat(enviadosTask.Result)
                .Where(p => p.Status is StatusPedido.Concluido or StatusPedido.Recusado)
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .OrderByDescending(p => p.ConcluidoEm ?? p.CriadoEm)
                .ToList();

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Concluidos.Clear();
                foreach (var pedido in unificados)
                {
                    Concluidos.Add(new HistoricoPedidoItem(pedido));
                }

                _dadosCarregados = true;
                OnPropertyChanged(nameof(TemHistorico));
                OnPropertyChanged(nameof(SemHistorico));
            });
        });
    }

    [RelayCommand]
    private Task AbrirDetalhesAsync(HistoricoPedidoItem? item)
    {
        if (item is null || Shell.Current is null)
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync($"{nameof(MercadoPage)}?pedidoId={item.Id}");
    }
}
