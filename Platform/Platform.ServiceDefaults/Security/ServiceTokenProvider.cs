using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.Hosting;

public sealed class ServiceTokenProvider : IDisposable
{
    private readonly HttpClient _http;
    private readonly ILogger<ServiceTokenProvider> _logger;
    private readonly string? _authority;
    private readonly string? _tokenEndpoint;
    private readonly string? _clientId;
    private readonly string? _clientSecret;
    private readonly string _scope;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;
    private DateTimeOffset _retryAfter;

    public ServiceTokenProvider(IConfiguration configuration, IHostEnvironment environment,
        ILogger<ServiceTokenProvider> logger)
    {
        _logger = logger;
        _authority = (configuration["Keycloak:Authority"] ?? configuration["IdentityServer:Authority"])?.TrimEnd('/');
        _tokenEndpoint = configuration["ServiceAuth:TokenEndpoint"]
                         ?? (_authority is null ? null : $"{_authority}/protocol/openid-connect/token");
        _clientId = configuration["ServiceAuth:ClientId"];
        _clientSecret = configuration["ServiceAuth:ClientSecret"];
        _scope = configuration["ServiceAuth:Scope"] ?? "";

        var handler = new HttpClientHandler();
        if (environment.IsDevelopment()
            && Uri.TryCreate(_tokenEndpoint, UriKind.Absolute, out var uri) && uri.IsLoopback)
            handler.ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        _logger.LogInformation("ServiceTokenProvider endpoint = {Endpoint}", _tokenEndpoint);
    }

    public async ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_clientId) || string.IsNullOrWhiteSpace(_tokenEndpoint)) return null;
        if (_token is not null && DateTimeOffset.UtcNow < _expiresAt) return _token;
        if (DateTimeOffset.UtcNow < _retryAfter) return null;

        try
        {
            await _gate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _expiresAt) return _token;
            if (DateTimeOffset.UtcNow < _retryAfter) return null;

            var form = new List<KeyValuePair<string, string>>
            {
                new("grant_type", "client_credentials"),
                new("client_id", _clientId),
                new("client_secret", _clientSecret ?? "")
            };
            if (!string.IsNullOrWhiteSpace(_scope)) form.Add(new("scope", _scope));

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(8));

            using var response = await _http.PostAsync(_tokenEndpoint, new FormUrlEncodedContent(form), cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(cts.Token);
                throw new HttpRequestException(
                    $"Token request to {_tokenEndpoint} failed: {(int)response.StatusCode} {err}");
            }

            var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cts.Token)
                       ?? throw new InvalidOperationException("Empty token response.");

            _token = body.AccessToken;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(body.ExpiresIn - 60, 10));
            return _token;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidOperationException)
        {
            _retryAfter = DateTimeOffset.UtcNow.AddSeconds(10);
            _logger.LogWarning(ex, "Could not obtain service token; retrying after {RetryAfter:T}", _retryAfter);
            return null; 
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _gate.Dispose();
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}