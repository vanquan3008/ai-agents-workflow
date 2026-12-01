using System.ComponentModel.DataAnnotations;

namespace DevAgent.Infrastructure.Options;

public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    [Required]
    public string ServiceName { get; set; } = string.Empty;

    [Required]
    public string ServiceNamespace { get; set; } = "devagent";

    /// <summary>OTLP endpoint (e.g. http://otel-collector:4317). Empty disables trace/metric export.</summary>
    public string? OtlpEndpoint { get; set; }

    [RegularExpression("^(grpc|http/protobuf)$")]
    public string OtlpProtocol { get; set; } = "grpc";

    /// <summary>json: one machine-readable line per event (default); text: human-friendly for development.</summary>
    [RegularExpression("^(json|text)$")]
    public string ConsoleFormat { get; set; } = "json";
}
