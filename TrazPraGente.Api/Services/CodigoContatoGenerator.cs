using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TrazPraGente.Api.Services;

/// <summary>
/// Gera códigos de contato únicos no formato PRIMEIRONOME#849.
/// </summary>
public static class CodigoContatoGenerator
{
    public static string Gerar(string nome, int digitos = 3)
    {
        var primeiroNome = (nome ?? string.Empty)
            .Trim()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? "USER";

        var normalizado = primeiroNome.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(8);

        foreach (var c in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var upper = char.ToUpperInvariant(c);
            if (upper is >= 'A' and <= 'Z')
            {
                builder.Append(upper);
                if (builder.Length == 8)
                {
                    break;
                }
            }
        }

        var prefixo = builder.Length >= 2 ? builder.ToString() : "USER";
        var max = (int)Math.Pow(10, Math.Clamp(digitos, 3, 6));
        var numero = RandomNumberGenerator.GetInt32(0, max);

        return $"{prefixo}#{numero.ToString($"D{Math.Clamp(digitos, 3, 6)}", CultureInfo.InvariantCulture)}";
    }
}
