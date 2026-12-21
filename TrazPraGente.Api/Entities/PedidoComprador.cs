namespace TrazPraGente.Api.Entities;

public sealed class PedidoComprador
{
    public Guid PedidoId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime IniciadoEm { get; set; } = DateTime.UtcNow;

    public Pedido Pedido { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
