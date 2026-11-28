namespace Platform.AppHost;

public static class JwtSettingsExtensions
{
    public static IResourceBuilder<T> WithJwtSettings<T>(this IResourceBuilder<T> resource, IResourceBuilder<ParameterResource> secret)
        where T : IResourceWithEnvironment =>
        resource
            .WithEnvironment("Jwt__Issuer", "platform-auth")
            .WithEnvironment("Jwt__Audience", "platform-api")
            .WithEnvironment("Jwt__SecretKey", secret);
}
