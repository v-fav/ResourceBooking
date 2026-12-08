using Microsoft.OpenApi;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ResourceBooking.Api.Configuration;

public static class ConfigurationRegistration
{
    public static IServiceCollection AddProjectOptions(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>().BindConfiguration("ConnectionStrings")
            .Validate(o => !string.IsNullOrWhiteSpace(o.DefaultConnection),
                "ConnectionStrings:DefaultConnection is required.")
            .ValidateOnStart();
        services.AddOptions<OpenApiOptions>().BindConfiguration("OpenApi")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Title) && !string.IsNullOrWhiteSpace(o.Version),
                "OpenApi:Title and OpenApi:Version are required.")
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureSwaggerOptions>();
        return services;
    }
}

public sealed class ConfigureSwaggerOptions(IOptions<OpenApiOptions> options) : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions swagger)
    {
        var metadata = options.Value;
        // The document route remains v1; Version is the published API metadata.
        swagger.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = metadata.Title, Version = metadata.Version, Description = metadata.Description
        });
    }
}
