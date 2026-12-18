namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Dados de um link temporário de convite gerado pelo usuário autenticado.
/// </summary>
public sealed record ConviteLinkResponse
{
    public required string Token { get; init; }
    public required string Url { get; init; }
    public required DateTime ExpiraEmUtc { get; init; }
    public required int MaxUsos { get; init; }
    public required int UsosAtuais { get; init; }
}

/// <summary>
/// Informações públicas básicas exibidas para confirmar o envio do pedido de conexão via link.
/// </summary>
public sealed record DetalhesConviteLinkResponse
{
    public required string Token { get; init; }
    public required string CriadoPorNome { get; init; }
    public required DateTime ExpiraEmUtc { get; init; }
}
