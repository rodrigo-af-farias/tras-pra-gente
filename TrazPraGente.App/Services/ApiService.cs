using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TrazPraGente.Shared.DTOs;

namespace TrazPraGente.App.Services;

public sealed class ApiException(string message, HttpStatusCode? statusCode = null) : Exception(message)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
}

public interface IApiService
{
    Task<UsuarioDto> SincronizarUsuarioAsync(SincronizarUsuarioRequest request, CancellationToken cancellationToken = default);
    Task<UsuarioDto> ObterPerfilAtualAsync(CancellationToken cancellationToken = default);
    Task AtualizarFcmTokenAsync(string fcmToken, CancellationToken cancellationToken = default);
    Task<string> TestarPushAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConexaoDto>> ListarConexoesAsync(CancellationToken cancellationToken = default);
    Task<ConexaoDto> SolicitarConexaoAsync(string codigoContato, CancellationToken cancellationToken = default);
    Task<ConexaoDto?> ResponderConexaoAsync(Guid conexaoId, bool aceitar, bool bloquear = false, CancellationToken cancellationToken = default);
    Task RemoverConexaoAsync(Guid conexaoId, CancellationToken cancellationToken = default);
    Task<ConviteLinkResponse> CriarConviteLinkAsync(CancellationToken cancellationToken = default);
    Task<DetalhesConviteLinkResponse> ObterConviteLinkAsync(string token, CancellationToken cancellationToken = default);
    Task<ConexaoDto> SolicitarConexaoPorLinkAsync(string token, CancellationToken cancellationToken = default);
    Task RevogarConvitesLinkAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GrupoDto>> ListarGruposAsync(CancellationToken cancellationToken = default);
    Task<GrupoDto> ObterGrupoAsync(Guid grupoId, CancellationToken cancellationToken = default);
    Task<GrupoDto> CriarGrupoAsync(CriarGrupoRequest request, CancellationToken cancellationToken = default);
    Task<GrupoDto> AtualizarGrupoAsync(Guid grupoId, AtualizarGrupoRequest request, CancellationToken cancellationToken = default);
    Task ExcluirGrupoAsync(Guid grupoId, CancellationToken cancellationToken = default);
    Task<GrupoDto> AdicionarMembroGrupoAsync(Guid grupoId, Guid usuarioId, CancellationToken cancellationToken = default);
    Task RemoverMembroGrupoAsync(Guid grupoId, Guid usuarioId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PedidoResponse>> ListarPedidosRecebidosAsync(bool incluirConcluidos = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PedidoResponse>> ListarPedidosEnviadosAsync(bool incluirConcluidos = false, CancellationToken cancellationToken = default);
    Task<PedidoResponse> ObterPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default);
    Task<PedidoResponse> CriarPedidoAsync(CriarPedidoRequest request, CancellationToken cancellationToken = default);
    Task<PedidoResponse> AtualizarStatusPedidoAsync(Guid pedidoId, AtualizarStatusPedidoRequest request, CancellationToken cancellationToken = default);
    Task<PedidoItemDto> AtualizarStatusItemAsync(Guid pedidoId, Guid itemId, AtualizarStatusItemRequest request, CancellationToken cancellationToken = default);
}

public sealed class ApiService(HttpClient httpClient) : IApiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<UsuarioDto> SincronizarUsuarioAsync(SincronizarUsuarioRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<UsuarioDto>(() => httpClient.PostAsJsonAsync("api/usuarios/sincronizar", request, JsonOptions, cancellationToken), cancellationToken);

    public Task<UsuarioDto> ObterPerfilAtualAsync(CancellationToken cancellationToken = default)
        => SendAndReadAsync<UsuarioDto>(() => httpClient.GetAsync("api/usuarios/me", cancellationToken), cancellationToken);

    public Task AtualizarFcmTokenAsync(string fcmToken, CancellationToken cancellationToken = default)
        => SendAsync(() => httpClient.PutAsJsonAsync("api/usuarios/me/fcm-token", new AtualizarFcmTokenRequest { FcmToken = fcmToken }, JsonOptions, cancellationToken), cancellationToken);

    public async Task<string> TestarPushAsync(CancellationToken cancellationToken = default)
    {
        using var response = await ExecuteWithNetworkGuardAsync(() => httpClient.PostAsync("api/usuarios/me/testar-push", content: null, cancellationToken));
        await EnsureSuccessAsync(response, cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("mensagem", out var msg) && msg.ValueKind == JsonValueKind.String)
            {
                return msg.GetString() ?? "Push de teste enviado!";
            }
        }
        catch (JsonException)
        {
        }

        return "Push de teste enviado!";
    }

