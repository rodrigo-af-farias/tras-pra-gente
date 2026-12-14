using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TrazPraGente.Api.Data;
using TrazPraGente.Api.Entities;

namespace TrazPraGente.Api.Services;

public sealed class UsuarioNaoSincronizadoException()
    : Exception("Usuário autenticado ainda não possui perfil sincronizado. Chame POST /api/usuarios/sincronizar primeiro.");

public interface ICurrentUserService
{
    string GetFirebaseUid();
    string? GetEmailFromClaims();
    string? GetNameFromClaims();
    Task<Usuario> GetCurrentUsuarioAsync(CancellationToken cancellationToken = default);
    Task<Guid> GetCurrentUsuarioIdAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolve exclusivamente o usuário autenticado a partir das Claims do JWT validado pelo Firebase.
/// Nunca confia em IDs enviados no corpo ou query string pelo cliente.
/// </summary>
public sealed class CurrentUserService(
    IHttpContextAccessor httpContextAccessor,
    AppDbContext dbContext) : ICurrentUserService
{
    private Usuario? _cachedUsuario;

    public string GetFirebaseUid()
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            throw new UnauthorizedAccessException("Usuário não autenticado.");
        }

        var firebaseUid = user.FindFirstValue("user_id")
            ?? user.FindFirstValue("sub")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(firebaseUid))
        {
            throw new UnauthorizedAccessException("Claim de identificação Firebase (user_id/sub) ausente no token.");
        }

        return firebaseUid;
    }

    public string? GetEmailFromClaims()
    {
        var user = httpContextAccessor.HttpContext?.User;
        return user?.FindFirstValue("email") ?? user?.FindFirstValue(ClaimTypes.Email);
    }

    public string? GetNameFromClaims()
    {
        var user = httpContextAccessor.HttpContext?.User;
        return user?.FindFirstValue("name") ?? user?.FindFirstValue(ClaimTypes.Name);
    }

    public async Task<Usuario> GetCurrentUsuarioAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedUsuario is not null)
        {
            return _cachedUsuario;
        }

        var firebaseUid = GetFirebaseUid();
        var usuario = await dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.FirebaseUid == firebaseUid, cancellationToken);

        if (usuario is null)
        {
            throw new UsuarioNaoSincronizadoException();
        }

        _cachedUsuario = usuario;
        return usuario;
    }

    public async Task<Guid> GetCurrentUsuarioIdAsync(CancellationToken cancellationToken = default)
    {
        var usuario = await GetCurrentUsuarioAsync(cancellationToken);
        return usuario.Id;
    }
}
