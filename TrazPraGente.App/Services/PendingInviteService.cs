namespace TrazPraGente.App.Services;

public interface IPendingInviteService
{
    event Action<string>? TokenRecebido;
    string? ObterTokenPendente();
    string? ConsumirTokenPendente();
    void RegistrarToken(string token);
    void ProcessarUri(string? uriString);
}

public sealed class PendingInviteService : IPendingInviteService
{
    private const string PendingTokenKey = "TrazPraGente.PendingInviteToken";

    public event Action<string>? TokenRecebido;

    public string? ObterTokenPendente()
    {
        var token = Preferences.Default.Get(PendingTokenKey, string.Empty);
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }

    public string? ConsumirTokenPendente()
    {
        var token = ObterTokenPendente();
        if (token is not null)
        {
            Preferences.Default.Remove(PendingTokenKey);
        }

        return token;
    }

    public void RegistrarToken(string token)
    {
        var limpo = token.Trim();
        if (string.IsNullOrWhiteSpace(limpo))
        {
            return;
        }

        Preferences.Default.Set(PendingTokenKey, limpo);
        TokenRecebido?.Invoke(limpo);
    }

    public void ProcessarUri(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString) || !Uri.TryCreate(uriString, UriKind.Absolute, out var uri))
        {
            return;
        }

        // Suporta trazpragente://convite?token=ABC123 ou https://.../convite/ABC123
        var token = ExtrairQueryParam(uri.Query, "token");
        if (string.IsNullOrWhiteSpace(token))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && string.Equals(segments[0], "convite", StringComparison.OrdinalIgnoreCase))
            {
                token = Uri.UnescapeDataString(segments[1]);
            }
        }

        if (!string.IsNullOrWhiteSpace(token))
        {
            RegistrarToken(token);
        }
    }

    private static string? ExtrairQueryParam(string query, string key)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        var partes = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var parte in partes)
        {
            var kv = parte.Split('=', 2);
            if (kv.Length == 2 && string.Equals(kv[0], key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(kv[1]);
            }
        }

        return null;
    }
}
