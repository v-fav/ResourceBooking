namespace ResourceBooking.Api.Configuration;

public sealed class SafeExceptionMiddleware(RequestDelegate next, ILogger<SafeExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client has already disconnected.
        }
        catch (Exception exception)
        {
            // Do not log the exception text, request body, URL query or credentials.
            logger.LogWarning("Request failed ({ErrorType}). Trace: {TraceId}",
                exception.GetType().Name, context.TraceIdentifier);
            if (context.Response.HasStarted)
            {
                context.Abort();
                return;
            }

            context.Response.Clear();
            if (context.Request.Path.StartsWithSegments("/auth"))
                Auth.GoogleAuthenticationRegistration.NoStore(context.Response);
            if (exception is BadHttpRequestException { StatusCode: 413 })
                await Results.Problem(statusCode: 413, title: "Request body too large",
                    detail: "The request body exceeds the allowed size.").ExecuteAsync(context);
            else if (exception is BadHttpRequestException { StatusCode: 400 })
                await Results.Problem(statusCode: 400, title: "Invalid request").ExecuteAsync(context);
            else
                await Results.Problem(statusCode: 500, title: "Unexpected server error",
                    detail: "The request could not be completed.").ExecuteAsync(context);
        }
    }
}
