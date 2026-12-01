using ApiGateway;
using Microsoft.AspNetCore.Authorization;
using Platform.ApiGateway;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddGatewayKeycloakAuthentication(); 
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddIdentityHeaders();
// Add services to the container.
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddOpenTelemetry().WithMetrics(m => m
    .AddMeter(GatewayLoggingMiddleware.Meter.Name)
    .AddMeter("Yarp.ReverseProxy"));
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization(); 
app.MapReverseProxy();

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseMiddleware<GatewayLoggingMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.Run();
