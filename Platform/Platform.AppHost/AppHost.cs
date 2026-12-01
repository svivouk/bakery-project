using Platform.AppHost;

var builder = DistributedApplication.CreateBuilder(args);
var jwtSecret = builder.AddParameter("jwt-secret", secret: true);

var keycloakAdmin = builder.AddParameter("keycloak-admin", "admin");
var keycloakPassword = builder.AddParameter("keycloak-admin-password", "admin", secret: true);

var keycloak = builder.AddKeycloak("keycloak", 8080, keycloakAdmin, keycloakPassword)
    .WithDataVolume();
var sqlPassword = builder.AddParameter("sql-password", secret: true);
var sql = builder.AddSqlServer("sql", sqlPassword).WithDataVolume();
var ordersDb = sql.AddDatabase("OrdersDb");
var catalogDb = sql.AddDatabase("CatalogDb");
var identityDb = sql.AddDatabase("IdentityDb");
var redis = builder.AddRedis("redis").WithDataVolume().WithRedisInsight();
var mongo = builder.AddMongoDB("mongo").WithDataVolume();
var reviewsDb = mongo.AddDatabase("ReviewsDb");
var rabbit = builder.AddRabbitMQ("messaging")
    .WithDataVolume()
    .WithManagementPlugin();
var paymentsApi = builder.AddProject<Projects.Payments_Api>("payments-api")
    .WithHttpHealthCheck("/health/ready")
    .WithKeycloakAuthority();

var orders = builder.AddProject<Projects.Orders_Api>("orders-api")
    .WithReference(ordersDb).WaitFor(ordersDb)
    .WithReference(redis).WaitFor(redis)
    .WithReference(keycloak).WaitFor(keycloak)
     .WithKeycloakAuthority( )
    .WithHttpHealthCheck("/health/ready");

var catalog = builder.AddProject<Projects.Catalog_API>("catalog-api")
    .WithReference(catalogDb).WaitFor(catalogDb)
    .WithReference(redis).WaitFor(redis)
    .WithReference(keycloak).WaitFor(keycloak)
     .WithKeycloakAuthority( )
    .WithHttpHealthCheck("/health/ready");

var reviews = builder.AddProject<Projects.Reviews_WebApi>("reviews-api")
    .WithReference(reviewsDb).WaitFor(reviewsDb)
    .WithReference(redis).WaitFor(redis)
    .WithReference(keycloak).WaitFor(keycloak)
     .WithKeycloakAuthority( )
    .WithHttpHealthCheck("/health/ready");

var identityServer = builder.AddProject<Projects.Auth_Api>("authentication-api")
    .WithReference(identityDb).WaitFor(identityDb)
    .WithReference(keycloak).WaitFor(keycloak)
     .WithKeycloakAuthority()
    .WithHttpHealthCheck("/health");

var aggregator = builder.AddProject<Projects.Platform_Aggregator>("aggregator")
    .WithReference(orders).WaitFor(orders)
    .WithReference(catalog).WaitFor(catalog)
    .WithReference(reviews)
    .WithEnvironment("ServiceAuth__ClientSecret", "aggregator_secret")
    .WithReference(redis).WaitFor(redis)
    .WithReference(keycloak).WaitFor(keycloak)
    .WithKeycloakAuthority()
    .WithHttpHealthCheck("/health/ready");

var gateway = builder.AddProject<Projects.Platform_ApiGateway>("api-gateway")
    .WithReference(identityServer).WaitFor(identityServer)
    .WithReference(orders)
    .WithReference(catalog)
    .WithReference(reviews)
    .WithReference(paymentsApi)
    .WithReference(aggregator).WaitFor(aggregator)
    .WithReference(keycloak).WaitFor(keycloak)
    .WithEnvironment("AuthService__Issuer", "platform-auth")
    .WithEnvironment("AuthService__Audience", "platform-api")
    .WithEnvironment("AuthService__Secret", jwtSecret)
    .WithKeycloakAuthority( )
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health/ready");

var identityServerDb = builder.AddSqlServer("identityserver-sql", sqlPassword)
    .WithDataVolume()
    .AddDatabase("IdentityServerDb");

var duende = builder.AddProject<Projects.Platform_IdentityServer>("identityserver")
    .WithReference(identityServerDb).WaitFor(identityServerDb)
    .WithHttpHealthCheck("/health");

catalog.WithReference(rabbit).WaitFor(rabbit);
orders.WithReference(rabbit).WaitFor(rabbit);
reviews.WithReference(rabbit).WaitFor(rabbit);
gateway.WithExternalHttpEndpoints();


builder.Build().Run();