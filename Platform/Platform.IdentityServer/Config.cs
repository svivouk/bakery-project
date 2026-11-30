using Duende.IdentityServer;
using Duende.IdentityServer.Models;

namespace IdentityServer;

public static class Config
{
    public static IEnumerable<IdentityResource> IdentityResources =>
    [
        new IdentityResources.OpenId(),
        new IdentityResources.Profile()
    ];

    public static IEnumerable<ApiScope> ApiScopes =>
    [
        new("orders_api", "Orders API (повний доступ)"),
        new("products_api", "Products API (повний доступ)"),
        new("orders.read", "Перегляд замовлень") { Description = "Читання замовлень та їх статусів." },
        new("orders.write", "Оформлення й зміна замовлень") { Description = "Створення замовлень та зміна їх статусу.", Emphasize = true },
        new("products.read", "Перегляд каталогу") { Description = "Читання товарів, цін і залишків." },
        new("products.write", "Керування каталогом") { Description = "Створення й зміна товарів, цін та залишків.", Emphasize = true },
        new("reviews_api", "Reviews API (повний доступ)"),
        new("reviews.read", "Перегляд відгуків") { Description = "Читання відгуків і рейтингів." },
        new("reviews.write", "Керування відгуками") { Description = "Створення й зміна відгуків.", Emphasize = true }
    ];

    public static IEnumerable<ApiResource> ApiResources =>
    [
        new ApiResource("orders_api", "Orders API")
        {
            Scopes = { "orders_api", "orders.read", "orders.write" },
            UserClaims = { "role", "name", "email" }
        },
        new ApiResource("products_api", "Products API")
        {
            Scopes = { "products_api", "products.read", "products.write" },
            UserClaims = { "role", "name", "email" }
        },
        new ApiResource("reviews_api", "Reviews API")
        {
            Scopes = { "reviews_api", "reviews.read", "reviews.write" },
            UserClaims = { "role", "name", "email" }
        }
    ];

    public static IEnumerable<Client> Clients(IConfiguration configuration)
    {
        var swaggerRedirects = configuration.GetSection("Clients:Swagger:RedirectUris").Get<string[]>() is { Length: > 0 } configured
            ? configured
            : ["https://localhost:5001/swagger/oauth2-redirect.html"];

        var swaggerOrigins = swaggerRedirects
            .Select(uri => new Uri(uri).GetLeftPart(UriPartial.Authority))
            .Distinct()
            .ToArray();

        return
        [
            new Client
            {
                ClientId = "postman",
                ClientName = "Postman",
                AllowedGrantTypes = GrantTypes.Code,
                ClientSecrets = { new Secret((configuration["Clients:Postman:Secret"] ?? "secret").Sha256()) },
                RedirectUris = { "https://oauth.pstmn.io/v1/callback" },
                AllowedScopes =
                {
                    IdentityServerConstants.StandardScopes.OpenId,
                    IdentityServerConstants.StandardScopes.Profile,
                    "orders_api", "products_api", "reviews_api",
                    "orders.read", "orders.write", "products.read", "products.write", "reviews.read", "reviews.write"
                },
                AllowOfflineAccess = true,          
                RequireConsent = true              
            },

            new Client
            {
                ClientId = "aggregator_service",
                ClientName = "Aggregator Service",
                AllowedGrantTypes = GrantTypes.ClientCredentials,
                ClientSecrets = { new Secret((configuration["Clients:Aggregator:Secret"] ?? "aggregator_secret").Sha256()) },
                AllowedScopes = { "orders_api", "products_api", "reviews_api", "orders.read", "products.read", "reviews.read" }
            },

            new Client
            {
                ClientId = "swagger",
                ClientName = "Swagger UI",
                AllowedGrantTypes = GrantTypes.Code,
                RequirePkce = true,
                RequireClientSecret = false,
                RedirectUris = swaggerRedirects,
                AllowedCorsOrigins = swaggerOrigins,
                AllowedScopes =
                {
                    IdentityServerConstants.StandardScopes.OpenId,
                    IdentityServerConstants.StandardScopes.Profile,
                    "orders_api", "products_api", "orders.read", "orders.write", "products.read"
                },
                RequireConsent = true
            }
        ];
    }
}
