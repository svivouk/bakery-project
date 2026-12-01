using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Hosting;
public sealed class BearerTokenForwardingHandler(IHttpContextAccessor accessor, ServiceTokenProvider serviceTokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null)
        {
            if (accessor.HttpContext?.Request.Headers.Authorization.ToString() is { Length: > 0 } header
                && AuthenticationHeaderValue.TryParse(header, out var value))
            {
                request.Headers.Authorization = value;
            }
            else if (await serviceTokens.GetTokenAsync(cancellationToken) is { } token)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }
}

public static class BearerTokenForwardingExtensions
{
    public static TBuilder AddBearerTokenForwarding<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<ServiceTokenProvider>();
        builder.Services.AddTransient<BearerTokenForwardingHandler>();
        builder.Services.ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler<BearerTokenForwardingHandler>());
        builder.Services.AddHostedService<TokenWarmup>();
        return builder;
    }
}

internal sealed class TokenWarmup(ServiceTokenProvider tokens) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        for (var i = 0; i < 5 && !ct.IsCancellationRequested; i++)
        {
            if (await tokens.GetTokenAsync(ct) is not null) return;
            await Task.Delay(TimeSpan.FromSeconds(12), ct); 
        }
    }
}
