using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Options;

internal sealed class DiscordOptionsValidator : IValidateOptions<DiscordOptions>
{
    public ValidateOptionsResult Validate(string? name, DiscordOptions options)
    {
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.BotToken))
        {
            failures.Add("Discord:BotToken là bắt buộc khi Discord:Enabled = true (cấp qua env Discord__BotToken).");
        }

        if (string.IsNullOrWhiteSpace(options.NotificationChannelId))
        {
            failures.Add("Discord:NotificationChannelId là bắt buộc khi Discord:Enabled = true.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
