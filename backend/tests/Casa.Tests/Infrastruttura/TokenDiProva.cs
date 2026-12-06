using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Casa.Tests.Infrastruttura;

/// <summary>Emette token con la stessa forma degli ID token Firebase, firmati con una chiave di test.</summary>
public static class TokenDiProva
{
    public const string ProjectId = "casa-test";

    public static readonly SymmetricSecurityKey Chiave =
        new(Encoding.UTF8.GetBytes("chiave-di-test-lunga-almeno-32-byte-per-hmac-sha256"));

    public static string Crea(
        string uid,
        string email = "mario@example.com",
        string? nome = "Mario Rossi",
        string audience = ProjectId,
        DateTime? scadenza = null)
    {
        var claims = new List<Claim>
        {
            new("user_id", uid),
            new("sub", uid),
            new("email", email),
        };
        if (nome is not null)
        {
            claims.Add(new Claim("name", nome));
        }

        var scade = scadenza ?? DateTime.UtcNow.AddHours(1);
        var descrittore = new SecurityTokenDescriptor
        {
            Issuer = $"https://securetoken.google.com/{ProjectId}",
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = scade.AddHours(-2),
            IssuedAt = scade.AddHours(-2),
            Expires = scade,
            SigningCredentials = new SigningCredentials(Chiave, SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descrittore);
    }

    public static string NuovoUid() => "uid-" + Guid.NewGuid().ToString("N");
}
