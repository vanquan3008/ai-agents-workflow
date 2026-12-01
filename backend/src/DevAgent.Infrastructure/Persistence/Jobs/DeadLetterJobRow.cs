using System.ComponentModel.DataAnnotations.Schema;
using DevAgent.Application.Abstractions.Messaging;

namespace DevAgent.Infrastructure.Persistence.Jobs;

/// <summary>Raw SQL projection of a claimed dead letter; never leaves the persistence layer.</summary>
// Explicit column names keep raw SQL mapping independent of the naming convention.
internal sealed class DeadLetterJobRow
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

    [Column("last_error")]
    public string? LastError { get; init; }

    public DeadLetterJob ToContract() => new(Id, Type, Payload, Attempt, MaxAttempts, LastError);
}
