using System.Diagnostics;
using Caroteka.Api.Infrastructure.Correlation;
using Caroteka.Api.Infrastructure.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Caroteka.Api.Infrastructure.Errors;

public static class ProblemDetailsSetup
{
    public const string ProblemJson = "application/problem+json";

    public static BadRequestObjectResult CreateBindingProblem(ActionContext context)
    {
        // Keys follow the same camelCase convention as 422 responses; body errors keep their "$.path" form.
        var errors = new ModelStateDictionary();
        foreach (var (key, entry) in context.ModelState)
        {
            foreach (var error in entry.Errors)
            {
                errors.AddModelError(ValidationErrors.ToJsonPath(key), error.ErrorMessage);
            }
        }

        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext,
            errors,
            StatusCodes.Status400BadRequest,
            title: "The request could not be read.");

        return new BadRequestObjectResult(problem) { ContentTypes = { ProblemJson } };
    }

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
