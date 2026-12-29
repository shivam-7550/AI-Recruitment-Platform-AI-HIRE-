using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Services.Auth;

public sealed record GoogleIdentity(string Subject, string Email, string Name);

public sealed class GoogleIdentityVerifier(IConfiguration configuration)
{
    private readonly ConfigurationManager<OpenIdConnectConfiguration> discovery = new("https://accounts.google.com/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever());

    public async Task<GoogleIdentity> VerifyAsync(string credential, string nonce, CancellationToken cancellationToken)
    {
        var clientId = configuration["Authentication:Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId)) throw new InvalidOperationException("Google sign-in is not configured.");
        var config = await discovery.GetConfigurationAsync(cancellationToken);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(credential, new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidateAudience = true, ValidAudience = clientId,
            ValidateLifetime = true, RequireExpirationTime = true,
            RequireSignedTokens = true, ValidateIssuerSigningKey = true, IssuerSigningKeys = config.SigningKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ClockSkew = TimeSpan.FromMinutes(1)
        }, out _);
        string? Claim(string name) => principal.FindFirst(name)?.Value;
        if (Claim("nonce") != nonce || !string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(Claim("sub")) || string.IsNullOrWhiteSpace(Claim("email")))
            throw new SecurityTokenValidationException("Google identity verification failed.");
        return new GoogleIdentity(Claim("sub")!, Claim("email")!.Trim().ToLowerInvariant(), Claim("name") ?? Claim("email")!);
    }
}
