using System.Net.Http.Json;
using GTec.Procurix.Mobile.Models;

namespace GTec.Procurix.Mobile.Services;

public sealed class MobileApiClient : IMobileApiClient
{
    private readonly HttpClient _httpClient;

    public MobileApiClient(HttpClient httpClient, MobileApiOptions options)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
        _httpClient.Timeout = TimeSpan.FromSeconds(20);
    }

    public async Task<MobileHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync("api/mobile/health", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MobileHealthResponse>(cancellationToken: cancellationToken);
    }
}
