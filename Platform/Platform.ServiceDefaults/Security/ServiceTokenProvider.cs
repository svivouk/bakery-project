using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.Hosting;

public sealed class ServiceTokenProvider : IDisposable
{
    private readonly HttpClient _http;
    private readonly string? _authority;
    private readonly string? _clientId;
    private readonly string? _clientSecret;
    private readonly string _scope;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;

    public ServiceTokenProvider(IConfiguration configuration, IHostEnvironment environment)
    {
        _authority = configuration["IdentityServer:Authority"]?.TrimEnd('/');
        _clientId = configuration["ServiceAuth:ClientId"];
        _clientSecret = configuration["ServiceAuth:ClientSecret"];
        _scope = configuration["ServiceAuth:Scope"] ?? "";

        var handler = new HttpClientHandler();
        if (environment.IsDevelopment() && Uri.TryCreate(_authority, UriKind.Absolute, out var uri) && uri.IsLoopback)
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_clientId) || string.IsNullOrWhiteSpace(_authority)) return null;
        if (_token is not null && DateTimeOffset.UtcNow < _expiresAt) return _token;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _expiresAt) return _token;

            using var response = await _http.PostAsync($"{_authority}/connect/token", new FormUrlEncodedContent(
            [
                new("grant_type", "client_credentials"),
                new("client_id", _clientId),
                new("client_secret", _clientSecret ?? ""),
                new("scope", _scope)
            ]), cancellationToken);

            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                       ?? throw new InvalidOperationException("Порожня відповідь /connect/token.");

            _token = body.AccessToken;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(body.ExpiresIn - 60, 10));   
            return _token;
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
