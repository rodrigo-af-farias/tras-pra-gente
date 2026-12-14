namespace TrazPraGente.Api.Entities;

public sealed class Grupo
{
    public Guid Id { get; set; }
    public required string Nome { get; set; }
    public Guid CriadoPorId { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Usuario CriadoPor { get; set; } = null!;
    public ICollection<GrupoMembro> Membros { get; set; } = new List<GrupoMembro>();
    public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
}
