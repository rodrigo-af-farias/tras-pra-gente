namespace TrazPraGente.Shared.Constants;

/// <summary>
/// Rotas e nomes de eventos utilizados pelo SignalR para sincronização em tempo real.
/// </summary>
public static class SignalRConstants
{
    public const string PedidoHubRoute = "/hubs/pedidos";

    public static class HubMethods
    {
        public const string EntrarNoPedido = "EntrarNoPedido";
        public const string SairDoPedido = "SairDoPedido";
    }

    public static class ClientEvents
    {
        public const string ItemAtualizado = "ItemAtualizado";
        public const string ItemAdicionado = "ItemAdicionado";
        public const string ItemRemovido = "ItemRemovido";
        public const string StatusPedidoAtualizado = "StatusPedidoAtualizado";
        public const string NovoPedidoRecebido = "NovoPedidoRecebido";
    }
}
