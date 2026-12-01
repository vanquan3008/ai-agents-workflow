using DevAgent.Application.Abstractions.Security;
using DevAgent.Application.Features.Auth;
using DevAgent.Application.Options;
using DevAgent.Domain.Users;
using DevAgent.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DevAgent.Infrastructure.Persistence;

/// <summary>
/// The only seed: the first super admin from <c>Bootstrap:SuperAdmin</c> (secrets via environment variables).
/// Runs only while no super admin exists. The seeded password is temporary and must be changed on first sign-in.
/// No sample projects, repositories or users are created.
/// </summary>
public sealed partial class SuperAdminSeeder(
    DevAgentDbContext context,
    IPasswordHasher hasher,
    IOptions<BootstrapOptions> bootstrap,
    IOptions<AuthPolicyOptions> policy,
    TimeProvider clock,
    ILogger<SuperAdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(u => u.SystemRole == SystemRole.SuperAdmin, cancellationToken))
        {
            return;
        }

        var admin = bootstrap.Value.SuperAdmin;
        if (string.IsNullOrWhiteSpace(admin.Email) || string.IsNullOrWhiteSpace(admin.Password))
        {
            LogMissingBootstrap(logger);
            return;
        }

        var email = User.NormalizeEmail(admin.Email);
        var errors = PasswordPolicy.Validate(admin.Password, email, policy.Value);
        if (errors.Length > 0)
        {
            throw new InvalidOperationException($"Bootstrap:SuperAdmin:Password chưa đạt chính sách mật khẩu: {string.Join(" ", errors)}");
        }

        var now = clock.GetUtcNow();
        var existing = await context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (existing is not null)
        {
            // The account already exists: promote it instead of creating a duplicate email.
            existing.ChangeRole(SystemRole.SuperAdmin, now);
            existing.Activate(now);
        }
        else
        {
            var user = User.Create(email, admin.DisplayName, SystemRole.SuperAdmin, now);
            user.SetPassword(hasher.Hash(admin.Password), mustChange: true, now);
            context.Users.Add(user);
        }

        await context.SaveChangesAsync(cancellationToken);
        LogSeeded(logger, email);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded super admin {Email}; password change required on first sign-in")]
    private static partial void LogSeeded(ILogger logger, string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No super admin exists and Bootstrap:SuperAdmin:Email/Password is not configured; nobody can sign in to administer the system")]
    private static partial void LogMissingBootstrap(ILogger logger);
}
