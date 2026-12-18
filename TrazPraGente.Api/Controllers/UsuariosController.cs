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
[Route("api/usuarios")]
public sealed class UsuariosController(
    AppDbContext dbContext,
    ICurrentUserService currentUser,
    IFcmPushService fcmPushService) : ControllerBase
{
    /// <summary>
    /// Sincroniza ou cria o perfil do usuário autenticado após login no Firebase.
    /// Gera automaticamente um CodigoContato único no primeiro acesso.
    /// </summary>
    [HttpPost("sincronizar")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UsuarioDto>> Sincronizar(
        [FromBody] SincronizarUsuarioRequest request,
        CancellationToken cancellationToken)
    {
        var firebaseUid = currentUser.GetFirebaseUid();
        var nomeLimpo = request.Nome.Trim();
        var emailNormalizado = string.IsNullOrWhiteSpace(request.Email)
            ? currentUser.GetEmailFromClaims()?.Trim()
            : request.Email.Trim();

        var usuario = await dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.FirebaseUid == firebaseUid, cancellationToken);

        if (usuario is not null)
        {
            usuario.Nome = nomeLimpo;
            if (!string.IsNullOrWhiteSpace(emailNormalizado))
            {
                usuario.Email = emailNormalizado;
            }

            if (!string.IsNullOrWhiteSpace(request.FcmToken))
            {
                usuario.FcmToken = request.FcmToken.Trim();
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return Ok(MapToDto(usuario));
        }

        var codigoContato = await GerarCodigoContatoUnicoAsync(nomeLimpo, cancellationToken);

        usuario = new Usuario
        {
            Id = Guid.NewGuid(),
            FirebaseUid = firebaseUid,
            Nome = nomeLimpo,
            Email = emailNormalizado,
            CodigoContato = codigoContato,
            FcmToken = string.IsNullOrWhiteSpace(request.FcmToken) ? null : request.FcmToken.Trim(),
            Plano = PlanoUsuario.Free,
            CriadoEm = DateTime.UtcNow
        };

        dbContext.Usuarios.Add(usuario);
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(ObterPerfilAtual), MapToDto(usuario));
    }

    /// <summary>
    /// Retorna os dados do perfil do usuário autenticado.
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UsuarioDto>> ObterPerfilAtual(CancellationToken cancellationToken)
    {
        var usuario = await currentUser.GetCurrentUsuarioAsync(cancellationToken);
        return Ok(MapToDto(usuario));
    }

    /// <summary>
    /// Atualiza o token FCM utilizado para entrega de notificações push.
    /// </summary>
    [HttpPut("me/fcm-token")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AtualizarFcmToken(
        [FromBody] AtualizarFcmTokenRequest request,
        CancellationToken cancellationToken)
    {
        var usuario = await currentUser.GetCurrentUsuarioAsync(cancellationToken);
        usuario.FcmToken = request.FcmToken.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Envia uma notificação push FCM de teste para o dispositivo registrado do usuário autenticado.
    /// </summary>
    [HttpPost("me/testar-push")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TestarPush(CancellationToken cancellationToken)
    {
        var usuario = await currentUser.GetCurrentUsuarioAsync(cancellationToken);
        var (enviado, mensagem) = await fcmPushService.EnviarPushTesteAsync(usuario, cancellationToken);

        if (!enviado)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falha ao enviar push de teste",
                Detail = mensagem
            });
        }

        return Ok(new { enviado, mensagem });
    }

    private async Task<string> GerarCodigoContatoUnicoAsync(string nome, CancellationToken cancellationToken)
    {
        for (var tentativa = 0; tentativa < 25; tentativa++)
        {
            var digitos = tentativa < 15 ? 3 : 4;
            var candidato = CodigoContatoGenerator.Gerar(nome, digitos);

            var existe = await dbContext.Usuarios
                .AsNoTracking()
                .AnyAsync(u => u.CodigoContato == candidato, cancellationToken);

            if (!existe)
            {
                return candidato;
            }
        }

        return CodigoContatoGenerator.Gerar(nome, 6);
    }

    private static UsuarioDto MapToDto(Usuario usuario) => new()
    {
        Id = usuario.Id,
        Nome = usuario.Nome,
        Email = usuario.Email,
        CodigoContato = usuario.CodigoContato,
        Plano = usuario.Plano,
        PlanoExpiraEm = usuario.PlanoExpiraEm,
        CriadoEm = usuario.CriadoEm
    };
}
