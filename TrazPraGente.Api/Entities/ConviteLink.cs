namespace TrazPraGente.Api.Entities;

public sealed class ConviteLink
{
    public Guid Id { get; set; }
    public required string Token { get; set; }
    public Guid CriadoPorId { get; set; }
    public DateTime ExpiraEm { get; set; }
    public int MaxUsos { get; set; } = 1;
    public int UsosAtuais { get; set; }
    public bool Revogado { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Usuario CriadoPor { get; set; } = null!;
}
