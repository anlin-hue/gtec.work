namespace GTec.Application.Pwa;

public interface IPwaUserUiPreferenceService
{
    Task<string?> GetValueAsync(string userId, string scope, string preferenceKey, CancellationToken cancellationToken = default);
    Task SetValueAsync(string userId, string scope, string preferenceKey, string valueType, string? preferenceValue, int schemaVersion = 1, CancellationToken cancellationToken = default);
}
