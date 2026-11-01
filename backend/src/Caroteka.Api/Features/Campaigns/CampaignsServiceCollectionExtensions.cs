namespace Caroteka.Api.Features.Campaigns;

public static class CampaignsServiceCollectionExtensions
{
    public static IServiceCollection AddCampaignsModule(this IServiceCollection services)
    {
        services.AddScoped<CampaignService>();
        services.AddScoped<DmNoteService>();
        return services;
    }
}
