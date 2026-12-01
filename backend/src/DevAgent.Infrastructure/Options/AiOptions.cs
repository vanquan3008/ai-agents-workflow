using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

/// <summary>AI provider settings. Switching providers only needs <see cref="Provider"/> and an adapter; the application is unchanged.</summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public AiProvider Provider { get; set; } = AiProvider.Fake;

    [Required]
    public string DefaultModel { get; set; } = "claude-opus-5-5";

    /// <summary>Model per purpose (planner, coding, reviewer...); falls back to <see cref="DefaultModel"/>.</summary>
    public Dictionary<string, string> Models { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>low | medium | high | xhigh | max.</summary>
    [RegularExpression("^(low|medium|high|xhigh|max)$")]
    public string Effort { get; set; } = "high";

    [Range(10, 3600)]
    public int RequestTimeoutSeconds { get; set; } = 600;

    [Range(0, 10)]
    public int MaxRetries { get; set; } = 2;

    /// <summary>USD per million tokens by model, used for cost estimates and budget checks.</summary>
    public Dictionary<string, ModelPriceOptions> Pricing { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public AnthropicProviderOptions Anthropic { get; set; } = new();

    public string ModelFor(string purpose) =>
        Models.TryGetValue(purpose, out var model) && !string.IsNullOrWhiteSpace(model) ? model : DefaultModel;
}
