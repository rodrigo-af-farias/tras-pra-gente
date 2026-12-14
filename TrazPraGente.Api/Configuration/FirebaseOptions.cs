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
    /// Em produção, prefira a variável de ambiente GOOGLE_APPLICATION_CREDENTIALS ou Secret no Azure.
    /// </summary>
    public string? CredentialsPath { get; set; }
}
