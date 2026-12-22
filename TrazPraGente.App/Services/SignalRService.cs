using Microsoft.AspNetCore.SignalR.Client;
using TrazPraGente.Shared.Constants;
using TrazPraGente.Shared.DTOs;

namespace TrazPraGente.App.Services;

public interface ISignalRService : IAsyncDisposable
{
    event Action<PedidoItemAtualizadoEvent>? ItemAtualizado;
    event Action<PedidoItemDto>? ItemAdicionado;
    event Action<PedidoItemRemovidoEvent>? ItemRemovido;
    event Action<PedidoStatusAtualizadoEvent>? StatusPedidoAtualizado;
    event Action<PedidoResponse>? NovoPedidoRecebido;
    event Action? Reconnected;

    bool IsConnected { get; }

    Task ConectarAsync(CancellationToken cancellationToken = default);
    Task EntrarNoPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default);
    Task SairDoPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default);
    Task DesconectarAsync();
}

/// <summary>
/// Cliente SignalR para atualização instantânea do check-list do mercado e radar de pedidos.
/// </summary>
public sealed class SignalRService(IFirebaseAuthService authService) : ISignalRService
{
    private HubConnection? _connection;
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    public event Action<PedidoItemAtualizadoEvent>? ItemAtualizado;
    public event Action<PedidoItemDto>? ItemAdicionado;
    public event Action<PedidoItemRemovidoEvent>? ItemRemovido;
    public event Action<PedidoStatusAtualizadoEvent>? StatusPedidoAtualizado;
    public event Action<PedidoResponse>? NovoPedidoRecebido;
    public event Action? Reconnected;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public async Task ConectarAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
        {
            return;
        }

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
            {
                return;
            }

            if (_connection is null)
            {
                var hubUrl = $"{AppConfiguration.ApiBaseUrl}{SignalRConstants.PedidoHubRoute}";

                _connection = new HubConnectionBuilder()
                    .WithUrl(hubUrl, options =>
                    {
                        options.AccessTokenProvider = () => authService.GetIdTokenAsync();
                    })
                    .WithAutomaticReconnect()
                    .Build();

                _connection.On<PedidoItemAtualizadoEvent>(
                    SignalRConstants.ClientEvents.ItemAtualizado,
                    evt => ItemAtualizado?.Invoke(evt));

                _connection.On<PedidoItemDto>(
                    SignalRConstants.ClientEvents.ItemAdicionado,
                    item => ItemAdicionado?.Invoke(item));

                _connection.On<PedidoItemRemovidoEvent>(
                    SignalRConstants.ClientEvents.ItemRemovido,
                    evt => ItemRemovido?.Invoke(evt));

                _connection.On<PedidoStatusAtualizadoEvent>(
                    SignalRConstants.ClientEvents.StatusPedidoAtualizado,
                    evt => StatusPedidoAtualizado?.Invoke(evt));

                _connection.On<PedidoResponse>(
                    SignalRConstants.ClientEvents.NovoPedidoRecebido,
                    pedido => NovoPedidoRecebido?.Invoke(pedido));

                _connection.Reconnected += _ =>
                {
                    Reconnected?.Invoke();
                    return Task.CompletedTask;
                };
            }

            if (_connection.State == HubConnectionState.Disconnected)
            {
                await _connection.StartAsync(cancellationToken);
            }
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public async Task EntrarNoPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default)
    {
        await ConectarAsync(cancellationToken);
        if (_connection is not null)
        {
            await _connection.InvokeAsync(SignalRConstants.HubMethods.EntrarNoPedido, pedidoId, cancellationToken);
        }
    }

    public async Task SairDoPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default)
    {
        if (_connection?.State == HubConnectionState.Connected)
        {
            await _connection.InvokeAsync(SignalRConstants.HubMethods.SairDoPedido, pedidoId, cancellationToken);
        }
    }

    public async Task DesconectarAsync()
    {
        if (_connection is not null)
        {
            await _connection.StopAsync();
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DesconectarAsync();
        _connectLock.Dispose();
    }
}
