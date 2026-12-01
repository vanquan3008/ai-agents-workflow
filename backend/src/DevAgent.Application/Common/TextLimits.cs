namespace DevAgent.Application.Common;

/// <summary>
/// Bounds informational text (errors, reasons) that comes from outside the use case, such as exception messages or
/// queue errors. Cutting it keeps a status change from failing only because the explanation is long.
/// </summary>
internal static class TextLimits
{
    public static string Truncate(string value, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 2);
        return value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength - 1), "…");
    }
}
