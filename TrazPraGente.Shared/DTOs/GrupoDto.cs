using System.ComponentModel.DataAnnotations;

namespace TrazPraGente.Shared.DTOs;

/// <summary>
/// Representa um membro pertencente a um grupo (ex: "Casa", "Churrasco").
/// </summary>
public sealed record GrupoMembroDto
{
    public required Guid UsuarioId { get; init; }
    public required string Nome { get; init; }
    public required string CodigoContato { get; init; }
    public required DateTime EntrouEm { get; init; }
}

/// <summary>
/// Representa um grupo compartilhado de usuários.
/// </summary>
public sealed record GrupoDto
{
    public required Guid Id { get; init; }
    public required string Nome { get; init; }
    public required Guid CriadoPorId { get; init; }
    public required DateTime CriadoEm { get; init; }
    public IReadOnlyList<GrupoMembroDto> Membros { get; init; } = Array.Empty<GrupoMembroDto>();
}

/// <summary>
/// Requisição para criação de um novo grupo pelo usuário autenticado.
/// </summary>
public sealed record CriarGrupoRequest
{
    [Required(ErrorMessage = "O nome do grupo é obrigatório.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "O nome do grupo deve ter entre 2 e 80 caracteres.")]
    public required string Nome { get; init; }

    public IReadOnlyList<Guid>? MembrosIds { get; init; }
}

/// <summary>
/// Requisição para renomear um grupo existente.
/// </summary>
public sealed record AtualizarGrupoRequest
{
    [Required(ErrorMessage = "O nome do grupo é obrigatório.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "O nome do grupo deve ter entre 2 e 80 caracteres.")]
    public required string Nome { get; init; }
}

/// <summary>
/// Requisição para adicionar um contato conectado a um grupo existente.
/// </summary>
public sealed record AdicionarMembroGrupoRequest
{
    [Required(ErrorMessage = "Informe o usuário a ser adicionado.")]
    public required Guid UsuarioId { get; init; }
}
