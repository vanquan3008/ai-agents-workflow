namespace DevAgent.Application.Abstractions.Messaging;

/// <summary>A job that ran out of attempts and is waiting for business-state reconciliation.</summary>
public sealed record DeadLetterJob(Guid Id, string Type, string PayloadJson, int Attempt, int MaxAttempts, string? LastError);
