namespace Caroteka.Api.Infrastructure.Correlation;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private static readonly Func<ILogger, string, IDisposable?> CorrelationScope =
        LoggerMessage.DefineScope<string>("CorrelationId:{CorrelationId}");

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationId.HeaderName];
        var correlationId = incoming.Count == 1 && CorrelationId.IsAcceptable(incoming[0])
            ? incoming[0]!
            : CorrelationId.New();

        CorrelationId.Set(context, correlationId);

        context.Response.OnStarting(static state =>
        {
            var (response, id) = ((HttpResponse, string))state;
            response.Headers[CorrelationId.HeaderName] = id;
            return Task.CompletedTask;
        }, (context.Response, correlationId));

        using (CorrelationScope(logger, correlationId))
        {
            await next(context);
        }
    }
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
