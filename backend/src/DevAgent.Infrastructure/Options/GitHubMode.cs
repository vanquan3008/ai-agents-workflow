namespace DevAgent.Infrastructure.Options;

public enum GitHubMode
{
    /// <summary>Not configured: every call fails explicitly and tasks are blocked.</summary>
    Disabled = 1,

    /// <summary>Deterministic stand-in, Development/Testing only.</summary>
    Fake = 2,

    /// <summary>Real GitHub App.</summary>
    App = 3,
}
