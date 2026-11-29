namespace DevAgent.Infrastructure.Options;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>Secret base64 AES-256 key (32 bytes) used to encrypt stored credentials.</summary>
    public string? EncryptionKey { get; set; }
}