    public Task<IReadOnlyList<ConexaoDto>> ListarConexoesAsync(CancellationToken cancellationToken = default)
        => SendAndReadAsync<IReadOnlyList<ConexaoDto>>(() => httpClient.GetAsync("api/conexoes", cancellationToken), cancellationToken);

    public Task<ConexaoDto> SolicitarConexaoAsync(string codigoContato, CancellationToken cancellationToken = default)
        => SendAndReadAsync<ConexaoDto>(() => httpClient.PostAsJsonAsync("api/conexoes/solicitar", new SolicitarConexaoRequest { CodigoContato = codigoContato }, JsonOptions, cancellationToken), cancellationToken);

    public async Task<ConexaoDto?> ResponderConexaoAsync(Guid conexaoId, bool aceitar, bool bloquear = false, CancellationToken cancellationToken = default)
    {
        var response = await ExecuteWithNetworkGuardAsync(
            () => httpClient.PutAsJsonAsync(
                $"api/conexoes/{conexaoId}/responder",
                new ResponderConexaoRequest { Aceitar = aceitar, Bloquear = bloquear },
                JsonOptions,
                cancellationToken));

        await EnsureSuccessAsync(response, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return null;
        }

        return await response.Content.ReadFromJsonAsync<ConexaoDto>(JsonOptions, cancellationToken);
    }

    public Task RemoverConexaoAsync(Guid conexaoId, CancellationToken cancellationToken = default)
        => SendAsync(() => httpClient.DeleteAsync($"api/conexoes/{conexaoId}", cancellationToken), cancellationToken);

    public Task<ConviteLinkResponse> CriarConviteLinkAsync(CancellationToken cancellationToken = default)
        => SendAndReadAsync<ConviteLinkResponse>(() => httpClient.PostAsync("api/conexoes/convites-link", content: null, cancellationToken), cancellationToken);

    public Task<DetalhesConviteLinkResponse> ObterConviteLinkAsync(string token, CancellationToken cancellationToken = default)
        => SendAndReadAsync<DetalhesConviteLinkResponse>(() => httpClient.GetAsync($"api/conexoes/convites-link/{Uri.EscapeDataString(token)}", cancellationToken), cancellationToken);

    public Task<ConexaoDto> SolicitarConexaoPorLinkAsync(string token, CancellationToken cancellationToken = default)
        => SendAndReadAsync<ConexaoDto>(() => httpClient.PostAsync($"api/conexoes/convites-link/{Uri.EscapeDataString(token)}/solicitar", content: null, cancellationToken), cancellationToken);

    public Task RevogarConvitesLinkAsync(CancellationToken cancellationToken = default)
        => SendAsync(() => httpClient.DeleteAsync("api/conexoes/convites-link", cancellationToken), cancellationToken);

    public Task<IReadOnlyList<GrupoDto>> ListarGruposAsync(CancellationToken cancellationToken = default)
        => SendAndReadAsync<IReadOnlyList<GrupoDto>>(() => httpClient.GetAsync("api/grupos", cancellationToken), cancellationToken);

    public Task<GrupoDto> ObterGrupoAsync(Guid grupoId, CancellationToken cancellationToken = default)
        => SendAndReadAsync<GrupoDto>(() => httpClient.GetAsync($"api/grupos/{grupoId}", cancellationToken), cancellationToken);

