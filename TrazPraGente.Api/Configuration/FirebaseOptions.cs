namespace TrazPraGente.Api.Configuration;

public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    /// <summary>
    /// ID do projeto no Firebase Console (usado para validar Issuer e Audience do JWT).
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Caminho opcional para o arquivo JSON da conta de serviço do Firebase Admin SDK.
    /// </summary>
    public string? CredentialsPath { get; set; }

    /// <summary>
    /// Conteúdo JSON (ou Base64 do JSON) da conta de serviço do Firebase Admin SDK.
    /// Ideal para configurar diretamente em Environment Variables no Azure App Service.
    /// </summary>
    public string? CredentialsJson { get; set; }
}
