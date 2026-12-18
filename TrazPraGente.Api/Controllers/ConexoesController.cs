using System.Security.Cryptography;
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
    ICurrentUserService currentUser,
    IFcmPushService fcmPushService) : ControllerBase
{
    /// <summary>
    /// Lista as conexões (contatos aceitos e solicitações pendentes) do usuário autenticado.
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
    /// Envia uma solicitação de conexão buscando o usuário pelo CodigoContato (ex: CARLOS#849).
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
        var codigoNormalizado = request.CodigoContato.Trim().ToUpperInvariant();

        var destino = await dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.CodigoContato == codigoNormalizado, cancellationToken);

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
                Detail = "Você não pode enviar uma solicitação de conexão para si mesmo."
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
                    Detail = "Não foi possível enviar a solicitação de conexão para este usuário."
                });
            }

            if (existente.Status == StatusConexao.Aceito)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Já conectados",
                    Detail = "Vocês já são contatos conectados."
                });
            }

            if (existente.UsuarioOrigemId == eu.Id)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Solicitação já enviada",
                    Detail = "Já existe uma solicitação pendente para este contato."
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

        await fcmPushService.NotificarNovaSolicitacaoConexaoAsync(eu, destino.Id, cancellationToken);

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
    /// Remove um contato, cancela um convite enviado ou desfaz um bloqueio criado pelo usuário atual.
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

    /// <summary>
    /// Gera um link temporário de convite (uso único, válido por 48h).
    /// Todo pedido originado pelo link entra como Pendente para aceite de quem gerou o link.
    /// </summary>
    [HttpPost("convites-link")]
    [ProducesResponseType<ConviteLinkResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ConviteLinkResponse>> CriarConviteLink(CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);
        var agora = DateTime.UtcNow;

        var token = GerarTokenSeguro();
        var convite = new ConviteLink
        {
            Id = Guid.NewGuid(),
            Token = token,
            CriadoPorId = meuId,
            ExpiraEm = agora.AddHours(48),
            MaxUsos = 1,
            UsosAtuais = 0,
            Revogado = false,
            CriadoEm = agora
        };

        dbContext.ConvitesLink.Add(convite);
        await dbContext.SaveChangesAsync(cancellationToken);

        var url = $"{Request.Scheme}://{Request.Host}/convite/{convite.Token}";

        return Created(url, new ConviteLinkResponse
        {
            Token = convite.Token,
            Url = url,
            ExpiraEmUtc = convite.ExpiraEm,
            MaxUsos = convite.MaxUsos,
            UsosAtuais = convite.UsosAtuais
        });
    }

    /// <summary>
    /// Consulta informações básicas de um link de convite válido para exibição antes da confirmação.
    /// </summary>
    [HttpGet("convites-link/{token}")]
    [ProducesResponseType<DetalhesConviteLinkResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DetalhesConviteLinkResponse>> ObterConviteLink(
        string token,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);
        var tokenLimpo = token.Trim();

        var convite = await dbContext.ConvitesLink
            .AsNoTracking()
            .Include(c => c.CriadoPor)
            .FirstOrDefaultAsync(c => c.Token == tokenLimpo, cancellationToken);

        if (convite is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Convite não encontrado",
                Detail = "Este link de convite não existe."
            });
        }

        if (convite.Revogado || convite.ExpiraEm <= DateTime.UtcNow || convite.UsosAtuais >= convite.MaxUsos)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Convite indisponível",
                Detail = "Este link de convite expirou, já foi utilizado ou foi revogado."
            });
        }

        if (convite.CriadoPorId == meuId)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Convite próprio",
                Detail = "Você não pode usar o seu próprio link de convite."
            });
        }

        return Ok(new DetalhesConviteLinkResponse
        {
            Token = convite.Token,
            CriadoPorNome = convite.CriadoPor.Nome,
            ExpiraEmUtc = convite.ExpiraEm
        });
    }

    /// <summary>
    /// Usa um link de convite válido para enviar um pedido de conexão (sempre com Status Pendente para aceite).
    /// </summary>
    [HttpPost("convites-link/{token}/solicitar")]
    [ProducesResponseType<ConexaoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ConexaoDto>> SolicitarPorLink(
        string token,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);
        var tokenLimpo = token.Trim();

        var convite = await dbContext.ConvitesLink
            .Include(c => c.CriadoPor)
            .FirstOrDefaultAsync(c => c.Token == tokenLimpo, cancellationToken);

        if (convite is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Convite não encontrado",
                Detail = "Este link de convite não existe."
            });
        }

        if (convite.Revogado || convite.ExpiraEm <= DateTime.UtcNow || convite.UsosAtuais >= convite.MaxUsos)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Convite indisponível",
                Detail = "Este link de convite expirou, já foi utilizado ou foi revogado."
            });
        }

        var destino = convite.CriadoPor;
        if (destino.Id == eu.Id)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Operação inválida",
                Detail = "Você não pode enviar um pedido de conexão para si mesmo."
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
                    Detail = "Não foi possível enviar a solicitação de conexão para este usuário."
                });
            }

            if (existente.Status == StatusConexao.Aceito)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "Já conectados",
                    Detail = "Vocês já são contatos conectados."
                });
            }

            return Conflict(new ProblemDetails
            {
                Title = "Solicitação já pendente",
                Detail = "Já existe uma solicitação de conexão pendente entre vocês."
            });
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

        convite.UsosAtuais += 1;

        dbContext.Conexoes.Add(conexao);
        await dbContext.SaveChangesAsync(cancellationToken);

        await fcmPushService.NotificarNovaSolicitacaoConexaoAsync(eu, destino.Id, cancellationToken);

        return CreatedAtAction(nameof(Listar), MapToDto(conexao, eu.Id));
    }

    /// <summary>
    /// Revoga imediatamente todos os links de convite ativos gerados pelo usuário autenticado.
    /// </summary>
    [HttpDelete("convites-link")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevogarConvitesLink(CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var ativos = await dbContext.ConvitesLink
            .Where(c => c.CriadoPorId == meuId && !c.Revogado && c.ExpiraEm > DateTime.UtcNow && c.UsosAtuais < c.MaxUsos)
            .ToListAsync(cancellationToken);

        foreach (var convite in ativos)
        {
            convite.Revogado = true;
        }

        if (ativos.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    private static string GerarTokenSeguro()
    {
        const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        Span<byte> bytes = stackalloc byte[12];
        RandomNumberGenerator.Fill(bytes);

        Span<char> chars = stackalloc char[12];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = alfabeto[bytes[i] % alfabeto.Length];
        }

        return new string(chars);
    }

    private static ConexaoDto MapToDto(Conexao conexao, Guid meuId)
    {
        var enviadaPorMim = conexao.UsuarioOrigemId == meuId;
        var contato = enviadaPorMim ? conexao.UsuarioDestino : conexao.UsuarioOrigem;

        return new ConexaoDto
        {
            Id = conexao.Id,
            UsuarioOrigemId = conexao.UsuarioOrigemId,
            UsuarioDestinoId = conexao.UsuarioDestinoId,
            Contato = new UsuarioResumoDto
            {
                Id = contato.Id,
                Nome = contato.Nome,
                CodigoContato = contato.CodigoContato
            },
            Status = conexao.Status,
            EnviadaPorMim = enviadaPorMim,
            CriadoEm = conexao.CriadoEm
        };
    }
}
