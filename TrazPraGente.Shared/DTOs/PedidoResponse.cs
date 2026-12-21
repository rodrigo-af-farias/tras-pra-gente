using System.ComponentModel.DataAnnotations;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Representação completa de um pedido ("Traz pra Gente") com seus itens.
/// </summary>
public sealed record PedidoResponse
{
    public required Guid Id { get; init; }
    public string? Titulo { get; init; }
    public required Guid SolicitanteId { get; init; }
    public required string SolicitanteNome { get; init; }
    public Guid? DestinatarioId { get; init; }
    public string? DestinatarioNome { get; init; }
    public Guid? GrupoId { get; init; }
    public string? GrupoNome { get; init; }
    public required StatusPedido Status { get; init; }
    public string? MotivoRecusa { get; init; }
    public required DateTime CriadoEm { get; init; }
    public DateTime? ConcluidoEm { get; init; }
    public IReadOnlyList<UsuarioResumoDto> CompradoresAtivos { get; init; } = Array.Empty<UsuarioResumoDto>();
    public IReadOnlyList<PedidoItemDto> Itens { get; init; } = Array.Empty<PedidoItemDto>();
}

/// <summary>
/// Requisição para alterar o status de um pedido (ex: NoMercado, Concluido, Cancelado ou Recusado).
/// </summary>
public sealed record AtualizarStatusPedidoRequest
{
    public required StatusPedido Status { get; init; }

    [MaxLength(240)]
    public string? MotivoRecusa { get; init; }

    /// <summary>
    /// Em pedidos de grupo, quando true e Status = Concluido, encerra apenas a participação
    /// do comprador atual se ainda houver itens pendentes, mantendo o pedido ativo para o grupo.
    /// </summary>
    public bool FinalizarParcial { get; init; }

    /// <summary>
    /// Quando true, remove o usuário atual da lista de compradores ativos sem encerrar o pedido.
    /// </summary>
    public bool AbandonarCompra { get; init; }
}
