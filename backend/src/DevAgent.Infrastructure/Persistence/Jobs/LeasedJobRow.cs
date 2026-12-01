using System.ComponentModel.DataAnnotations.Schema;
using DevAgent.Application.Abstractions.Messaging;

namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Raw SQL projection of a leased job; never leaves the persistence layer.</summary>
// Explicit column names keep raw SQL mapping independent of the naming convention.
internal sealed class LeasedJobRow
{
    [Column("id")]
    public Guid Id { get; init; }

    [Column("type")]
    public string Type { get; init; } = string.Empty;

    [Column("payload")]
    public string Payload { get; init; } = string.Empty;

    [Column("attempt")]
    public int Attempt { get; init; }

    [Column("max_attempts")]
    public int MaxAttempts { get; init; }

    [Column("leased_until")]
    public DateTimeOffset LeasedUntil { get; init; }

    public LeasedJob ToContract() => new(Id, Type, Payload, Attempt, MaxAttempts, LeasedUntil);
}
