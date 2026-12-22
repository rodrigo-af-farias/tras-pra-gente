using System.ComponentModel.DataAnnotations;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Requisição para atualizar o estado de um item no check-list do mercado (riscado como comprado ou marcado em falta).
/// </summary>
public sealed record AtualizarStatusItemRequest : IValidatableObject
{
    public required bool Comprado { get; init; }
    public required bool EmFalta { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Comprado && EmFalta)
        {
            yield return new ValidationResult(
                "Um item não pode estar marcado como comprado e em falta ao mesmo tempo.",
                [nameof(Comprado), nameof(EmFalta)]);
        }
    }
}

/// <summary>
/// Evento transmitido via SignalR quando um item de pedido é atualizado em tempo real.
/// </summary>
public sealed record PedidoItemAtualizadoEvent
{
    public required Guid PedidoId { get; init; }
    public required Guid ItemId { get; init; }
    public required bool Comprado { get; init; }
    public required bool EmFalta { get; init; }
    public Guid? CompradoPorId { get; init; }
    public string? CompradoPorNome { get; init; }
    public required DateTime AtualizadoEmUtc { get; init; }
}

/// <summary>
/// Evento transmitido via SignalR quando um item é removido do pedido pelo criador.
/// </summary>
public sealed record PedidoItemRemovidoEvent
{
    public required Guid PedidoId { get; init; }
    public required Guid ItemId { get; init; }
}

/// <summary>
/// Evento transmitido via SignalR quando o status geral de um pedido é alterado em tempo real.
/// </summary>
public sealed record PedidoStatusAtualizadoEvent
{
    public required Guid PedidoId { get; init; }
    public required StatusPedido Status { get; init; }
    public string? MotivoRecusa { get; init; }
    public required Guid AtualizadoPorId { get; init; }
    public required string AtualizadoPorNome { get; init; }
    public required DateTime AtualizadoEmUtc { get; init; }
    public DateTime? ConcluidoEm { get; init; }
    public IReadOnlyList<UsuarioResumoDto> CompradoresAtivos { get; init; } = Array.Empty<UsuarioResumoDto>();
}
