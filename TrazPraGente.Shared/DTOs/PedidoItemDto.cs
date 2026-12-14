namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Representa um item pertencente a um pedido no check-list do mercado.
/// </summary>
public sealed record PedidoItemDto
{
    public required Guid Id { get; init; }
    public required Guid PedidoId { get; init; }
    public required string Descricao { get; init; }
    public string? Quantidade { get; init; }
    public string? Observacao { get; init; }
    public required bool Comprado { get; init; }
    public required bool EmFalta { get; init; }
    public Guid? CompradoPorId { get; init; }
    public string? CompradoPorNome { get; init; }
}
