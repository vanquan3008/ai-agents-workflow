using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Options;

internal sealed class GitHubOptionsValidator(IHostEnvironment environment) : IValidateOptions<GitHubOptions>
{
    public ValidateOptionsResult Validate(string? name, GitHubOptions options)
    {
        var failures = new List<string>();
        if (options.Mode == GitHubMode.Fake && environment.IsProduction())
        {
            failures.Add("GitHub:Mode = Fake không được phép ở Production.");
        }

        if (options.Mode == GitHubMode.App)
        {
            if (options.AppId is null or <= 0)
            {
                failures.Add("GitHub:AppId là bắt buộc khi GitHub:Mode = App.");
            }

            if (string.IsNullOrWhiteSpace(options.PrivateKeyPath))
            {
                failures.Add("GitHub:PrivateKeyPath là bắt buộc khi GitHub:Mode = App.");
            }

            if (string.IsNullOrWhiteSpace(options.WebhookSecret))
            {
                failures.Add("GitHub:WebhookSecret là bắt buộc khi GitHub:Mode = App.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
