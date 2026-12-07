using System.Text.Json;
using System.Net.Http.Json;

namespace MDMS.Web.Services.ApiClient;

public sealed class MdmsApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<MdmsApiClient> _logger;
    private readonly IHttpContextAccessor _contextAccessor;

    public MdmsApiClient(IHttpClientFactory factory, ILogger<MdmsApiClient> logger, IHttpContextAccessor contextAccessor)
    {
        _http = factory.CreateClient("MDMS.API");
        _logger = logger;
        _contextAccessor = contextAccessor;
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
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    ClearSessionToken();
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

    public async Task<TResponse?> PostJsonAsync<TResponse>(string path, object request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync(path, request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).",
                    path, (int)response.StatusCode, response.ReasonPhrase);
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    ClearSessionToken();
                return default;
            }

            return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.",
                path, _http.BaseAddress);
            return default;
        }
    }

    public Task<bool> PostStatusAsync(string path, object request, CancellationToken cancellationToken = default) =>
        SendStatusAsync(HttpMethod.Post, path, request, cancellationToken);

    public Task<bool> PutStatusAsync(string path, object request, CancellationToken cancellationToken = default) =>
        SendStatusAsync(HttpMethod.Put, path, request, cancellationToken);

    public Task<bool> PatchStatusAsync(string path, object request, CancellationToken cancellationToken = default) =>
        SendStatusAsync(HttpMethod.Patch, path, request, cancellationToken);

    public async Task<ApiWriteResult> WriteJsonAsync(HttpMethod method, string path, JsonElement request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var message = new HttpRequestMessage(method, path) { Content = JsonContent.Create(request) };
            using var response = await _http.SendAsync(message, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) ClearSessionToken();
            JsonElement? body = null;
            try { body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken); }
            catch (System.Text.Json.JsonException) { }
            var error = body is { ValueKind: JsonValueKind.Object } json &&
                (json.TryGetProperty("title", out var title) || json.TryGetProperty("error", out title)) && title.ValueKind == JsonValueKind.String
                ? title.GetString() : null;
            if (!response.IsSuccessStatusCode)
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).", path, (int)response.StatusCode, response.ReasonPhrase);
            return new ApiWriteResult(response.IsSuccessStatusCode, (int)response.StatusCode, error, body);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.", path, _http.BaseAddress);
            return new ApiWriteResult(false, 503, "The Backend API is unavailable.", null);
        }
    }

    public async Task<(byte[] Content, string ContentType)?> GetFileAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).", path, (int)response.StatusCode, response.ReasonPhrase);
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) ClearSessionToken();
                return null;
            }
            return (await response.Content.ReadAsByteArrayAsync(cancellationToken), response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.", path, _http.BaseAddress);
            return null;
        }
    }

    public async Task<JsonElement?> PostFileAsync(string path, IFormFile file, CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream();
            using var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(file.ContentType is "text/csv" or "application/vnd.ms-excel" ? file.ContentType : "text/csv");
            content.Add(fileContent, "File", Path.GetFileName(file.FileName));
            using var response = await _http.PostAsync(path, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).", path, (int)response.StatusCode, response.ReasonPhrase);
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) ClearSessionToken();
                return null;
            }
            return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.", path, _http.BaseAddress);
            return null;
        }
    }

    private async Task<bool> SendStatusAsync(HttpMethod method, string path, object request, CancellationToken cancellationToken)
    {
        try
        {
            using var message = new HttpRequestMessage(method, path) { Content = JsonContent.Create(request) };
            using var response = await _http.SendAsync(message, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) ClearSessionToken();
            if (!response.IsSuccessStatusCode)
                _logger.LogWarning("Backend API request to {ApiPath} returned HTTP {StatusCode} ({ReasonPhrase}).", path, (int)response.StatusCode, response.ReasonPhrase);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Could not complete the Backend API request to {ApiPath} at {ApiBaseAddress}.", path, _http.BaseAddress);
            return false;
        }
    }

    private void ClearSessionToken()
    {
        _contextAccessor.HttpContext?.Session.Remove("mdms_access_token");
    }
}

public sealed record ApiWriteResult(bool Succeeded, int StatusCode, string? Error, JsonElement? Body);
