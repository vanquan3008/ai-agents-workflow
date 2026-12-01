using DevAgent.Application.Common;
using DevAgent.Application.Features.Admin;
using DevAgent.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Queries;

internal sealed class UserQueries(DevAgentDbContext context) : IUserQueries
{
    public async Task<PagedResult<UserAdminDto>> ListAsync(string? search, PageRequest page, CancellationToken cancellationToken)
    {
        var query = context.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var escaped = search.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            query = query.Where(u => EF.Functions.ILike(u.Email, pattern, "\\") || EF.Functions.ILike(u.DisplayName, pattern, "\\"));
        }

        var total = await query.LongCountAsync(cancellationToken);
        var items = await Project(query.OrderBy(u => u.Email).Skip(page.Skip).Take(page.PageSize)).ToListAsync(cancellationToken);
        return new PagedResult<UserAdminDto>(items.Select(Map).ToArray(), page.Page, page.PageSize, total);
    }

    public async Task<UserAdminDto?> GetAsync(UserId userId, CancellationToken cancellationToken)
    {
        var row = await Project(context.Users.AsNoTracking().Where(u => u.Id == userId)).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : Map(row);
    }

    private IQueryable<UserRow> Project(IQueryable<Domain.Users.User> source) => source.Select(u => new UserRow(
        u.Id,
        u.Email,
        u.DisplayName,
        u.SystemRole,
        u.IsActive,
        u.MustChangePassword,
        u.LockoutEndsAt,
        u.LastLoginAt,
        context.Projects.Count(p => p.Members.Any(m => m.UserId == u.Id)),
        u.CreatedAt));

    private static UserAdminDto Map(UserRow r) => new(
        r.Id.Value,
        r.Email,
        r.DisplayName,
        ApiNames.ToApi(r.Role),
        r.IsActive,
        r.MustChangePassword,
        r.LockedUntil is { } until && until > DateTimeOffset.UtcNow ? until : null,
        r.LastLoginAt,
        r.ProjectCount,
        r.CreatedAt);

    private sealed record UserRow(
        UserId Id,
        string Email,
        string DisplayName,
        Domain.Users.SystemRole Role,
        bool IsActive,
        bool MustChangePassword,
        DateTimeOffset? LockedUntil,
        DateTimeOffset? LastLoginAt,
        int ProjectCount,
        DateTimeOffset CreatedAt);
}
