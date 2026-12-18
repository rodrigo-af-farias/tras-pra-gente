using System.ComponentModel.DataAnnotations;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Item individual informado na criação de um novo pedido.
/// </summary>
public sealed record CriarPedidoItemRequest
{
    [Required(ErrorMessage = "A descrição do item é obrigatória.")]
    [StringLength(160, MinimumLength = 1, ErrorMessage = "A descrição deve ter entre 1 e 160 caracteres.")]
    public required string Descricao { get; init; }

    [MaxLength(40)]
    public string? Quantidade { get; init; }

    [MaxLength(200)]
    public string? Observacao { get; init; }
}

/// <summary>
/// Requisição para criar um pedido ("Traz pra Gente") direcionado a um contato (1-para-1) ou a um grupo.
/// O SolicitanteId é sempre obtido do token JWT autenticado no backend.
/// </summary>
public sealed record CriarPedidoRequest : IValidatableObject
{
    [MaxLength(80)]
    public string? Titulo { get; init; }

    public Guid? DestinatarioId { get; init; }

    public Guid? GrupoId { get; init; }

    [Required(ErrorMessage = "Informe pelo menos um item para o pedido.")]
    [MinLength(1, ErrorMessage = "O pedido deve conter pelo menos um item.")]
    public required IReadOnlyList<CriarPedidoItemRequest> Itens { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var possuiDestinatario = DestinatarioId.HasValue && DestinatarioId.Value != Guid.Empty;
        var possuiGrupo = GrupoId.HasValue && GrupoId.Value != Guid.Empty;

        if (possuiDestinatario == possuiGrupo)
        {
            yield return new ValidationResult(
                "Informe exatamente um destino: um contato (DestinatarioId) ou um grupo (GrupoId).",
                [nameof(DestinatarioId), nameof(GrupoId)]);
        }
    }
}
