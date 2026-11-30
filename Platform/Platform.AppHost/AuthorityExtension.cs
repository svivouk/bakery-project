using System;
using System.Collections.Generic;
using System.Text;

namespace Platform.AppHost
{
    public static class AuthorityExtension
    {
        public static IResourceBuilder<T> WithAuthority<T>(this IResourceBuilder<T> resource, string authority = "https://localhost:5443")
            where T : IResourceWithEnvironment =>
            resource.WithEnvironment("IdentityServer__Authority", authority);
    }
}
