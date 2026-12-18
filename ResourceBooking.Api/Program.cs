using ResourceBooking.Api.Auth;
using Microsoft.OpenApi;
using Microsoft.Extensions.Options;
using ResourceBooking.Api.Configuration;
using ResourceBooking.Api.Background;
using ResourceBooking.Api.Performance;
using ResourceBooking.Application.Interfaces.Integrations;
using ResourceBooking.Infrastructure.Integrations;
using ResourceBooking.Api.Files;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Application.Services;
using ResourceBooking.Infrastructure.Persistence;
using ResourceBooking.Infrastructure.Repositories;

var seedPerformance = args.Contains("--seed-performance", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--seed-performance").ToArray());
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = RequestBodyLimits.DefaultRequestSize);
builder.Logging.AddFilter("Microsoft.AspNetCore.Authentication.Google", LogLevel.None);
builder.Services.AddProjectOptions();

builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IOptions<DatabaseOptions>>().Value.DefaultConnection;
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 0, 36))
    );

    if (builder.Environment.IsDevelopment() && !seedPerformance)
    {
        options.EnableDetailedErrors();
    }
});

// Repositories
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IResourceRepository, ResourceRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();

// Services
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IResourceService, ResourceService>();
builder.Services.AddScoped<IBookingService, BookingService>();

builder.Services.AddProjectAuthentication();
builder.Services.AddProjectGoogle();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AccessRules.ManageResources, policy => policy.RequireRole(AccessRules.Admin, AccessRules.Manager));
    options.AddPolicy(AccessRules.ManageUsers, policy => policy.RequireRole(AccessRules.Admin));
});
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
    uri.Scheme is not ("http" or "https") || origin != uri.GetLeftPart(UriPartial.Authority)))
    throw new InvalidOperationException("Cors:AllowedOrigins must contain exact HTTP(S) origins without a trailing slash.");
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
    .WithHeaders("Authorization", "Content-Type")));
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(30));
builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = builder.Configuration.GetValue<int?>("HttpsRedirection:HttpsPort");
});
builder.Services.AddControllers().AddJsonOptions(options =>
    options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "ResourceBooking.Api.xml"));
    var applicationXml = Path.Combine(AppContext.BaseDirectory, "ResourceBooking.Application.xml");
    if (File.Exists(applicationXml)) options.IncludeXmlComments(applicationXml);
    options.SupportNonNullableReferenceTypes();
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Paste the access token from POST /auth/login or Google sign-in."
    });
    options.OperationFilter<BearerSecurityOperationFilter>();
});
builder.Services.AddOptions<PhotoStorageOptions>()
    .BindConfiguration("FileStorage")
    .Validate(o => o.MaxFileSizeMb is > 0 and <= 10, "MaxFileSizeMb must be between 1 and 10.")
    .Validate(o => PhotoStorageOptions.IsSafeRelativePath(o.UploadPath), "UploadPath must be a safe relative path.")
    .ValidateOnStart();
builder.Services.AddSingleton<PhotoStorage>();
builder.Services.AddScoped<ResourcePhotoService>();

builder.Services.AddOptions<ConfirmationOptions>().BindConfiguration("BookingConfirmation")
    .Validate(o => o.DelayMilliseconds is >= 0 and <= 10000, "Invalid confirmation delay.")
    .ValidateOnStart();
builder.Services.AddSingleton<BookingJobQueue>();
builder.Services.AddSingleton<JobStatusStore>();
builder.Services.AddSingleton<IBookingConfirmationSender, SimulatedConfirmationSender>();
builder.Services.AddHostedService<BackgroundTaskWorker>();
builder.Services.AddMemoryCache();
builder.Services.AddOptions<ExchangeRateOptions>().BindConfiguration("ExchangeRates")
    .Validate(ExchangeRateOptions.IsValid, "Invalid exchange rate provider configuration.")
    .ValidateOnStart();
builder.Services.AddHttpClient<IExchangeRateProvider, NbuExchangeRateProvider>((services, client) =>
{
    var settings = services.GetRequiredService<IOptions<ExchangeRateOptions>>().Value;
    client.BaseAddress = new Uri(settings.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds);
}).RemoveAllLoggers();

var app = builder.Build();
if (seedPerformance)
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Seeder requires Development.");
    await using var scope = app.Services.CreateAsyncScope();
    await PerformanceDataSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    return;
}
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<SafeExceptionMiddleware>();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "ResourceBooking API v1"));
    app.MapGet("/openapi/v1.json", () => Results.Redirect("/swagger/v1/swagger.json")).ExcludeFromDescription();
}

app.UseStaticFiles();
app.UseRouting();
app.UseMiddleware<RequestBodyLimitsMiddleware>();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTime.UtcNow }))
    .WithSummary("Check application health");

app.Run();

// Entry point for WebApplicationFactory integration tests.
public partial class Program { }
