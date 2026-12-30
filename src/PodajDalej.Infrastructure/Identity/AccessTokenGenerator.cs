using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace PodajDalej.Infrastructure.Identity;

/// <summary>
/// Creates access tokens (JWT) and knows how to check them.
/// </summary>
public sealed class AccessTokenGenerator(SymmetricSecurityKey key)
{
    private const string Issuer = "podaj-dalej-api";
    private const string Audience = "podaj-dalej-web";
    private const int MinimumKeyBytes = 32;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public string Create(ApplicationUser user)
    {
        var now = DateTime.UtcNow;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.Add(Lifetime),
            // The content is signed, not encrypted: anyone can read it, nobody can change it.
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email!),
                new Claim(JwtRegisteredClaimNames.Name, user.DisplayName ?? "")
            ]),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
    }

    public static TokenValidationParameters CreateValidationParameters(SymmetricSecurityKey key) => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = JwtRegisteredClaimNames.Name,
        // By default a token works 5 minutes longer than it should.
        ClockSkew = TimeSpan.Zero
    };

    /// <summary>
    /// Without a configured key, development gets a random one, so no secret is needed in the
    /// repository. Restarting the API then only forces the frontend to refresh its token.
    /// </summary>
    public static SymmetricSecurityKey CreateKey(string? configuredKey, bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return isDevelopment
                ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(MinimumKeyBytes))
                : throw new InvalidOperationException("Missing Jwt:Key configuration.");
        }

        var bytes = Encoding.UTF8.GetBytes(configuredKey);
        return bytes.Length >= MinimumKeyBytes
            ? new SymmetricSecurityKey(bytes)
            : throw new InvalidOperationException($"Jwt:Key must have at least {MinimumKeyBytes} bytes.");
    }
}
