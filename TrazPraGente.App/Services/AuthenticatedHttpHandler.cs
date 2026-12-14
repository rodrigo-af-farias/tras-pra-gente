using System.Net.Http.Headers;

namespace TrazPraGente.App.Services;

/// <summary>
/// DelegatingHandler que injeta automaticamente o JWT Bearer Token do Firebase em todas as chamadas à API.
/// </summary>
public sealed class AuthenticatedHttpHandler(IFirebaseAuthService authService) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await authService.GetIdTokenAsync(forceRefresh: false, cancellationToken);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var refreshedToken = await authService.GetIdTokenAsync(forceRefresh: true, cancellationToken);
            if (!string.IsNullOrWhiteSpace(refreshedToken) && refreshedToken != token)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshedToken);
                response.Dispose();
                response = await base.SendAsync(request, cancellationToken);
            }
        }

        return response;
    }
}
