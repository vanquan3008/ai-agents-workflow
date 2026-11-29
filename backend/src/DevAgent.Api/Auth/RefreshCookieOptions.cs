using System.ComponentModel.DataAnnotations;

namespace DevAgent.Api.Auth;

public sealed class RefreshCookieOptions
{
    [Required]
    public string Name { get; set; } = "devagent_rt";

    /// <summary>HTTPS-only cookie. Disable for local development over http://localhost.</summary>
    public bool Secure { get; set; } = true;
}
