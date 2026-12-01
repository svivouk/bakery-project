using Microsoft.Extensions.Hosting;
using Yarp.ReverseProxy.Transforms;

namespace ApiGateway;

public static class GatewayTransforms
{
    public static IReverseProxyBuilder AddIdentityHeaders(this IReverseProxyBuilder proxy) =>
        proxy.AddTransforms(context => context.AddRequestTransform(transform =>
        {
            var headers = transform.ProxyRequest.Headers;
            headers.Remove("X-User-Id");
            headers.Remove("X-Client-Id");

            var user = transform.HttpContext.User;
            if (user.Identity?.IsAuthenticated == true)
            {
                if (!user.IsServiceAccount() && user.GetSubject() is { } userId)
                    headers.TryAddWithoutValidation("X-User-Id", userId);

                if (user.GetAuthorizedParty() is { } clientId)
                    headers.TryAddWithoutValidation("X-Client-Id", clientId);
            }

            return ValueTask.CompletedTask;
        }));
}
