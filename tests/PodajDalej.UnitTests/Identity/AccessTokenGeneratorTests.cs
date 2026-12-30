using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PodajDalej.Infrastructure.Identity;
using Xunit;

namespace PodajDalej.UnitTests.Identity;

public sealed class AccessTokenGeneratorTests
{
    private static readonly SymmetricSecurityKey Key = AccessTokenGenerator.CreateKey(new string('a', 32), false);

    private static readonly ApplicationUser User = new()
    {
        Id = Guid.NewGuid(),
        Email = "gracz@example.com",
        DisplayName = "Gracz"
    };

    [Fact]
    public void Create_PutsUserAndFifteenMinuteLifetimeInToken()
    {
        var token = new JsonWebToken(new AccessTokenGenerator(Key).Create(User));

        Assert.Equal(User.Id.ToString(), token.Subject);
        Assert.Equal("gracz@example.com", token.GetClaim("email").Value);
        Assert.Equal("Gracz", token.GetClaim("name").Value);
        Assert.Equal(TimeSpan.FromMinutes(15), token.ValidTo - token.ValidFrom);
    }

    [Fact]
    public async Task Validation_AcceptsOnlyTokenSignedWithOurKey()
    {
        var otherKey = AccessTokenGenerator.CreateKey(new string('b', 32), false);

        Assert.True(await IsValidAsync(new AccessTokenGenerator(Key).Create(User)));
        Assert.False(await IsValidAsync(new AccessTokenGenerator(otherKey).Create(User)));
    }

    [Fact]
    public async Task Validation_RejectsTokenThatHasJustExpired()
    {
        var parameters = AccessTokenGenerator.CreateValidationParameters(Key);
        var now = DateTime.UtcNow;
        var expired = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = parameters.ValidIssuer,
            Audience = parameters.ValidAudience,
            NotBefore = now.AddMinutes(-15),
            Expires = now.AddSeconds(-2),
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)
        });

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(expired, parameters);

        Assert.IsType<SecurityTokenExpiredException>(result.Exception);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("za-krotki")]
    public void CreateKey_RequiresLongKeyOutsideDevelopment(string? key) =>
        Assert.Throws<InvalidOperationException>(() => AccessTokenGenerator.CreateKey(key, isDevelopment: false));

    [Fact]
    public void CreateKey_IsRandomInDevelopmentWhenNotConfigured() =>
        Assert.NotEqual(
            AccessTokenGenerator.CreateKey(null, isDevelopment: true).Key,
            AccessTokenGenerator.CreateKey(null, isDevelopment: true).Key);

    private static async Task<bool> IsValidAsync(string token) =>
        (await new JsonWebTokenHandler().ValidateTokenAsync(
            token, AccessTokenGenerator.CreateValidationParameters(Key))).IsValid;
}
