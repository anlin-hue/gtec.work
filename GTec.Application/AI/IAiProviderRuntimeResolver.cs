namespace GTec.Application.AI;
[Flags]
public enum AiCapability { Chat = 0, Vision = 1, Structured = 2, WebSearch = 4 }
public sealed record AiProviderAvailability(bool Available, string Reason, string ApiKeySource);
public interface IAiProviderRuntimeResolver
{
    Task EnsureDefaultsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AiProviderConfig>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AiProviderConfig>> GetEnabledAsync(CancellationToken ct = default);
    Task<AiProviderConfig?> GetDefaultAsync(CancellationToken ct = default);
    Task<AiProviderConfig?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<IReadOnlyList<AiProviderConfig>> GetVisionProvidersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AiProviderConfig>> GetStructuredProvidersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AiProviderConfig>> GetWebSearchProvidersAsync(CancellationToken ct = default);
    string? ResolveApiKey(AiProviderConfig provider);
    bool IsApiKeyConfigured(AiProviderConfig provider);
    AiProviderAvailability GetAvailabilityStatus(AiProviderConfig? provider, AiCapability capability = AiCapability.Chat);
}
