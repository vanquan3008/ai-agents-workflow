using DevAgent.Application.Abstractions.Messaging;

namespace DevAgent.Application.Features.Tasks;

/// <summary>Payload of a <see cref="JobTypes.ProcessTask"/> job.</summary>
public sealed record ProcessTaskPayload(Guid TaskId);
