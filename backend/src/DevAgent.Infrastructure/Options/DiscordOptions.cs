using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class DiscordOptions
{
    public const string SectionName = "Discord";

    public bool Enabled { get; set; }

    /// <summary>Secret, supplied through <c>Discord__BotToken</c>.</summary>
    public string? BotToken { get; set; }

    public string? ApplicationId { get; set; }

    public string? GuildId { get; set; }

    /// <summary>Channel receiving approval, completion and failure notifications.</summary>
    public string? NotificationChannelId { get; set; }

    [Url]
    public string ApiBaseUrl { get; set; } = "https://discord.com/api/v10";

    [Range(1, 300)]
    public int RequestTimeoutSeconds { get; set; } = 15;

    [Range(1, 600)]
    public int RetryAfterFallbackSeconds { get; set; } = 5;
}
