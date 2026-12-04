namespace GTec.Procurix.Mobile.Services;

public interface INativeBridgeService
{
    Task<object?> InvokeAsync(string action, string? payloadJson, CancellationToken cancellationToken = default);
}
