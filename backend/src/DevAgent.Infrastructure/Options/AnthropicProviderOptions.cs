namespace DevAgent.Infrastructure.Options;

public sealed class AnthropicProviderOptions
{
    /// <summary>Secret, supplied through <c>Ai__Anthropic__ApiKey</c> or user-secrets.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Empty uses the SDK's default endpoint.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Enables the server-side fallback beta when the model refuses.</summary>
    public bool EnableServerSideFallback { get; set; } = true;
}
