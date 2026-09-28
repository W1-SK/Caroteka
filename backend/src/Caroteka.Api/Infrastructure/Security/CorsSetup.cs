using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Correlation;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Security;

public static class CorsSetup
{
    public const string FrontendPolicy = "frontend";

    public static IServiceCollection AddFrontendCors(this IServiceCollection services)
    {
        services.AddCors();

        services.AddOptions<CorsOptions>()
            .Configure<IOptions<FrontendCorsOptions>>((options, frontend) =>
                options.AddPolicy(FrontendPolicy, policy => policy
                    .WithOrigins(frontend.Value.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .WithExposedHeaders("Retry-After", CorrelationId.HeaderName)));

        return services;
    }
}
