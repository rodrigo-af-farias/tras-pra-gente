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
[Route("api/conexoes")]
public sealed class ConexoesController(
    AppDbContext dbContext,
    ICurrentUserService currentUser) : ControllerBase
{
    /// <summary>
    /// Lista as conexões (amigos aceitos e solicitações pendentes) do usuário autenticado.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ConexaoDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ConexaoDto>>> Listar(
        [FromQuery] bool incluirBloqueados = false,
        CancellationToken cancellationToken = default)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var query = dbContext.Conexoes
            .AsNoTracking()
            .Include(c => c.UsuarioOrigem)
            .Include(c => c.UsuarioDestino)
            .Where(c => c.UsuarioOrigemId == meuId || c.UsuarioDestinoId == meuId);

        if (incluirBloqueados)
        {
            query = query.Where(c =>
                c.Status != StatusConexao.Bloqueado || c.UsuarioOrigemId == meuId);
        }
        else
        {
            query = query.Where(c => c.Status != StatusConexao.Bloqueado);
        }

        var conexoes = await query
            .OrderBy(c => c.Status)
            .ThenByDescending(c => c.CriadoEm)
            .ToListAsync(cancellationToken);

        var resultado = conexoes.Select(c => MapToDto(c, meuId)).ToList();
        return Ok(resultado);
    }

    /// <summary>
    /// Envia uma solicitação de amizade buscando o usuário pelo CodigoAmigo (ex: CARLOS#849).
    /// </summary>
    [HttpPost("solicitar")]
    [ProducesResponseType<ConexaoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ConexaoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConexaoDto>> Solicitar(
        [FromBody] SolicitarConexaoRequest request,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);
        var codigoNormalizado = request.CodigoAmigo.Trim().ToUpperInvariant();

        var destino = await dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.CodigoAmigo == codigoNormalizado, cancellationToken);

        if (destino is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Usuário não encontrado",
                Detail = "Nenhum usuário foi encontrado com o código informado."
            });
        }

        if (destino.Id == eu.Id)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Operação inválida",
                Detail = "Você não pode enviar uma solicitação de amizade para si mesmo."
            });
        }

        var existente = await dbContext.Conexoes
            .Include(c => c.UsuarioOrigem)
            .Include(c => c.UsuarioDestino)
            .FirstOrDefaultAsync(
                c => (c.UsuarioOrigemId == eu.Id && c.UsuarioDestinoId == destino.Id)
                  || (c.UsuarioOrigemId == destino.Id && c.UsuarioDestinoId == eu.Id),
                cancellationToken);

        if (existente is not null)
        {
            if (existente.Status == StatusConexao.Bloqueado)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Solicitação indisponível",
                    Detail = "Não foi possível enviar a solicitação de amizade para este usuário."
                });
            }

            if (existente.Status == StatusConexao.Aceito)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Já conectados",
                    Detail = "Vocês já são amigos conectados."
                });
            }

            if (existente.UsuarioOrigemId == eu.Id)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Solicitação já enviada",
                    Detail = "Já existe uma solicitação pendente para este amigo."
                });
            }

            // Solicitação cruzada: o outro usuário já havia convidado, então aceitamos automaticamente.
            existente.Status = StatusConexao.Aceito;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Ok(MapToDto(existente, eu.Id));
        }

        var conexao = new Conexao
        {
            Id = Guid.NewGuid(),
            UsuarioOrigemId = eu.Id,
            UsuarioDestinoId = destino.Id,
            UsuarioOrigem = eu,
            UsuarioDestino = destino,
            Status = StatusConexao.Pendente,
            CriadoEm = DateTime.UtcNow
        };

        dbContext.Conexoes.Add(conexao);
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Listar), MapToDto(conexao, eu.Id));
    }

    /// <summary>
    /// Aceita, recusa ou bloqueia uma conexão existente.
    /// </summary>
    [HttpPut("{id:guid}/responder")]
    [ProducesResponseType<ConexaoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConexaoDto>> Responder(
        Guid id,
        [FromBody] ResponderConexaoRequest request,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var conexao = await dbContext.Conexoes
            .Include(c => c.UsuarioOrigem)
            .Include(c => c.UsuarioDestino)
            .FirstOrDefaultAsync(
                c => c.Id == id && (c.UsuarioOrigemId == meuId || c.UsuarioDestinoId == meuId),
                cancellationToken);

        if (conexao is null)
        {
            return NotFound();
        }

        if (request.Bloquear)
        {
            if (conexao.UsuarioOrigemId != meuId)
            {
                (conexao.UsuarioOrigemId, conexao.UsuarioDestinoId) = (conexao.UsuarioDestinoId, conexao.UsuarioOrigemId);
                (conexao.UsuarioOrigem, conexao.UsuarioDestino) = (conexao.UsuarioDestino, conexao.UsuarioOrigem);
            }

            conexao.Status = StatusConexao.Bloqueado;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Ok(MapToDto(conexao, meuId));
        }

        if (conexao.Status != StatusConexao.Pendente)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Status inválido",
                Detail = "Apenas solicitações pendentes podem ser aceitas ou recusadas."
            });
        }

        if (conexao.UsuarioDestinoId != meuId)
        {
            return Forbid();
        }

        if (request.Aceitar)
        {
            conexao.Status = StatusConexao.Aceito;
            await dbContext.SaveChangesAsync(cancellationToken);
            return Ok(MapToDto(conexao, meuId));
        }

        dbContext.Conexoes.Remove(conexao);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Remove uma amizade, cancela um convite enviado ou desfaz um bloqueio criado pelo usuário atual.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remover(Guid id, CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var conexao = await dbContext.Conexoes
            .FirstOrDefaultAsync(
                c => c.Id == id && (c.UsuarioOrigemId == meuId || c.UsuarioDestinoId == meuId),
                cancellationToken);

        if (conexao is null)
        {
            return NotFound();
        }

        if (conexao.Status == StatusConexao.Bloqueado && conexao.UsuarioOrigemId != meuId)
        {
            return Forbid();
        }

        dbContext.Conexoes.Remove(conexao);
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static ConexaoDto MapToDto(Conexao conexao, Guid meuId)
    {
        var enviadaPorMim = conexao.UsuarioOrigemId == meuId;
        var amigo = enviadaPorMim ? conexao.UsuarioDestino : conexao.UsuarioOrigem;

        return new ConexaoDto
        {
            Id = conexao.Id,
            UsuarioOrigemId = conexao.UsuarioOrigemId,
            UsuarioDestinoId = conexao.UsuarioDestinoId,
            Amigo = new UsuarioResumoDto
            {
                Id = amigo.Id,
                Nome = amigo.Nome,
                CodigoAmigo = amigo.CodigoAmigo
            },
            Status = conexao.Status,
            EnviadaPorMim = enviadaPorMim,
            CriadoEm = conexao.CriadoEm
        };
    }
}
