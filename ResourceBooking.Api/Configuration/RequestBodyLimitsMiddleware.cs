using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;

namespace ResourceBooking.Api.Configuration;

public static class RequestBodyLimits
{
    public const long DefaultRequestSize = 1024 * 1024;
    public const long PhotoRequestSize = 11 * 1024 * 1024;
}

public sealed class RequestBodyLimitsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var limit = context.GetEndpoint()?.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize
            ?? RequestBodyLimits.DefaultRequestSize;
        var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = limit;

        // Reject known lengths before parsing JSON or multipart, including in integration tests.
        if (context.Request.ContentLength > limit)
        {
            await Results.Problem(statusCode: 413, title: "Request body too large",
                detail: "The request body exceeds the allowed size.").ExecuteAsync(context);
            return;
        }
        await next(context);
    }
}
