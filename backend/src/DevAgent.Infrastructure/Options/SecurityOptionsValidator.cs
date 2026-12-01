using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Options;

internal sealed class SecurityOptionsValidator(IHostEnvironment environment) : IValidateOptions<SecurityOptions>
{
    public ValidateOptionsResult Validate(string? name, SecurityOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.EncryptionKey))
        {
            return environment.IsProduction()
                ? ValidateOptionsResult.Fail("Security:EncryptionKey là bắt buộc ở Production.")
                : ValidateOptionsResult.Success;
        }

        try
        {
            return Convert.FromBase64String(options.EncryptionKey).Length == 32
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail("Security:EncryptionKey phải là 32 byte mã hóa base64.");
        }
        catch (FormatException)
        {
            return ValidateOptionsResult.Fail("Security:EncryptionKey không phải base64 hợp lệ.");
        }
    }
}
