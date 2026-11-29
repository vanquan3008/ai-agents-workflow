using Microsoft.Extensions.Options;

namespace DevAgent.Api.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [ValidateObjectMembers]
    public JwtOptions Jwt { get; set; } = new();

    [ValidateObjectMembers]
    public RefreshCookieOptions RefreshCookie { get; set; } = new();
}
