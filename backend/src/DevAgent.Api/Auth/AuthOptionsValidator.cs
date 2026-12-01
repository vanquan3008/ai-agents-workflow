using System.Text;
using Microsoft.Extensions.Options;

namespace DevAgent.Api.Auth;

internal sealed class AuthOptionsValidator(IHostEnvironment environment) : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Jwt.SigningKey) || Encoding.UTF8.GetByteCount(options.Jwt.SigningKey) < 32)
        {
            failures.Add("Auth:Jwt:SigningKey là bắt buộc và tối thiểu 32 byte (tạo: openssl rand -base64 48; cấp qua env Auth__Jwt__SigningKey).");
        }

        if (!options.RefreshCookie.Secure && !environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            failures.Add("Auth:RefreshCookie:Secure chỉ được tắt ở Development/Testing.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
