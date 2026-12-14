namespace TrazPraGente.Api.Entities;

public sealed class PedidoItem
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    public required string Descricao { get; set; }
    public string? Quantidade { get; set; }
    public string? Observacao { get; set; }
    public bool Comprado { get; set; }
    public bool EmFalta { get; set; }
    public Guid? CompradoPorId { get; set; }

    public Pedido Pedido { get; set; } = null!;
    public Usuario? CompradoPor { get; set; }
}
