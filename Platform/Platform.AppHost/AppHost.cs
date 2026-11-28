using Platform.AppHost;

var builder = DistributedApplication.CreateBuilder(args);
var jwtSecret = builder.AddParameter("jwt-secret", secret: true);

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

var orders = builder.AddProject<Projects.Orders_Api>("orders-api")
    .WithReference(ordersDb).WaitFor(ordersDb)
    .WithReference(redis).WaitFor(redis)
    .WithJwtSettings(jwtSecret)
    .WithHttpHealthCheck("/health/ready");

var catalog = builder.AddProject<Projects.Catalog_API>("catalog-api")
    .WithReference(catalogDb).WaitFor(catalogDb)
    .WithReference(redis).WaitFor(redis)
    .WithJwtSettings(jwtSecret)
    .WithHttpHealthCheck("/health/ready");

var reviews = builder.AddProject<Projects.Reviews_WebApi>("reviews-api")
    .WithReference(reviewsDb).WaitFor(reviewsDb)
    .WithReference(redis).WaitFor(redis)
    .WithJwtSettings(jwtSecret)
    .WithHttpHealthCheck("/health/ready");

var identityServer = builder.AddProject<Projects.Platform_IdentityServer>("identity-server")
    .WithReference(identityDb).WaitFor(identityDb)
    .WithJwtSettings(jwtSecret)
    .WithHttpHealthCheck("/health");

var aggregator = builder.AddProject<Projects.Platform_Aggregator>("aggregator")
    .WithReference(orders).WaitFor(orders)
    .WithReference(catalog).WaitFor(catalog)
    .WithReference(reviews)
    .WithReference(redis).WaitFor(redis)
    .WithJwtSettings(jwtSecret)
    .WithHttpHealthCheck("/health/ready");

var gateway = builder.AddProject<Projects.ApiGateway>("api-gateway")
    .WithReference(identityServer).WaitFor(identityServer)
    .WithReference(orders)
    .WithReference(catalog)
    .WithReference(reviews)
    .WithReference(aggregator).WaitFor(aggregator)
    .WithJwtSettings(jwtSecret)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health/ready");

catalog.WithReference(rabbit).WaitFor(rabbit);
orders.WithReference(rabbit).WaitFor(rabbit);
reviews.WithReference(rabbit).WaitFor(rabbit);
gateway.WithExternalHttpEndpoints();

builder.Build().Run();