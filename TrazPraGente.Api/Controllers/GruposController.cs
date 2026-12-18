using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Data;
using TrazPraGente.Api.Entities;
using TrazPraGente.Api.Services;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/grupos")]
public sealed class GruposController(
    AppDbContext dbContext,
    ICurrentUserService currentUser) : ControllerBase
{
    /// <summary>
    /// Lista todos os grupos dos quais o usuário autenticado é membro.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GrupoDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GrupoDto>>> Listar(CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupos = await dbContext.Grupos
            .AsNoTracking()
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .Where(g => g.Membros.Any(m => m.UsuarioId == meuId))
            .OrderBy(g => g.Nome)
            .ToListAsync(cancellationToken);

        return Ok(grupos.Select(MapToDto).ToList());
    }

    /// <summary>
    /// Obtém detalhes de um grupo específico (apenas se o usuário autenticado for membro).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<GrupoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GrupoDto>> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupo = await dbContext.Grupos
            .AsNoTracking()
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .FirstOrDefaultAsync(
                g => g.Id == id && g.Membros.Any(m => m.UsuarioId == meuId),
                cancellationToken);

        if (grupo is null)
        {
            return NotFound();
        }

        return Ok(MapToDto(grupo));
    }

    /// <summary>
    /// Cria um novo grupo (ex: "Casa", "Churrasco") e adiciona o criador e contatos conectados informados.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<GrupoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GrupoDto>> Criar(
        [FromBody] CriarGrupoRequest request,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);
        var agora = DateTime.UtcNow;

        var membrosSolicitados = (request.MembrosIds ?? Array.Empty<Guid>())
            .Where(id => id != Guid.Empty && id != meuId)
            .Distinct()
            .ToList();

        if (membrosSolicitados.Count > 0)
        {
            var contatosConectadosIds = await dbContext.Conexoes
                .AsNoTracking()
                .Where(c => c.Status == StatusConexao.Aceito
                    && ((c.UsuarioOrigemId == meuId && membrosSolicitados.Contains(c.UsuarioDestinoId))
                     || (c.UsuarioDestinoId == meuId && membrosSolicitados.Contains(c.UsuarioOrigemId))))
                .Select(c => c.UsuarioOrigemId == meuId ? c.UsuarioDestinoId : c.UsuarioOrigemId)
                .ToListAsync(cancellationToken);

            var naoContatos = membrosSolicitados.Except(contatosConectadosIds).ToList();
            if (naoContatos.Count > 0)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Membro não conectado",
                    Detail = "Só é possível adicionar contatos com conexão aceita ao grupo."
                });
            }
        }

        var grupo = new Grupo
        {
            Id = Guid.NewGuid(),
            Nome = request.Nome.Trim(),
            CriadoPorId = meuId,
            CriadoEm = agora
        };

        grupo.Membros.Add(new GrupoMembro
        {
            GrupoId = grupo.Id,
            UsuarioId = meuId,
            EntrouEm = agora
        });

        foreach (var contatoId in membrosSolicitados)
        {
            grupo.Membros.Add(new GrupoMembro
            {
                GrupoId = grupo.Id,
                UsuarioId = contatoId,
                EntrouEm = agora
            });
        }

        dbContext.Grupos.Add(grupo);
        await dbContext.SaveChangesAsync(cancellationToken);

        var grupoCarregado = await dbContext.Grupos
            .AsNoTracking()
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .FirstAsync(g => g.Id == grupo.Id, cancellationToken);

        return CreatedAtAction(nameof(ObterPorId), new { id = grupo.Id }, MapToDto(grupoCarregado));
    }

    /// <summary>
    /// Renomeia um grupo existente (apenas o criador do grupo pode renomeá-lo).
    /// </summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<GrupoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GrupoDto>> Atualizar(
        Guid id,
        [FromBody] AtualizarGrupoRequest request,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupo = await dbContext.Grupos
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

        if (grupo is null)
        {
            return NotFound();
        }

        if (grupo.CriadoPorId != meuId)
        {
            return Forbid();
        }

        grupo.Nome = request.Nome.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(MapToDto(grupo));
    }

    /// <summary>
    /// Exclui um grupo e seus pedidos/membros vinculados (apenas o criador do grupo pode excluí-lo).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupo = await dbContext.Grupos
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

        if (grupo is null)
        {
            return NotFound();
        }

        if (grupo.CriadoPorId != meuId)
        {
            return Forbid();
        }

        var pedidosDoGrupo = await dbContext.Pedidos
            .Where(p => p.GrupoId == id)
            .ToListAsync(cancellationToken);

        if (pedidosDoGrupo.Count > 0)
        {
            dbContext.Pedidos.RemoveRange(pedidosDoGrupo);
        }

        dbContext.Grupos.Remove(grupo);
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Adiciona um contato conectado a um grupo do qual o usuário autenticado já participa.
    /// </summary>
    [HttpPost("{id:guid}/membros")]
    [ProducesResponseType<GrupoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GrupoDto>> AdicionarMembro(
        Guid id,
        [FromBody] AdicionarMembroGrupoRequest request,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupo = await dbContext.Grupos
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .FirstOrDefaultAsync(
                g => g.Id == id && g.Membros.Any(m => m.UsuarioId == meuId),
                cancellationToken);

        if (grupo is null)
        {
            return NotFound();
        }

        if (grupo.Membros.Any(m => m.UsuarioId == request.UsuarioId))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Já é membro",
                Detail = "Este usuário já faz parte do grupo."
            });
        }

        var ehContatoConectado = await dbContext.Conexoes
            .AsNoTracking()
            .AnyAsync(
                c => c.Status == StatusConexao.Aceito
                  && ((c.UsuarioOrigemId == meuId && c.UsuarioDestinoId == request.UsuarioId)
                   || (c.UsuarioDestinoId == meuId && c.UsuarioOrigemId == request.UsuarioId)),
                cancellationToken);

        if (!ehContatoConectado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Usuário não conectado",
                Detail = "Você só pode adicionar contatos com conexão aceita ao grupo."
            });
        }

        dbContext.GrupoMembros.Add(new GrupoMembro
        {
            GrupoId = grupo.Id,
            UsuarioId = request.UsuarioId,
            EntrouEm = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var grupoAtualizado = await dbContext.Grupos
            .AsNoTracking()
            .Include(g => g.Membros)
                .ThenInclude(m => m.Usuario)
            .FirstAsync(g => g.Id == grupo.Id, cancellationToken);

        return Ok(MapToDto(grupoAtualizado));
    }

    /// <summary>
    /// Remove um membro do grupo (o próprio usuário pode sair; apenas o criador pode remover outros membros).
    /// </summary>
    [HttpDelete("{id:guid}/membros/{usuarioId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoverMembro(
        Guid id,
        Guid usuarioId,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var grupo = await dbContext.Grupos
            .Include(g => g.Membros)
            .FirstOrDefaultAsync(
                g => g.Id == id && g.Membros.Any(m => m.UsuarioId == meuId),
                cancellationToken);

        if (grupo is null)
        {
            return NotFound();
        }

        if (usuarioId != meuId && grupo.CriadoPorId != meuId)
        {
            return Forbid();
        }

        var membroAlvo = grupo.Membros.FirstOrDefault(m => m.UsuarioId == usuarioId);
        if (membroAlvo is null)
        {
            return NotFound();
        }

        dbContext.GrupoMembros.Remove(membroAlvo);
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private static GrupoDto MapToDto(Grupo grupo) => new()
    {
        Id = grupo.Id,
        Nome = grupo.Nome,
        CriadoPorId = grupo.CriadoPorId,
        CriadoEm = grupo.CriadoEm,
        Membros = grupo.Membros
            .OrderBy(m => m.Usuario.Nome)
            .Select(m => new GrupoMembroDto
            {
                UsuarioId = m.UsuarioId,
                Nome = m.Usuario.Nome,
                CodigoContato = m.Usuario.CodigoContato,
                EntrouEm = m.EntrouEm
            })
            .ToList()
    };
}
