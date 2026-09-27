using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Health;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddValidatedOptions();
builder.Services.AddPersistence();
builder.Services.AddTrustedProxies();
builder.Services.AddClientRateLimiting();
builder.Services.AddFrontendCors();
builder.Services.AddHealthEndpoints();
builder.Services.AddProblemDetails();
builder.Services.AddControllers();

var app = builder.Build();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseRouting();
app.UseCors(CorsSetup.FrontendPolicy);
app.UseRateLimiter();

app.MapHealthEndpoints();
app.MapControllers();

app.Run();

public partial class Program;
