using Microsoft.OpenApi;
using ResourceBooking.Api.Files;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Application.Services;
using ResourceBooking.Infrastructure.Persistence;
using ResourceBooking.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is required.");
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString)
    );

    if (builder.Environment.IsDevelopment())
    {
        options.EnableDetailedErrors();
        options.LogTo(Console.WriteLine, LogLevel.Information);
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

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ResourceBooking API",
        Version = "v1",
        Description = "API for resources, bookings and resource photos."
    });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "ResourceBooking.Api.xml"));
    var applicationXml = Path.Combine(AppContext.BaseDirectory, "ResourceBooking.Application.xml");
    if (File.Exists(applicationXml)) options.IncludeXmlComments(applicationXml);
    options.SupportNonNullableReferenceTypes();
});
builder.Services.AddOptions<PhotoStorageOptions>()
    .BindConfiguration("FileStorage")
    .Validate(o => o.MaxFileSizeMb is > 0 and <= 5, "MaxFileSizeMb must be between 1 and 5.")
    .Validate(o => PhotoStorageOptions.IsSafeRelativePath(o.UploadPath), "UploadPath must be a safe relative path.")
    .ValidateOnStart();
builder.Services.AddSingleton<PhotoStorage>();
builder.Services.AddScoped<ResourcePhotoService>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "ResourceBooking API v1"));
    app.MapGet("/openapi/v1.json", () => Results.Redirect("/swagger/v1/swagger.json")).ExcludeFromDescription();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTime.UtcNow }))
    .WithSummary("Check application health");

app.Run();

// Entry point for WebApplicationFactory integration tests.
public partial class Program { }
