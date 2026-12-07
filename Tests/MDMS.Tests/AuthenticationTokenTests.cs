using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MDMS.API.Authentication;
using MDMS.Application;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MDMS.Tests;

public sealed class AuthenticationTokenTests
{
    private const string SigningKey = "test-only-signing-key-that-is-at-least-32-bytes-long";

    [Fact]
    public void Issue_ProducesSignedShortLivedTokenWithRoleAndResourceScope()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "mdms-test",
            Audience = "mdms-client-test",
            SigningKey = SigningKey,
            AccessTokenMinutes = 15
        });
        var issuer = new AccessTokenIssuer(options);
        var before = DateTimeOffset.UtcNow;

        var (token, expiresAt) = issuer.Issue(new AuthenticatedUser(42, "Test User", "test@example.test", "Zone Admin", 7, null));

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = options.Value.Issuer,
            ValidateAudience = true,
            ValidAudience = options.Value.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role"
        }, out _);

        Assert.Equal("42", principal.FindFirst("sub")?.Value);
        Assert.Equal("Zone Admin", principal.FindFirst("role")?.Value);
        Assert.Equal("7", principal.FindFirst("zone_id")?.Value);
        Assert.Null(principal.FindFirst("customer_id"));
        Assert.Equal("test@example.test", principal.FindFirst("email")?.Value);
        Assert.InRange(expiresAt, before.AddMinutes(14), before.AddMinutes(16));
        Assert.DoesNotContain(principal.Claims, claim => claim.Type.Contains("password", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Issue_DoesNotAddZoneOrCustomerScopeToEnterpriseUser()
    {
        var issuer = new AccessTokenIssuer(Options.Create(new JwtOptions
        {
            Issuer = "mdms-test", Audience = "mdms-client-test", SigningKey = SigningKey, AccessTokenMinutes = 5
        }));

        var (token, _) = issuer.Issue(new AuthenticatedUser(1, "Enterprise Admin", "admin@example.test", "Enterprise Admin", null, null));
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims;

        Assert.Equal("Enterprise Admin", claims.Single(x => x.Type == "role").Value);
        Assert.DoesNotContain(claims, x => x.Type is "zone_id" or "customer_id");
    }
}
