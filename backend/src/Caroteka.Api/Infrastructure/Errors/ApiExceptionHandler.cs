using System.Globalization;
using Caroteka.Api.Infrastructure.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Infrastructure.Errors;

public sealed partial class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        var mapping = ExceptionProblemMapping.For(exception);
        var exceptionType = exception.GetType();

        if (exception is ServiceUnavailableException unavailable)
        {
            LogOverloaded(logger, exceptionType);
            httpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(unavailable.RetryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }
        else if (mapping.Status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception);
        }
        else
        {
            LogHandled(logger, mapping.Status, exceptionType);
        }

        var problem = exception is ValidationException validation
            ? new HttpValidationProblemDetails(ValidationErrors.ToDictionary(validation.Errors))
            : new ProblemDetails();

        problem.Status = mapping.Status;
        problem.Title = mapping.Title;
        if (mapping.ExposeMessage)
        {
            problem.Detail = exception.Message;
        }
        else if (mapping.Status >= StatusCodes.Status500InternalServerError && environment.IsDevelopment())
        {
            problem.Detail = exception.ToString();
        }

        httpContext.Response.StatusCode = mapping.Status;

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });

        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing the request")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Request rejected because the server is overloaded ({ExceptionType})")]
    private static partial void LogOverloaded(ILogger logger, Type exceptionType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Request failed with status {StatusCode} ({ExceptionType})")]
    private static partial void LogHandled(ILogger logger, int statusCode, Type exceptionType);
}
