using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddSqlServerDbContext<ApplicationDbContext>("IdentityDb");

builder.Services.AddIdentityServices();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddTokenServices();
builder.Services.AddAccountServices(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerWithBearer();

var app = builder.Build();

await ApplyMigrationsAsync(app);
await IdentitySeeder.SeedAsync(app.Services, app.Configuration);   

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();     
app.UseAuthorization();      

app.MapControllers();
app.MapDefaultEndpoints();

app.Run();

static async Task ApplyMigrationsAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("IdentityDb migrations applied");
            return;
        }
        catch (Exception ex) when (attempt < 5)
        {
            logger.LogWarning(ex, "IdentityDb is not ready (attempt {Attempt}/5), retrying", attempt);
            await Task.Delay(TimeSpan.FromSeconds(3 * attempt));
        }
    }
}
