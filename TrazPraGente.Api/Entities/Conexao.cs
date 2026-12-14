using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Api.Entities;

public sealed class Conexao
{
    public Guid Id { get; set; }
    public Guid UsuarioOrigemId { get; set; }
    public Guid UsuarioDestinoId { get; set; }
    public StatusConexao Status { get; set; } = StatusConexao.Pendente;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public Usuario UsuarioOrigem { get; set; } = null!;
    public Usuario UsuarioDestino { get; set; } = null!;
}
