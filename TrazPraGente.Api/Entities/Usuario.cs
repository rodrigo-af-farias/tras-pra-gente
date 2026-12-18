using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Api.Entities;

public sealed class Usuario
{
    public Guid Id { get; set; }
    public required string FirebaseUid { get; set; }
    public required string Nome { get; set; }
    public string? Email { get; set; }
    public required string CodigoContato { get; set; }
    public string? FcmToken { get; set; }
    public PlanoUsuario Plano { get; set; } = PlanoUsuario.Free;
    public DateTime? PlanoExpiraEm { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public ICollection<Conexao> ConexoesEnviadas { get; set; } = new List<Conexao>();
    public ICollection<Conexao> ConexoesRecebidas { get; set; } = new List<Conexao>();
    public ICollection<Grupo> GruposCriados { get; set; } = new List<Grupo>();
    public ICollection<GrupoMembro> GruposMembro { get; set; } = new List<GrupoMembro>();
    public ICollection<Pedido> PedidosSolicitados { get; set; } = new List<Pedido>();
    public ICollection<Pedido> PedidosRecebidos { get; set; } = new List<Pedido>();
}
