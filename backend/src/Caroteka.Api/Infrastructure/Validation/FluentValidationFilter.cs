using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Caroteka.Api.Infrastructure.Validation;

public sealed class FluentValidationFilter(ProblemDetailsFactory problemDetailsFactory) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var errors = new ModelStateDictionary();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validator = FindValidator(services, argument);
            if (validator is null)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                errors.AddModelError(ValidationErrors.ToJsonPath(failure.PropertyName), failure.ErrorMessage);
            }
        }

        if (errors.ErrorCount > 0)
        {
            var problem = problemDetailsFactory.CreateValidationProblemDetails(
                context.HttpContext,
                errors,
                StatusCodes.Status422UnprocessableEntity);

            context.Result = new ObjectResult(problem)
            {
                StatusCode = StatusCodes.Status422UnprocessableEntity,
                ContentTypes = { ProblemDetailsSetup.ProblemJson },
            };
            return;
        }

        await next();
    }

    private static IValidator? FindValidator(IServiceProvider services, object argument)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
        if (services.GetService(validatorType) is IValidator validator)
        {
            return validator;
        }

        // Paging rules must apply even when a derived list query has no validator of its own.
        return argument is PageQuery ? services.GetService<IValidator<PageQuery>>() : null;
    }
}
