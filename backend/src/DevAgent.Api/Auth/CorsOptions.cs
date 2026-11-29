namespace DevAgent.Api.Auth;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "dashboard";

    public string[] AllowedOrigins { get; set; } = [];
}
