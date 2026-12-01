using DevAgent.Application.Common;
using DevAgent.Application.Features.Projects;
using DevAgent.Domain.Common;
using DevAgent.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace DevAgent.Infrastructure.Persistence.Queries;

/// <summary>Read side (CQRS-lite): no-tracking queries projected straight into DTOs.</summary>
internal sealed class ProjectQueries(DevAgentDbContext context) : IProjectQueries
{
    public Task<IReadOnlyList<ProjectDto>> ListForUserAsync(UserId userId, CancellationToken cancellationToken) =>
        ProjectRowsAsync(context.Projects.AsNoTracking().Where(p => p.Members.Any(m => m.UserId == userId)), userId, cancellationToken);

    public Task<IReadOnlyList<ProjectDto>> ListAllAsync(UserId viewer, CancellationToken cancellationToken) =>
        ProjectRowsAsync(context.Projects.AsNoTracking(), viewer, cancellationToken);

    public async Task<ProjectDto?> GetAsync(ProjectId projectId, UserId viewer, CancellationToken cancellationToken) =>
        (await ProjectRowsAsync(context.Projects.AsNoTracking().Where(p => p.Id == projectId), viewer, cancellationToken)).SingleOrDefault();

    public async Task<IReadOnlyList<ProjectId>> ListAllProjectIdsAsync(CancellationToken cancellationToken) =>
        await context.Projects.AsNoTracking().Select(p => p.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProjectMemberDto>> ListMembersAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        var rows = await context.Projects.AsNoTracking()
            .Where(p => p.Id == projectId)
            .SelectMany(p => p.Members)
            .Join(context.Users, m => m.UserId, u => u.Id, (m, u) => new { m.UserId, u.DisplayName, u.Email, m.Role, m.AddedAt })
            .OrderBy(r => r.DisplayName)
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ProjectMemberDto(r.UserId.Value, r.DisplayName, r.Email, ApiNames.ToApi(r.Role), r.AddedAt)).ToArray();
    }

    public async Task<IReadOnlyList<ProjectId>> ListProjectIdsWithPermissionAsync(
        UserId userId,
        ProjectPermission permission,
        CancellationToken cancellationToken)
    {
        var roles = Enum.GetValues<ProjectRole>().Where(r => ProjectRolePermissions.Grants(r, permission)).ToArray();
        return await context.Projects.AsNoTracking()
            .Where(p => p.Members.Any(m => m.UserId == userId && roles.Contains(m.Role)))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RepositoryDto>> ListRepositoriesAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        var repositories = await context.Repositories.AsNoTracking()
            .Where(r => r.ProjectId == projectId)
            .OrderBy(r => r.Owner).ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);
        return repositories.Select(RepositoryDto.From).ToArray();
    }

    private async Task<IReadOnlyList<ProjectDto>> ProjectRowsAsync(IQueryable<Domain.Projects.Project> source, UserId viewer, CancellationToken cancellationToken)
    {
        var rows = await source
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Slug,
                p.CreatedAt,
                Role = p.Members.Where(m => m.UserId == viewer).Select(m => (ProjectRole?)m.Role).FirstOrDefault(),
                MemberCount = p.Members.Count,
                RepositoryCount = context.Repositories.Count(r => r.ProjectId == p.Id),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ProjectDto(
            r.Id.Value,
            r.Name,
            r.Slug,
            r.Role is { } role ? ApiNames.ToApi(role) : "SUPER_ADMIN",
            r.MemberCount,
            r.RepositoryCount,
            r.CreatedAt)).ToArray();
    }
}
