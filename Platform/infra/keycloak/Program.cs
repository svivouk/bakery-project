using System.Collections.Generic;
using System.Linq;
using BakeryKeycloak;
using Pulumi;
using Keycloak = Pulumi.Keycloak;
using KcOpenId = Pulumi.Keycloak.OpenId;

return await Deployment.RunAsync(() =>
{
    var config = new Config();
    var url = config.Get("keycloakUrl") ?? "http://localhost:8080";
    var adminUser = config.Get("adminUser") ?? "admin";
    var adminPassword = config.RequireSecret("adminPassword");
    var realmName = config.Get("realmName") ?? "DevRealmDriverss";
    var postmanSecret = config.Get("postmanSecret") ?? "postman_secret";
    var aggregatorSecret = config.Get("aggregatorSecret") ?? "aggregator_secret";
    var swaggerRedirects = config.GetObject<string[]>("swaggerRedirectUris")
        ?? ["http://localhost:5001/swagger/oauth2-redirect.html",
            "http://localhost:5002/swagger/oauth2-redirect.html",
            "http://localhost:5003/swagger/oauth2-redirect.html"];

    var provider = new Keycloak.Provider("keycloak", new Keycloak.ProviderArgs
    {
        ClientId = "admin-cli",
        Username = adminUser,
        Password = adminPassword,
        Url = url,
        TlsInsecureSkipVerify = config.GetBoolean("tlsInsecureSkipVerify") ?? false
    });
    var options = new CustomResourceOptions { Provider = provider };

    var realm = new Keycloak.Realm("realm", new Keycloak.RealmArgs
    {
        RealmName = realmName,
        Enabled = true,
        DisplayName = "Bakery",
        RegistrationAllowed = true,
        ResetPasswordAllowed = true,
        RememberMe = true,
        LoginWithEmailAllowed = true,
        VerifyEmail = false,
        LoginTheme = "keycloak",
        AccountTheme = "keycloak.v3",
        AdminTheme = "keycloak.v2",
        EmailTheme = "keycloak",
        SslRequired = "external",
        AccessTokenLifespan = "15m",
        SsoSessionIdleTimeout = "30m",
        PasswordPolicy = "length(8)"
    }, options);
    var context = new KeycloakContext(realm.Id, options);

    var servers = new[]
    {
        new ServerDef("orders-api", "orders",
            ["read", "create", "update", "delete", "approve"],
            new Dictionary<string, string[]>
            {
                ["manager"] = ["read", "update", "approve"],
                ["user"] = ["read", "create"]
            }),
        new ServerDef("products-api", "products",
            ["read", "create", "update", "delete", "publish"],
            new Dictionary<string, string[]>
            {
                ["manager"] = ["read", "update", "publish"],
                ["user"] = ["read"],
                ["guest"] = ["read"]
            }),
        new ServerDef("payments-api", "payments",
            ["read", "process", "refund"],
            new Dictionary<string, string[]>())      // лише admin
    };

    var matrix = servers.ToDictionary(
        s => s.ClientId,
        s => new Dictionary<string, string[]>(s.RoleActions) { ["admin"] = s.Actions });

    var apiClients = new Dictionary<string, KcOpenId.Client>();
    var scopesByServer = new Dictionary<string, Dictionary<string, KcOpenId.ClientAuthorizationScope>>();
    var resourcesByServer = new Dictionary<string, KcOpenId.ClientAuthorizationResource>();
    var permissionRoles = new Dictionary<string, Keycloak.Role>();     

    foreach (var server in servers)
    {

        var client = new KcOpenId.Client(server.ClientId, new KcOpenId.ClientArgs
        {
            RealmId = realm.Id,
            ClientId = server.ClientId,
            Name = server.ClientId,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            ServiceAccountsEnabled = true,
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            Authorization = new KcOpenId.Inputs.ClientAuthorizationArgs
            {
                PolicyEnforcementMode = "ENFORCING",
                DecisionStrategy = "UNANIMOUS"
            }
        }, options);
        apiClients[server.ClientId] = client;

        var scopes = server.Actions.ToDictionary(
            action => action,
            action => new KcOpenId.ClientAuthorizationScope($"{server.ClientId}-scope-{action}", new KcOpenId.ClientAuthorizationScopeArgs
            {
                RealmId = realm.Id,
                ResourceServerId = client.ResourceServerId,
                Name = $"{server.Resource}:{action}",
                DisplayName = $"{server.Resource}: {action}"
            }, options));
        scopesByServer[server.ClientId] = scopes;

        resourcesByServer[server.ClientId] = new KcOpenId.ClientAuthorizationResource($"{server.ClientId}-resource",
            new KcOpenId.ClientAuthorizationResourceArgs
            {
                RealmId = realm.Id,
                ResourceServerId = client.ResourceServerId,
                Name = server.ClientId,
                DisplayName = server.ClientId,
                Type = $"urn:DevRealmDriverss:resources:{server.Resource}",
                Scopes = server.Actions.Select(action => scopes[action].Name).ToArray()
            }, options);

        // Client-ролі = permissions у токені (orders:read, ...). Realm-ролі стають composite над ними.
        foreach (var action in server.Actions)
        {
            permissionRoles[$"{server.Resource}:{action}"] = new Keycloak.Role($"{server.ClientId}-role-{action}", new Keycloak.RoleArgs
            {
                RealmId = realm.Id,
                ClientId = client.Id,
                Name = $"{server.Resource}:{action}",
                Description = $"Permission {server.Resource}:{action}"
            }, options);
        }

        new Keycloak.Role($"{server.ClientId}-role-full", new Keycloak.RoleArgs
        {
            RealmId = realm.Id,
            ClientId = client.Id,
            Name = "full",
            Description = $"Composite: усі permissions {server.Resource}",
            CompositeRoles = server.Actions.Select(action => permissionRoles[$"{server.Resource}:{action}"].Id).ToArray()
        }, options);
    }

    var roleDescriptions = new Dictionary<string, string>
    {
        ["admin"] = "Повний доступ до всіх API, включно з платежами",
        ["manager"] = "Керування замовленнями й каталогом",
        ["user"] = "Звичайний клієнт: свої замовлення, перегляд каталогу",
        ["guest"] = "Гість: лише перегляд каталогу"
    };
    var roles = roleDescriptions.ToDictionary(
        pair => pair.Key,
        pair => new Keycloak.Role($"role-{pair.Key}", new Keycloak.RoleArgs
        {
            RealmId = realm.Id,
            Name = pair.Key,
            Description = pair.Value,
            CompositeRoles = servers
                .SelectMany(s => matrix[s.ClientId].TryGetValue(pair.Key, out var actions)
                    ? actions.Select(action => permissionRoles[$"{s.Resource}:{action}"].Id)
                    : Enumerable.Empty<Output<string>>())
                .ToArray()
        }, options));

    // ======================================================================== Role Policies і Scope Permissions (Authorization Services)
    foreach (var server in servers)
    {
        foreach (var (roleName, actions) in matrix[server.ClientId])
        {
            var policy = new KcOpenId.ClientRolePolicy($"{server.ClientId}-policy-{roleName}", new KcOpenId.ClientRolePolicyArgs
            {
                RealmId = realm.Id,
                ResourceServerId = apiClients[server.ClientId].ResourceServerId,
                Name = $"role-{roleName}",
                Type = "role",
                Logic = "POSITIVE",
                DecisionStrategy = "UNANIMOUS",
                Roles = new[] { new KcOpenId.Inputs.ClientRolePolicyRoleArgs { Id = roles[roleName].Id, Required = true } }
            }, options);

            new KcOpenId.ClientAuthorizationPermission($"{server.ClientId}-permission-{roleName}", new KcOpenId.ClientAuthorizationPermissionArgs
            {
                RealmId = realm.Id,
                ResourceServerId = apiClients[server.ClientId].ResourceServerId,
                Name = $"{server.Resource}-{roleName}",
                Type = "scope",
                DecisionStrategy = "UNANIMOUS",
                Policies = new[] { policy.Id },
                Resources = new[] { resourcesByServer[server.ClientId].Id },
                Scopes = actions.Select(action => scopesByServer[server.ClientId][action].Id).ToArray()
            }, options);
        }
    }

    var permissionsScope = new KcOpenId.ClientScope("scope-permissions", new KcOpenId.ClientScopeArgs
    {
        RealmId = realm.Id,
        Name = "permissions",
        Description = "Permissions користувача на кожному Resource Server",
        IncludeInTokenScope = false
    }, options);

    foreach (var server in servers)
    {
        new KcOpenId.UserClientRoleProtocolMapper($"permissions-mapper-{server.ClientId}", new KcOpenId.UserClientRoleProtocolMapperArgs
        {
            RealmId = realm.Id,
            ClientScopeId = permissionsScope.Id,
            Name = $"permissions-{server.ClientId}",
            ClaimName = $"permissions.{server.ClientId}",
            ClaimValueType = "String",
            Multivalued = true,
            ClientIdForRoleMappings = server.ClientId,
            AddToAccessToken = true,
            AddToIdToken = false,
            AddToUserinfo = false
        }, options);
    }

    var factory = new ClientFactory(context);
    var allAudiences = servers.Select(s => s.ClientId).ToArray();

    var postman = factory
        .AuthorizationCode("postman", "Postman", ["https://oauth.pstmn.io/v1/callback"], isPublic: false, secret: postmanSecret)
        .WithDefaultScopes(context, "permissions")
        .WithOptionalScopes(context, "offline_access")
        .WithAudiences(context, allAudiences);

    var swagger = factory
        .AuthorizationCode("swagger", "Swagger UI", swaggerRedirects, isPublic: true)
        .WithDefaultScopes(context, "permissions")
        .WithAudiences(context, allAudiences);

    var aggregator = factory
        .ClientCredentials("aggregator-service", "Aggregator Service", aggregatorSecret)
        .WithDefaultScopes(context, "permissions")
        .WithAudiences(context, "orders-api", "products-api");

    foreach (var apiName in new[] { "orders-api", "products-api" })
    {
        var resource = servers.Single(s => s.ClientId == apiName).Resource;
        new KcOpenId.ClientServiceAccountRole($"aggregator-{apiName}-read", new KcOpenId.ClientServiceAccountRoleArgs
        {
            RealmId = realm.Id,
            ServiceAccountUserId = aggregator.ServiceAccountUserId,
            ClientId = apiClients[apiName].Id,
            Role = permissionRoles[$"{resource}:read"].Name
        }, options);
    }

    var users = new[]
    {
        new UserDef("admin", "Admin123!", "admin"),
        new UserDef("manager", "Manager123!", "manager"),
        new UserDef("alice", "Alice123!", "user"),
        new UserDef("guest", "Guest123!", "guest")
    };
    foreach (var def in users)
    {
        var user = new Keycloak.User($"user-{def.Username}", new Keycloak.UserArgs
        {
            RealmId = realm.Id,
            Username = def.Username,
            Email = $"{def.Username}@bakery.com",
            EmailVerified = true,                     
            Enabled = true,
            FirstName = def.Username,
            LastName = "Bakery",
            InitialPassword = new Keycloak.Inputs.UserInitialPasswordArgs
            {
                Value = def.Password,
                Temporary = true                       
            }
        }, options);

        new Keycloak.UserRoles($"user-{def.Username}-roles", new Keycloak.UserRolesArgs
        {
            RealmId = realm.Id,
            UserId = user.Id,
            RoleIds = new[] { roles[def.Role].Id }
        }, options);
    }

    return new Dictionary<string, object?>
    {
        ["realm"] = realm.RealmName,
        ["issuer"] = Output.Format($"{url}/realms/{realm.RealmName}"),
        ["resourceServers"] = servers.Select(s => s.ClientId).ToArray(),
        ["clients"] = new[] { "postman", "swagger", "aggregator-service" },
        ["roles"] = roleDescriptions.Keys.ToArray()
    };
});

internal sealed record ServerDef(string ClientId, string Resource, string[] Actions, Dictionary<string, string[]> RoleActions);

internal sealed record UserDef(string Username, string Password, string Role);
