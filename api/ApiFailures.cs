using Microsoft.AspNetCore.WebUtilities;

public static class ApiFailures
{
    public static void UseApiFailures(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try { await next(context); }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
            catch (Exception ex) when (!context.Response.HasStarted)
            {
                context.Response.Clear();
                var status = ex is BadHttpRequestException invalid ? invalid.StatusCode : 500;
                if (status >= 500)
                    app.Logger.LogError("HTTP {Method} {Route} failed ({ErrorType}); request {RequestId}",
                        context.Request.Method, (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText,
                        ex.GetType().Name, context.TraceIdentifier);
                await Results.Problem(statusCode: status, title: ReasonPhrases.GetReasonPhrase(status))
                    .ExecuteAsync(context);
            }
        });
        app.UseStatusCodePages(async page =>
        {
            var context = page.HttpContext;
            if (context.Response.StatusCode is 401 or 403)
                app.Logger.LogInformation("Access denied with {StatusCode} for {Route}; request {RequestId}",
                    context.Response.StatusCode, (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText,
                    context.TraceIdentifier);
            await Results.Problem(statusCode: context.Response.StatusCode).ExecuteAsync(context);
        });
    }
}