    public Task<GrupoDto> CriarGrupoAsync(CriarGrupoRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<GrupoDto>(() => httpClient.PostAsJsonAsync("api/grupos", request, JsonOptions, cancellationToken), cancellationToken);

    public Task<GrupoDto> AtualizarGrupoAsync(Guid grupoId, AtualizarGrupoRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<GrupoDto>(() => httpClient.PutAsJsonAsync($"api/grupos/{grupoId}", request, JsonOptions, cancellationToken), cancellationToken);

    public Task ExcluirGrupoAsync(Guid grupoId, CancellationToken cancellationToken = default)
        => SendAsync(() => httpClient.DeleteAsync($"api/grupos/{grupoId}", cancellationToken), cancellationToken);

    public Task<GrupoDto> AdicionarMembroGrupoAsync(Guid grupoId, Guid usuarioId, CancellationToken cancellationToken = default)
        => SendAndReadAsync<GrupoDto>(() => httpClient.PostAsJsonAsync($"api/grupos/{grupoId}/membros", new AdicionarMembroGrupoRequest { UsuarioId = usuarioId }, JsonOptions, cancellationToken), cancellationToken);

    public Task RemoverMembroGrupoAsync(Guid grupoId, Guid usuarioId, CancellationToken cancellationToken = default)
        => SendAsync(() => httpClient.DeleteAsync($"api/grupos/{grupoId}/membros/{usuarioId}", cancellationToken), cancellationToken);

    public Task<IReadOnlyList<PedidoResponse>> ListarPedidosRecebidosAsync(bool incluirConcluidos = false, CancellationToken cancellationToken = default)
        => SendAndReadAsync<IReadOnlyList<PedidoResponse>>(() => httpClient.GetAsync($"api/pedidos/recebidos?incluirConcluidos={incluirConcluidos}", cancellationToken), cancellationToken);

    public Task<IReadOnlyList<PedidoResponse>> ListarPedidosEnviadosAsync(bool incluirConcluidos = false, CancellationToken cancellationToken = default)
        => SendAndReadAsync<IReadOnlyList<PedidoResponse>>(() => httpClient.GetAsync($"api/pedidos/enviados?incluirConcluidos={incluirConcluidos}", cancellationToken), cancellationToken);

    public Task<PedidoResponse> ObterPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default)
        => SendAndReadAsync<PedidoResponse>(() => httpClient.GetAsync($"api/pedidos/{pedidoId}", cancellationToken), cancellationToken);

    public Task<PedidoResponse> CriarPedidoAsync(CriarPedidoRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<PedidoResponse>(() => httpClient.PostAsJsonAsync("api/pedidos", request, JsonOptions, cancellationToken), cancellationToken);

    public Task<PedidoResponse> AtualizarStatusPedidoAsync(Guid pedidoId, AtualizarStatusPedidoRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<PedidoResponse>(() => httpClient.PatchAsJsonAsync($"api/pedidos/{pedidoId}/status", request, JsonOptions, cancellationToken), cancellationToken);

    public Task<PedidoItemDto> AtualizarStatusItemAsync(Guid pedidoId, Guid itemId, AtualizarStatusItemRequest request, CancellationToken cancellationToken = default)
        => SendAndReadAsync<PedidoItemDto>(() => httpClient.PatchAsJsonAsync($"api/pedidos/{pedidoId}/itens/{itemId}", request, JsonOptions, cancellationToken), cancellationToken);

    private static async Task<T> SendAndReadAsync<T>(
        Func<Task<HttpResponseMessage>> action,
        CancellationToken cancellationToken)
    {
        using var response = await ExecuteWithNetworkGuardAsync(action);
        await EnsureSuccessAsync(response, cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        return result ?? throw new ApiException("Resposta vazia recebida do servidor.", response.StatusCode);
    }

    private static async Task SendAsync(
        Func<Task<HttpResponseMessage>> action,
        CancellationToken cancellationToken)
    {
        using var response = await ExecuteWithNetworkGuardAsync(action);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private static async Task<HttpResponseMessage> ExecuteWithNetworkGuardAsync(Func<Task<HttpResponseMessage>> action)
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                return await action();
            }
            catch (HttpRequestException) when (attempt == 1)
            {
                await Task.Delay(1500);
            }
            catch (IOException) when (attempt == 1)
            {
                await Task.Delay(1500);
            }
            catch (HttpRequestException)
            {
                throw new ApiException("Sem conexão com o servidor. Verifique sua internet e tente novamente.");
            }
            catch (IOException)
            {
                throw new ApiException("A conexão com o servidor foi interrompida enquanto ele iniciava. Tente novamente.");
            }
            catch (TaskCanceledException)
            {
                throw new ApiException("O servidor demorou para responder (acordando o banco gratuito). Toque novamente.");
            }
        }

        throw new ApiException("Sem conexão com o servidor. Tente novamente.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Sua sessão expirou. Faça login novamente.",
            HttpStatusCode.Forbidden => "Você não tem permissão para realizar esta ação.",
            HttpStatusCode.NotFound => "Registro não encontrado.",
            _ => $"Erro ao comunicar com o servidor ({(int)response.StatusCode})."
        };

        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                {
                    var detailText = detail.GetString();
                    if (!string.IsNullOrWhiteSpace(detailText))
                    {
                        message = detailText;
                    }
                }
                else if (doc.RootElement.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                {
                    var titleText = title.GetString();
                    if (!string.IsNullOrWhiteSpace(titleText))
                    {
                        message = titleText;
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignora parsing caso o corpo de erro não seja JSON.
        }

        throw new ApiException(message, response.StatusCode);
    }
}
