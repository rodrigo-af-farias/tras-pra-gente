using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Data;

namespace TrazPraGente.Api.Hubs;

/// <summary>
/// Hub SignalR self-hosted para atualizações ao vivo de pedidos e check-list no mercado.
/// Valida estritamente a identidade via JWT Firebase e a participação no pedido antes de permitir inscrição.
/// </summary>
[Authorize]
public sealed class PedidoHub(
    AppDbContext dbContext,
    ILogger<PedidoHub> logger) : Hub
{
    public static string ObterNomeGrupoPedido(Guid pedidoId) => $"pedido:{pedidoId:N}";
    public static string ObterNomeGrupoUsuario(Guid usuarioId) => $"usuario:{usuarioId:N}";

    public override async Task OnConnectedAsync()
    {
        var usuarioId = await ObterUsuarioIdAutenticadoAsync();
        if (usuarioId.HasValue)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, ObterNomeGrupoUsuario(usuarioId.Value));
        }

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Inscreve a conexão atual para receber atualizações em tempo real de um pedido específico.
    /// </summary>
    public async Task EntrarNoPedido(Guid pedidoId)
    {
        var usuarioId = await ObterUsuarioIdAutenticadoAsync();
        if (!usuarioId.HasValue)
        {
            throw new HubException("Usuário autenticado não possui perfil sincronizado.");
        }

        var pedido = await dbContext.Pedidos
            .AsNoTracking()
            .Select(p => new { p.Id, p.SolicitanteId, p.DestinatarioId, p.GrupoId })
            .FirstOrDefaultAsync(p => p.Id == pedidoId);

        if (pedido is null)
        {
            throw new HubException("Pedido não encontrado.");
        }

        var participa = pedido.SolicitanteId == usuarioId.Value
            || pedido.DestinatarioId == usuarioId.Value;

        if (!participa && pedido.GrupoId.HasValue)
        {
            participa = await dbContext.GrupoMembros
                .AsNoTracking()
                .AnyAsync(gm => gm.GrupoId == pedido.GrupoId.Value && gm.UsuarioId == usuarioId.Value);
        }

        if (!participa)
        {
            logger.LogWarning(
                "Tentativa de inscrição não autorizada no pedido {PedidoId} pelo usuário {UsuarioId}.",
                pedidoId,
                usuarioId.Value);
            throw new HubException("Acesso negado ao pedido.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ObterNomeGrupoPedido(pedidoId));
    }

    /// <summary>
    /// Remove a inscrição da conexão atual das atualizações de um pedido.
    /// </summary>
    public async Task SairDoPedido(Guid pedidoId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ObterNomeGrupoPedido(pedidoId));
    }

    private async Task<Guid?> ObterUsuarioIdAutenticadoAsync()
    {
        var firebaseUid = Context.User?.FindFirstValue("user_id")
            ?? Context.User?.FindFirstValue("sub")
            ?? Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(firebaseUid))
        {
            return null;
        }

        return await dbContext.Usuarios
            .AsNoTracking()
            .Where(u => u.FirebaseUid == firebaseUid)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync();
    }
}
