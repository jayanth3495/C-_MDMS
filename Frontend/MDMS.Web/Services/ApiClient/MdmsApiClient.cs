using System.Text.Json;

namespace MDMS.Web.Services.ApiClient;

public sealed class MdmsApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<MdmsApiClient> _logger;

    public MdmsApiClient(IHttpClientFactory factory, ILogger<MdmsApiClient> logger)
    {
        _http = factory.CreateClient("MDMS.API");
        _logger = logger;
    }

    public async Task<JsonElement?> GetAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).",
                    path, (int)response.StatusCode, response.ReasonPhrase);
                return null;
            }

            var document = await JsonSerializer.DeserializeAsync<JsonElement>(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            return document.ValueKind == JsonValueKind.Undefined
                ? null
                : document;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.",
                path, _http.BaseAddress);
            return null;
        }
    }
}
