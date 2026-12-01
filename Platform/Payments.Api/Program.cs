var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();                              
builder.AddPlatformKeycloakAuthentication("payments-api");  
builder.AddPlatformPermissions();                           
builder.Services.AddControllers();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultEndpoints();                                  

app.Run();