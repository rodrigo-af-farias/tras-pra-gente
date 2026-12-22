using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Data;
using TrazPraGente.Api.Entities;
using TrazPraGente.Api.Hubs;
using TrazPraGente.Api.Services;
using TrazPraGente.Shared.Constants;
using TrazPraGente.Shared.DTOs;
using TrazPraGente.Shared.Enums;

namespace TrazPraGente.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pedidos")]
public sealed class PedidosController(
    AppDbContext dbContext,
    ICurrentUserService currentUser,
    IHubContext<PedidoHub> pedidoHubContext,
    IFcmPushService fcmPushService) : ControllerBase
{
    /// <summary>
    /// Cria um novo pedido ("Traz pra Gente") para um contato conectado (1-para-1) ou para um grupo.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PedidoResponse>> Criar(
        [FromBody] CriarPedidoRequest request,
        CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        if (request.DestinatarioId.HasValue)
        {
            var destinatarioId = request.DestinatarioId.Value;
            if (destinatarioId != meuId)
            {
                var conectado = await dbContext.Conexoes
                    .AsNoTracking()
                    .AnyAsync(
                        c => c.Status == StatusConexao.Aceito
                          && ((c.UsuarioOrigemId == meuId && c.UsuarioDestinoId == destinatarioId)
                           || (c.UsuarioDestinoId == meuId && c.UsuarioOrigemId == destinatarioId)),
                        cancellationToken);

                if (!conectado)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Sem vínculo de contato",
                        Detail = "Você só pode enviar pedidos para contatos com conexão aceita."
                    });
                }
            }
        }
        else if (request.GrupoId.HasValue)
        {
            var grupoId = request.GrupoId.Value;
            var ehMembro = await dbContext.GrupoMembros
                .AsNoTracking()
                .AnyAsync(gm => gm.GrupoId == grupoId && gm.UsuarioId == meuId, cancellationToken);

            if (!ehMembro)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Acesso negado ao grupo",
                    Detail = "Você precisa ser membro do grupo para enviar um pedido para ele."
                });
            }
        }

        var pedido = new Pedido
        {
            Id = Guid.NewGuid(),
            Titulo = string.IsNullOrWhiteSpace(request.Titulo) ? null : request.Titulo.Trim(),
            SolicitanteId = meuId,
            DestinatarioId = request.DestinatarioId,
            GrupoId = request.GrupoId,
            Status = StatusPedido.Aberto,
            CriadoEm = DateTime.UtcNow,
            Itens = request.Itens.Select(item => new PedidoItem
            {
                Id = Guid.NewGuid(),
                Descricao = item.Descricao.Trim(),
                Quantidade = string.IsNullOrWhiteSpace(item.Quantidade) ? null : item.Quantidade.Trim(),
                Observacao = string.IsNullOrWhiteSpace(item.Observacao) ? null : item.Observacao.Trim(),
                Comprado = false,
                EmFalta = false
            }).ToList()
        };

        dbContext.Pedidos.Add(pedido);
        await dbContext.SaveChangesAsync(cancellationToken);

        var pedidoCarregado = await CriarQueryCompleta()
            .AsNoTracking()
            .FirstAsync(p => p.Id == pedido.Id, cancellationToken);

        var response = MapToResponse(pedidoCarregado);
        var destinatariosIds = await ObterOutrosParticipantesIdsAsync(pedidoCarregado, meuId, cancellationToken);

        if (destinatariosIds.Count > 0)
        {
            var gruposUsuarios = destinatariosIds.Select(PedidoHub.ObterNomeGrupoUsuario).ToList();
            await pedidoHubContext.Clients
                .Groups(gruposUsuarios)
                .SendAsync(SignalRConstants.ClientEvents.NovoPedidoRecebido, response, cancellationToken);

            await fcmPushService.NotificarNovoPedidoAsync(pedidoCarregado, destinatariosIds, cancellationToken);
        }

        return CreatedAtAction(nameof(ObterPorId), new { id = pedido.Id }, response);
    }

    /// <summary>
    /// Lista pedidos recebidos ("Pra eu trazer"): enviados diretamente a mim ou a grupos dos quais participo.
    /// </summary>
    [HttpGet("recebidos")]
    [ProducesResponseType<IReadOnlyList<PedidoResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PedidoResponse>>> ListarRecebidos(
        [FromQuery] bool incluirConcluidos = false,
        CancellationToken cancellationToken = default)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var meusGruposIds = await dbContext.GrupoMembros
            .AsNoTracking()
            .Where(gm => gm.UsuarioId == meuId)
            .Select(gm => gm.GrupoId)
            .ToListAsync(cancellationToken);

        var query = CriarQueryCompleta()
            .AsNoTracking()
            .Where(p => p.DestinatarioId == meuId
                || (p.GrupoId.HasValue && meusGruposIds.Contains(p.GrupoId.Value)));

        if (!incluirConcluidos)
        {
            query = query.Where(p => p.Status == StatusPedido.Aberto || p.Status == StatusPedido.NoMercado);
        }

        var pedidos = await query
            .OrderByDescending(p => p.Status == StatusPedido.NoMercado)
            .ThenByDescending(p => p.Status == StatusPedido.Aberto)
            .ThenByDescending(p => p.CriadoEm)
            .ToListAsync(cancellationToken);

        return Ok(pedidos.Select(MapToResponse).ToList());
    }

    /// <summary>
    /// Lista pedidos criados pelo usuário autenticado ("Meus pedidos").
    /// </summary>
    [HttpGet("enviados")]
    [ProducesResponseType<IReadOnlyList<PedidoResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PedidoResponse>>> ListarEnviados(
        [FromQuery] bool incluirConcluidos = false,
        CancellationToken cancellationToken = default)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var query = CriarQueryCompleta()
            .AsNoTracking()
            .Where(p => p.SolicitanteId == meuId);

        if (!incluirConcluidos)
        {
            query = query.Where(p => p.Status == StatusPedido.Aberto || p.Status == StatusPedido.NoMercado);
        }

        var pedidos = await query
            .OrderByDescending(p => p.Status == StatusPedido.NoMercado)
            .ThenByDescending(p => p.Status == StatusPedido.Aberto)
            .ThenByDescending(p => p.CriadoEm)
            .ToListAsync(cancellationToken);

        return Ok(pedidos.Select(MapToResponse).ToList());
    }

    /// <summary>
    /// Obtém detalhes de um pedido específico, validando estritamente a participação do usuário.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PedidoResponse>> ObterPorId(Guid id, CancellationToken cancellationToken)
    {
        var meuId = await currentUser.GetCurrentUsuarioIdAsync(cancellationToken);

        var pedido = await CriarQueryCompleta()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (pedido is null || !await UsuarioParticipaDoPedidoAsync(pedido, meuId, cancellationToken))
        {
            return NotFound();
        }

        return Ok(MapToResponse(pedido));
    }

    /// <summary>
    /// Atualiza o status de um pedido (ex: Aberto -> NoMercado -> Concluido ou Cancelado).
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<PedidoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PedidoResponse>> AtualizarStatus(
        Guid id,
        [FromBody] AtualizarStatusPedidoRequest request,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);

        var pedido = await CriarQueryCompleta()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (pedido is null || !await UsuarioParticipaDoPedidoAsync(pedido, eu.Id, cancellationToken))
        {
            return NotFound();
        }

        if (pedido.Status is StatusPedido.Concluido or StatusPedido.Cancelado or StatusPedido.Recusado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Pedido encerrado",
                Detail = "Não é possível alterar o status de um pedido já concluído, cancelado ou recusado."
            });
        }

        if (request.Status == StatusPedido.Cancelado && pedido.SolicitanteId != eu.Id)
        {
            return Forbid();
        }

        var finalizouParcialmente = false;
        var abandonouCompra = false;
        var itensRevertidos = new List<PedidoItem>();
        var itensPendentes = pedido.Itens.Count(i => !i.Comprado && !i.EmFalta);

        if (request.AbandonarCompra)
        {
            var meuRegistro = pedido.CompradoresAtivos.FirstOrDefault(c => c.UsuarioId == eu.Id);
            if (meuRegistro is not null)
            {
                pedido.CompradoresAtivos.Remove(meuRegistro);
            }

            foreach (var item in pedido.Itens)
            {
                var marcadoPorMim = item.CompradoPorId == eu.Id
                    || (!pedido.GrupoId.HasValue && item.EmFalta && item.CompradoPorId is null);

                if (marcadoPorMim && (item.Comprado || item.EmFalta))
                {
                    item.Comprado = false;
                    item.EmFalta = false;
                    item.CompradoPorId = null;
                    item.CompradoPor = null;
                    itensRevertidos.Add(item);
                }
            }

            pedido.Status = pedido.CompradoresAtivos.Count > 0
                ? StatusPedido.NoMercado
                : StatusPedido.Aberto;
            abandonouCompra = true;
        }
        else if (request.Status == StatusPedido.Recusado)
        {
            if (pedido.DestinatarioId != eu.Id || pedido.SolicitanteId == eu.Id)
            {
                return Forbid();
            }

            pedido.MotivoRecusa = string.IsNullOrWhiteSpace(request.MotivoRecusa)
                ? null
                : request.MotivoRecusa.Trim();
            pedido.ConcluidoEm = DateTime.UtcNow;
            pedido.CompradoresAtivos.Clear();
            pedido.Status = StatusPedido.Recusado;
        }
        else if (request.Status == StatusPedido.Cancelado)
        {
            pedido.CompradoresAtivos.Clear();
            pedido.Status = StatusPedido.Cancelado;
        }
        else if (request.Status == StatusPedido.NoMercado)
        {
            if (!pedido.CompradoresAtivos.Any(c => c.UsuarioId == eu.Id))
            {
                pedido.CompradoresAtivos.Add(new PedidoComprador
                {
                    PedidoId = pedido.Id,
                    UsuarioId = eu.Id,
                    Usuario = eu,
                    IniciadoEm = DateTime.UtcNow
                });
            }

            pedido.Status = StatusPedido.NoMercado;
        }
        else if (request.Status == StatusPedido.Concluido)
        {
            if (!pedido.Itens.Any(i => i.Comprado || i.EmFalta))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Nenhum item marcado",
                    Detail = "Marque pelo menos um item como comprado ou em falta antes de finalizar."
                });
            }

            if (pedido.GrupoId.HasValue && request.FinalizarParcial && itensPendentes > 0)
            {
                var meuRegistro = pedido.CompradoresAtivos.FirstOrDefault(c => c.UsuarioId == eu.Id);
                if (meuRegistro is not null)
                {
                    pedido.CompradoresAtivos.Remove(meuRegistro);
                }

                pedido.Status = pedido.CompradoresAtivos.Count > 0
                    ? StatusPedido.NoMercado
                    : StatusPedido.Aberto;
                finalizouParcialmente = true;
            }
            else
            {
                pedido.CompradoresAtivos.Clear();
                pedido.Status = StatusPedido.Concluido;
                pedido.ConcluidoEm = DateTime.UtcNow;
            }
        }
        else
        {
            pedido.Status = request.Status;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var compradoresDto = MapCompradoresToDto(pedido);

        var eventoStatus = new PedidoStatusAtualizadoEvent
        {
            PedidoId = pedido.Id,
            Status = pedido.Status,
            MotivoRecusa = pedido.MotivoRecusa,
            AtualizadoPorId = eu.Id,
            AtualizadoPorNome = eu.Nome,
            AtualizadoEmUtc = DateTime.UtcNow,
            ConcluidoEm = pedido.ConcluidoEm,
            CompradoresAtivos = compradoresDto
        };

        var outrosParticipantesIds = await ObterOutrosParticipantesIdsAsync(pedido, eu.Id, cancellationToken);
        var gruposNotificacao = new List<string> { PedidoHub.ObterNomeGrupoPedido(pedido.Id) };
        gruposNotificacao.AddRange(outrosParticipantesIds.Select(PedidoHub.ObterNomeGrupoUsuario));

        await pedidoHubContext.Clients
            .Groups(gruposNotificacao)
            .SendAsync(SignalRConstants.ClientEvents.StatusPedidoAtualizado, eventoStatus, cancellationToken);

        foreach (var itemRevertido in itensRevertidos)
        {
            var eventoItemRevertido = new PedidoItemAtualizadoEvent
            {
                PedidoId = pedido.Id,
                ItemId = itemRevertido.Id,
                Comprado = false,
                EmFalta = false,
                CompradoPorId = null,
                CompradoPorNome = null,
                AtualizadoEmUtc = DateTime.UtcNow
            };

            await pedidoHubContext.Clients
                .Group(PedidoHub.ObterNomeGrupoPedido(pedido.Id))
                .SendAsync(SignalRConstants.ClientEvents.ItemAtualizado, eventoItemRevertido, cancellationToken);
        }

        if (abandonouCompra)
        {
            await fcmPushService.NotificarCompraAbandonadaAsync(pedido, eu, outrosParticipantesIds, cancellationToken);
        }
        else if (finalizouParcialmente)
        {
            await fcmPushService.NotificarCompraParcialAsync(pedido, eu, itensPendentes, outrosParticipantesIds, cancellationToken);
        }
        else if (request.Status == StatusPedido.NoMercado)
        {
            await fcmPushService.NotificarNoMercadoAsync(pedido, eu, outrosParticipantesIds, cancellationToken);
        }
        else if (pedido.Status == StatusPedido.Concluido)
        {
            await fcmPushService.NotificarPedidoConcluidoAsync(pedido, eu, outrosParticipantesIds, cancellationToken);
        }
        else if (pedido.Status == StatusPedido.Recusado)
        {
            await fcmPushService.NotificarPedidoRecusadoAsync(pedido, eu, outrosParticipantesIds, cancellationToken);
        }
        else if (pedido.Status == StatusPedido.Cancelado)
        {
            await fcmPushService.NotificarPedidoCanceladoAsync(pedido, eu, outrosParticipantesIds, cancellationToken);
        }

        return Ok(MapToResponse(pedido));
    }

    /// <summary>
    /// Adiciona um novo item a um pedido ativo (permitido apenas para o criador do pedido).
    /// </summary>
    [HttpPost("{pedidoId:guid}/itens")]
    [ProducesResponseType<PedidoItemDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PedidoItemDto>> AdicionarItem(
        Guid pedidoId,
        [FromBody] CriarPedidoItemRequest request,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);

        var pedido = await dbContext.Pedidos
            .Include(p => p.Grupo)
            .Include(p => p.Itens)
            .FirstOrDefaultAsync(p => p.Id == pedidoId, cancellationToken);

        if (pedido is null)
        {
            return NotFound();
        }

        if (pedido.SolicitanteId != eu.Id)
        {
            return Forbid();
        }

        if (pedido.Status is StatusPedido.Concluido or StatusPedido.Cancelado or StatusPedido.Recusado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Pedido encerrado",
                Detail = "Não é possível adicionar itens a um pedido já concluído, cancelado ou recusado."
            });
        }

        var novoItem = new PedidoItem
        {
            Id = Guid.NewGuid(),
            PedidoId = pedido.Id,
            Descricao = request.Descricao.Trim(),
            Quantidade = string.IsNullOrWhiteSpace(request.Quantidade) ? null : request.Quantidade.Trim(),
            Observacao = string.IsNullOrWhiteSpace(request.Observacao) ? null : request.Observacao.Trim(),
            Comprado = false,
            EmFalta = false
        };

        dbContext.PedidoItens.Add(novoItem);
        await dbContext.SaveChangesAsync(cancellationToken);

        var dto = MapItemToDto(novoItem);

        await pedidoHubContext.Clients
            .Group(PedidoHub.ObterNomeGrupoPedido(pedido.Id))
            .SendAsync(SignalRConstants.ClientEvents.ItemAdicionado, dto, cancellationToken);

        var outrosParticipantesIds = await ObterOutrosParticipantesIdsAsync(pedido, eu.Id, cancellationToken);
        await fcmPushService.NotificarNovoItemAdicionadoAsync(pedido, novoItem, eu, outrosParticipantesIds, cancellationToken);

        return CreatedAtAction(nameof(ObterPorId), new { id = pedido.Id }, dto);
    }

    /// <summary>
    /// Remove um item de um pedido ativo (permitido apenas para o criador do pedido).
    /// </summary>
    [HttpDelete("{pedidoId:guid}/itens/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoverItem(
        Guid pedidoId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);

        var pedido = await dbContext.Pedidos
            .Include(p => p.Grupo)
            .Include(p => p.Itens)
            .FirstOrDefaultAsync(p => p.Id == pedidoId, cancellationToken);

        if (pedido is null)
        {
            return NotFound();
        }

        if (pedido.SolicitanteId != eu.Id)
        {
            return Forbid();
        }

        if (pedido.Status is StatusPedido.Concluido or StatusPedido.Cancelado or StatusPedido.Recusado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Pedido encerrado",
                Detail = "Não é possível remover itens de um pedido já concluído, cancelado ou recusado."
            });
        }

        var item = pedido.Itens.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        if (pedido.GrupoId.HasValue && item.Comprado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Item já comprado",
                Detail = "Não é possível remover um item que já foi comprado em um pedido de grupo."
            });
        }

        var descricaoRemovida = item.Descricao;
        dbContext.PedidoItens.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        var evento = new PedidoItemRemovidoEvent
        {
            PedidoId = pedido.Id,
            ItemId = itemId
        };

        await pedidoHubContext.Clients
            .Group(PedidoHub.ObterNomeGrupoPedido(pedido.Id))
            .SendAsync(SignalRConstants.ClientEvents.ItemRemovido, evento, cancellationToken);

        var outrosParticipantesIds = await ObterOutrosParticipantesIdsAsync(pedido, eu.Id, cancellationToken);
        await fcmPushService.NotificarItemRemovidoAsync(pedido, descricaoRemovida, eu, outrosParticipantesIds, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Atualiza o estado de um item no check-list do mercado (Comprado ou EmFalta).
    /// </summary>
    [HttpPatch("{pedidoId:guid}/itens/{itemId:guid}")]
    [ProducesResponseType<PedidoItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PedidoItemDto>> AtualizarStatusItem(
        Guid pedidoId,
        Guid itemId,
        [FromBody] AtualizarStatusItemRequest request,
        CancellationToken cancellationToken)
    {
        var eu = await currentUser.GetCurrentUsuarioAsync(cancellationToken);

        var pedido = await dbContext.Pedidos
            .Include(p => p.Grupo)
            .Include(p => p.CompradoresAtivos)
            .Include(p => p.Itens)
                .ThenInclude(i => i.CompradoPor)
            .FirstOrDefaultAsync(p => p.Id == pedidoId, cancellationToken);

        if (pedido is null || !await UsuarioParticipaDoPedidoAsync(pedido, eu.Id, cancellationToken))
        {
            return NotFound();
        }

        if (pedido.Status is StatusPedido.Concluido or StatusPedido.Cancelado or StatusPedido.Recusado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Pedido encerrado",
                Detail = "Não é possível alterar itens de um pedido já concluído, cancelado ou recusado."
            });
        }

        var estaComprando = pedido.CompradoresAtivos.Any(c => c.UsuarioId == eu.Id)
            || (!pedido.GrupoId.HasValue
                && pedido.Status == StatusPedido.NoMercado
                && pedido.CompradoresAtivos.Count == 0
                && pedido.DestinatarioId == eu.Id);

        if (!estaComprando)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Compra não iniciada",
                Detail = "Toque em \"Tô indo / No mercado\" antes de marcar os itens."
            });
        }

        var item = pedido.Itens.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        item.Comprado = request.Comprado;
        item.EmFalta = request.EmFalta;
        item.CompradoPorId = (request.Comprado || request.EmFalta) ? eu.Id : null;
        item.CompradoPor = (request.Comprado || request.EmFalta) ? eu : null;

        await dbContext.SaveChangesAsync(cancellationToken);

        var eventoItem = new PedidoItemAtualizadoEvent
        {
            PedidoId = pedido.Id,
            ItemId = item.Id,
            Comprado = item.Comprado,
            EmFalta = item.EmFalta,
            CompradoPorId = item.CompradoPorId,
            CompradoPorNome = item.CompradoPor?.Nome,
            AtualizadoEmUtc = DateTime.UtcNow
        };

        await pedidoHubContext.Clients
            .Group(PedidoHub.ObterNomeGrupoPedido(pedido.Id))
            .SendAsync(SignalRConstants.ClientEvents.ItemAtualizado, eventoItem, cancellationToken);

        if (item.Comprado || item.EmFalta)
        {
            var outrosParticipantesIds = await ObterOutrosParticipantesIdsAsync(pedido, eu.Id, cancellationToken);
            await fcmPushService.NotificarItemAtualizadoAsync(pedido, item, eu, outrosParticipantesIds, cancellationToken);
        }

        return Ok(MapItemToDto(item));
    }

    private IQueryable<Pedido> CriarQueryCompleta() => dbContext.Pedidos
        .Include(p => p.Solicitante)
        .Include(p => p.Destinatario)
        .Include(p => p.Grupo)
        .Include(p => p.CompradoresAtivos)
            .ThenInclude(c => c.Usuario)
        .Include(p => p.Itens)
            .ThenInclude(i => i.CompradoPor);

    private async Task<bool> UsuarioParticipaDoPedidoAsync(
        Pedido pedido,
        Guid usuarioId,
        CancellationToken cancellationToken)
    {
        if (pedido.SolicitanteId == usuarioId || pedido.DestinatarioId == usuarioId)
        {
            return true;
        }

        if (pedido.GrupoId.HasValue)
        {
            return await dbContext.GrupoMembros
                .AsNoTracking()
                .AnyAsync(gm => gm.GrupoId == pedido.GrupoId.Value && gm.UsuarioId == usuarioId, cancellationToken);
        }

        return false;
    }

    private async Task<IReadOnlyList<Guid>> ObterOutrosParticipantesIdsAsync(
        Pedido pedido,
        Guid usuarioAtualId,
        CancellationToken cancellationToken)
    {
        var participantes = new HashSet<Guid> { pedido.SolicitanteId };

        if (pedido.DestinatarioId.HasValue)
        {
            participantes.Add(pedido.DestinatarioId.Value);
        }

        if (pedido.GrupoId.HasValue)
        {
            var membrosIds = await dbContext.GrupoMembros
                .AsNoTracking()
                .Where(gm => gm.GrupoId == pedido.GrupoId.Value)
                .Select(gm => gm.UsuarioId)
                .ToListAsync(cancellationToken);

            foreach (var membroId in membrosIds)
            {
                participantes.Add(membroId);
            }
        }

        participantes.Remove(usuarioAtualId);
        return participantes.ToList();
    }

    private static PedidoResponse MapToResponse(Pedido pedido) => new()
    {
        Id = pedido.Id,
        Titulo = pedido.Titulo,
        SolicitanteId = pedido.SolicitanteId,
        SolicitanteNome = pedido.Solicitante.Nome,
        DestinatarioId = pedido.DestinatarioId,
        DestinatarioNome = pedido.Destinatario?.Nome,
        GrupoId = pedido.GrupoId,
        GrupoNome = pedido.Grupo?.Nome,
        Status = pedido.Status,
        MotivoRecusa = pedido.MotivoRecusa,
        CriadoEm = pedido.CriadoEm,
        ConcluidoEm = pedido.ConcluidoEm,
        CompradoresAtivos = MapCompradoresToDto(pedido),
        Itens = pedido.Itens.Select(MapItemToDto).ToList()
    };

    private static IReadOnlyList<UsuarioResumoDto> MapCompradoresToDto(Pedido pedido)
        => pedido.CompradoresAtivos
            .OrderBy(c => c.IniciadoEm)
            .Select(c => new UsuarioResumoDto
            {
                Id = c.Usuario.Id,
                Nome = c.Usuario.Nome,
                CodigoContato = c.Usuario.CodigoContato
            })
            .ToList();

    private static PedidoItemDto MapItemToDto(PedidoItem item) => new()
    {
        Id = item.Id,
        PedidoId = item.PedidoId,
        Descricao = item.Descricao,
        Quantidade = item.Quantidade,
        Observacao = item.Observacao,
        Comprado = item.Comprado,
        EmFalta = item.EmFalta,
        CompradoPorId = item.CompradoPorId,
        CompradoPorNome = item.CompradoPor?.Nome
    };
}
