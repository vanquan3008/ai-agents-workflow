using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Options;

/// <summary>
/// Cross-field and environment-specific rules, run at startup (ValidateOnStart) so a misconfiguration stops the
/// process immediately instead of failing mid-task.
/// </summary>
internal sealed class AiOptionsValidator(IHostEnvironment environment) : IValidateOptions<AiOptions>
{
    public ValidateOptionsResult Validate(string? name, AiOptions options)
    {
        var failures = new List<string>();
        if (options.Provider == AiProvider.Anthropic && string.IsNullOrWhiteSpace(options.Anthropic.ApiKey))
        {
            failures.Add("Ai:Anthropic:ApiKey là bắt buộc khi Ai:Provider = Anthropic (cấp qua env Ai__Anthropic__ApiKey).");
        }

        if (options.Provider == AiProvider.Fake && environment.IsProduction())
        {
            failures.Add("Ai:Provider = Fake không được phép ở Production.");
        }

        foreach (var model in options.Models.Values.Append(options.DefaultModel).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (options.Provider != AiProvider.Fake && !options.Pricing.ContainsKey(model))
            {
                failures.Add($"Thiếu Ai:Pricing cho model '{model}' — cần để ước tính chi phí và chặn theo ngân sách.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
