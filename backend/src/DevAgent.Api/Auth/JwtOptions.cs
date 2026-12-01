using System.ComponentModel.DataAnnotations;

namespace DevAgent.Api.Auth;

/// <summary>Settings for issuing and validating DevAgent's own HS256 JWT access tokens.</summary>
public sealed class JwtOptions
{
    [Required]
    public string Issuer { get; set; } = "devagent";

    [Required]
    public string Audience { get; set; } = "devagent-api";

    /// <summary>Signing secret, at least 32 bytes, supplied through <c>Auth__Jwt__SigningKey</c>.</summary>
    public string? SigningKey { get; set; }

    /// <summary>Short-lived access token; longer sessions rely on rotating refresh tokens.</summary>
    [Range(1, 120)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(0, 60)]
    public int ClockSkewSeconds { get; set; } = 30;
}
