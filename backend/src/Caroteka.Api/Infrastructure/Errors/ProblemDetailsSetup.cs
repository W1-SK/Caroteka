using System.Diagnostics;
using Caroteka.Api.Infrastructure.Correlation;

namespace Caroteka.Api.Infrastructure.Errors;

public static class ProblemDetailsSetup
{
    public const string ProblemJson = "application/problem+json";

    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var httpContext = context.HttpContext;
            context.ProblemDetails.Instance ??= httpContext.Request.Path;
            context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
            context.ProblemDetails.Extensions["correlationId"] = CorrelationId.Get(httpContext);
        });

        services.AddExceptionHandler<ApiExceptionHandler>();

        return services;
    }
}
