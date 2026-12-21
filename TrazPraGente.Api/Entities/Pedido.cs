using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Api.Entities;

public sealed class Pedido
{
    public Guid Id { get; set; }
    public string? Titulo { get; set; }
    public Guid SolicitanteId { get; set; }
    public Guid? DestinatarioId { get; set; }
    public Guid? GrupoId { get; set; }
    public StatusPedido Status { get; set; } = StatusPedido.Aberto;
    public string? MotivoRecusa { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ConcluidoEm { get; set; }

    public Usuario Solicitante { get; set; } = null!;
    public Usuario? Destinatario { get; set; }
    public Grupo? Grupo { get; set; }
    public ICollection<PedidoComprador> CompradoresAtivos { get; set; } = new List<PedidoComprador>();
    public ICollection<PedidoItem> Itens { get; set; } = new List<PedidoItem>();
}
