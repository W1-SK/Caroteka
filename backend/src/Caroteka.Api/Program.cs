using Caroteka.Api.Features.Campaigns;
using Caroteka.Api.Features.Characters;
using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Features.Homebrew;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Features.Spellbooks;
using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Correlation;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Health;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Api.Infrastructure.Validation;

if (CliAdminBootstrap.IsAdminCommand(args))
{
    return await CliAdminBootstrap.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddValidatedOptions();
builder.Services.AddPersistence();
builder.Services.AddTrustedProxies();
builder.Services.AddClientRateLimiting();
builder.Services.AddFrontendCors();
builder.Services.AddJwtAuthentication();
builder.Services.AddHealthEndpoints();
builder.Services.AddApiProblemDetails();
builder.Services.AddApiDocumentation();
builder.Services.AddCompendium();
builder.Services.AddIdentityModule();
builder.Services.AddCharactersModule();
builder.Services.AddCampaignsModule();
builder.Services.AddHomebrewModule();
builder.Services.AddSpellbooksModule();
builder.Services.AddApiControllers();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCorrelationId();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSecurityHeaders();
app.UseApiDocumentation();
app.UseRouting();
app.UseCors(CorsSetup.FrontendPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapHealthEndpoints();
app.MapControllers();

app.Run();
return 0;

public partial class Program;
