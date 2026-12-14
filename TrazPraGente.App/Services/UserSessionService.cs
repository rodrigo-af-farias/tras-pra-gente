using TrazPraGente.Shared.DTOs;

namespace TrazPraGente.App.Services;

public interface IUserSessionService
{
    UsuarioDto? UsuarioAtual { get; }
    void DefinirUsuario(UsuarioDto usuario);
    void Limpar();
}

public sealed class UserSessionService : IUserSessionService
{
    public UsuarioDto? UsuarioAtual { get; private set; }

    public void DefinirUsuario(UsuarioDto usuario) => UsuarioAtual = usuario;

    public void Limpar() => UsuarioAtual = null;
}
