namespace TrazPraGente.Api.Entities;

public sealed class GrupoMembro
{
    public Guid GrupoId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime EntrouEm { get; set; } = DateTime.UtcNow;

    public Grupo Grupo { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
