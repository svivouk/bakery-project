using ApiGateway;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Platform.ApiGateway;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddGatewayKeycloakAuthentication();
var authCfg = builder.Configuration.GetSection("AuthService");
var authIssuer = authCfg["Issuer"];

builder.Services.AddAuthentication(o =>
{
    o.DefaultScheme = "Multi";
    o.DefaultChallengeScheme = "Multi";
})
.AddPolicyScheme("Multi", "Keycloak or AuthService", o =>
{
    o.ForwardDefaultSelector = ctx =>
    {
        var h = ctx.Request.Headers.Authorization.ToString();
        if (h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var t = h["Bearer ".Length..].Trim();
            var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
            if (jwt.CanReadToken(t) && jwt.ReadJwtToken(t).Issuer == authIssuer)
                return "AuthService";
        }
        return JwtBearerDefaults.AuthenticationScheme; 
    };
})
.AddJwtBearer("AuthService", o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new()
    {
        ValidateIssuer = true,
        ValidIssuer = authIssuer,
        ValidateAudience = true,
        ValidAudience = authCfg["Audience"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(authCfg["Secret"]!)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddIdentityHeaders();
builder.Configuration.AddJsonFile("appsettings.ReverseProxy.json", optional: false, reloadOnChange: true);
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
