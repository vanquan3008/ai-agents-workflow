namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Shared rules for <c>jobs.last_error</c> so every writer formats and bounds it the same way.</summary>
internal static class JobErrorText
{
    /// <summary>Column length of <c>jobs.last_error</c>; writes beyond it fail in PostgreSQL.</summary>
    public const int MaxLength = 8000;

    /// <summary>Separates successive errors appended to the same job.</summary>
    public const string Separator = " | ";

    public static string Truncate(string value, int maxLength) =>
        value.Length > maxLength ? value[..maxLength] : value;
}
