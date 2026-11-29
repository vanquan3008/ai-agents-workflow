using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class DepartmentRevisionCacheOptions
{
    public const string SectionName = "Departments:RevisionCache";

    [Range(1, 100_000)]
    public int MaxEntries { get; set; } = 1024;

    [Range(1, 1440)]
    public int SlidingExpirationMinutes { get; set; } = 30;
}
