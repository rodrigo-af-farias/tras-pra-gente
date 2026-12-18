using System.ComponentModel.DataAnnotations;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Dados completos do perfil do usuário autenticado.
/// </summary>
public sealed record UsuarioDto
{
    public required Guid Id { get; init; }
    public required string Nome { get; init; }
    public string? Email { get; init; }
    public required string CodigoContato { get; init; }
    public required PlanoUsuario Plano { get; init; }
    public DateTime? PlanoExpiraEm { get; init; }
    public required DateTime CriadoEm { get; init; }
}

/// <summary>
/// Representação resumida de um usuário para exibição em listas de contatos, grupos e pedidos.
/// </summary>
public sealed record UsuarioResumoDto
{
    public required Guid Id { get; init; }
    public required string Nome { get; init; }
    public required string CodigoContato { get; init; }
}

/// <summary>
/// Requisição para sincronizar ou criar o perfil do usuário autenticado pós-login no Firebase.
/// O FirebaseUid é sempre extraído das Claims do JWT no backend.
/// </summary>
public sealed record SincronizarUsuarioRequest
{
    [Required(ErrorMessage = "O nome é obrigatório.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "O nome deve ter entre 2 e 120 caracteres.")]
    public required string Nome { get; init; }

    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    [MaxLength(200)]
    public string? Email { get; init; }

    [MaxLength(512)]
    public string? FcmToken { get; init; }
}

/// <summary>
/// Requisição para atualizar o token de notificações push (FCM) do usuário autenticado.
/// </summary>
public sealed record AtualizarFcmTokenRequest
{
    [Required(ErrorMessage = "O token FCM é obrigatório.")]
    [MaxLength(512)]
    public required string FcmToken { get; init; }
}
