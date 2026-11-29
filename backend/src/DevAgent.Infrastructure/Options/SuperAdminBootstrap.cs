using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class SuperAdminBootstrap
{
    public string? Email { get; set; }

    /// <summary>Secret temporary password from <c>Bootstrap__SuperAdmin__Password</c>; must be changed on first sign-in.</summary>
    public string? Password { get; set; }

    [Required]
    public string DisplayName { get; set; } = "Super Admin";
}
