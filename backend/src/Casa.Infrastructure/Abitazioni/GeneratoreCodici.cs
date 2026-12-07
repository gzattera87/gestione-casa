using System.Buffers.Text;
using System.Security.Cryptography;

namespace Casa.Infrastructure.Abitazioni;

/// <summary>Codici segreti non indovinabili: 128 bit casuali crittografici in Base64Url (22 caratteri).</summary>
public static class GeneratoreCodici
{
    public const int ByteCasuali = 16;

    public static string Nuovo() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(ByteCasuali));
}
