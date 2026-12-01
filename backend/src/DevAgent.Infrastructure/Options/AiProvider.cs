namespace DevAgent.Infrastructure.Options;

public enum AiProvider
{
    /// <summary>Deterministic, offline. For CI and development.</summary>
    Fake = 1,
    Anthropic = 2,
}
