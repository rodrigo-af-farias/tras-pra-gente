using System.ComponentModel.DataAnnotations;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Representa uma conexão de contato (pendente, aceita ou bloqueada) sob a perspectiva do usuário autenticado.
/// </summary>
public sealed record ConexaoDto
{
    public required Guid Id { get; init; }
    public required Guid UsuarioOrigemId { get; init; }
    public required Guid UsuarioDestinoId { get; init; }
    public required UsuarioResumoDto Contato { get; init; }
    public required StatusConexao Status { get; init; }
    public required bool EnviadaPorMim { get; init; }
    public required DateTime CriadoEm { get; init; }
}

/// <summary>
/// Requisição para enviar um pedido de conexão utilizando o código único do contato (ex: CARLOS#849).
/// </summary>
public sealed record SolicitarConexaoRequest
{
    [Required(ErrorMessage = "Informe o código do contato.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Código de contato inválido.")]
    public required string CodigoContato { get; init; }
}

/// <summary>
/// Requisição para responder a uma solicitação de conexão pendente ou bloquear uma conexão.
/// </summary>
public sealed record ResponderConexaoRequest
{
    public required bool Aceitar { get; init; }
    public bool Bloquear { get; init; }
}
