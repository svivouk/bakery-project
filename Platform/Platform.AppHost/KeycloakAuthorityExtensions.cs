namespace Platform.AppHost;

public static class KeycloakAuthorityExtensions
{
    public static IResourceBuilder<T> WithKeycloakAuthority<T>(
        this IResourceBuilder<T> resource, string authority = "https://localhost:8080/realms/DevRealmDrivers")
        where T : IResourceWithEnvironment =>
        resource.WithEnvironment("Keycloak__Authority", authority);
}
