using Pulumi;
using System.Linq;
using KcOpenId = Pulumi.Keycloak.OpenId;

namespace BakeryKeycloak;

public sealed record KeycloakContext(Input<string> RealmId, CustomResourceOptions Options);
public sealed class ClientFactory(KeycloakContext context)
{
    public KcOpenId.Client AuthorizationCode(
        string clientId, string name, string[] redirectUris, bool isPublic, string? secret = null)
    {
        var args = new KcOpenId.ClientArgs
        {
            RealmId = context.RealmId,
            ClientId = clientId,
            Name = name,
            Enabled = true,
            AccessType = isPublic ? "PUBLIC" : "CONFIDENTIAL",
            StandardFlowEnabled = true,
            ImplicitFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = false,
            PkceCodeChallengeMethod = "S256",           
            ValidRedirectUris = redirectUris,
            WebOrigins = new[] { "+" }                  
        };
        if (!isPublic && secret is not null) args.ClientSecret = secret;

        return new KcOpenId.Client(clientId, args, context.Options);
    }

    /// <summary>Client Credentials Flow: сервіс без користувача, токен видається service account клієнта.</summary>
    public KcOpenId.Client ClientCredentials(string clientId, string name, string secret) =>
        new(clientId, new KcOpenId.ClientArgs
        {
            RealmId = context.RealmId,
            ClientId = clientId,
            Name = name,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            ClientSecret = secret,
            ServiceAccountsEnabled = true,
            StandardFlowEnabled = false,
            ImplicitFlowEnabled = false,
            DirectAccessGrantsEnabled = false
        }, context.Options);
}

public static class ClientExtensions
{
    public static readonly string[] StandardScopes = ["profile", "email", "roles", "web-origins", "acr", "basic"];

    public static KcOpenId.Client WithDefaultScopes(this KcOpenId.Client client, KeycloakContext context, params string[] extraScopes)
    {
        new KcOpenId.ClientDefaultScopes($"{client.GetResourceName()}-default-scopes", new KcOpenId.ClientDefaultScopesArgs
        {
            RealmId = context.RealmId,
            ClientId = client.Id,
            DefaultScopes = StandardScopes.Concat(extraScopes).ToArray()
        }, context.Options);
        return client;
    }

    /// <summary>Optional scopes: клієнт отримує їх лише якщо запросить (offline_access дає refresh token).</summary>
    public static KcOpenId.Client WithOptionalScopes(this KcOpenId.Client client, KeycloakContext context, params string[] scopes)
    {
        new KcOpenId.ClientOptionalScopes($"{client.GetResourceName()}-optional-scopes", new KcOpenId.ClientOptionalScopesArgs
        {
            RealmId = context.RealmId,
            ClientId = client.Id,
            OptionalScopes = scopes
        }, context.Options);
        return client;
    }
    public static KcOpenId.Client WithAudiences(this KcOpenId.Client client, KeycloakContext context, params string[] audiences)
    {
        foreach (var audience in audiences)
        {
            new KcOpenId.AudienceProtocolMapper($"{client.GetResourceName()}-aud-{audience}", new KcOpenId.AudienceProtocolMapperArgs
            {
                RealmId = context.RealmId,
                ClientId = client.Id,
                Name = $"audience-{audience}",
                IncludedClientAudience = audience,
                AddToAccessToken = true,
                AddToIdToken = false
            }, context.Options);
        }
        return client;
    }
}
