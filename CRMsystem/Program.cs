using Amazon.S3;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using CRMsystem.Data;
using CRMsystem.Repositories; 
using CRMsystem;
using CRMsystem.Services;
using CRMsystem.ExternalServices;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CRMsystem")
    ?? builder.Configuration["ConnectionStrings_CRMsystem"]
    ?? throw new InvalidOperationException(
        "Database connection string is missing. Set ConnectionStrings_CRMsystem or ConnectionStrings:CRMsystem.");

builder.Services.AddDbContext<CRMsystem.Data.CRMsystemDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddAuthenticationConfiguration(builder.Configuration);
builder.Services.AddScoped<PasswordHasher<CRMsystem.Models.User>>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ProfileRepository>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<Func<RequestPhotoStorage>>(services => () => services.GetRequiredService<RequestPhotoStorage>());
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<BranchRepository>();
builder.Services.AddScoped<BranchService>();
builder.Services.AddScoped<RequestRepository>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<ClientTrackingService>();
builder.Services.AddScoped<ClientTrackingRepository>();
builder.Services.AddScoped<RequestWorkflowService>();
builder.Services.AddScoped<RequestWorkflowRepository>();
builder.Services.AddSingleton<IAccessTokenGenerator, JwtAccessTokenGenerator>();
builder.Services.AddControllers();
var limits = builder.Configuration.GetRequiredSection("PublicRequests").Get<PhotoLimits>()!;
if (limits.MaxPhotos < 0 || limits.MaxPhotoBytes < 1)
    throw new InvalidOperationException("Invalid PublicRequests upload limits.");
builder.Services.AddSingleton(limits);
builder.Services.AddScoped<PublicRequestService>();
builder.Services.AddScoped<PublicRequestRepository>();
builder.Services.AddScoped<RequestPhotoStorage>();
builder.Services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(
    Environment.GetEnvironmentVariable("ACCESS_KEY_ID") ?? throw new InvalidOperationException("ACCESS_KEY_ID is required."),
    Environment.GetEnvironmentVariable("SECRET_ACCESS_KEY") ?? throw new InvalidOperationException("SECRET_ACCESS_KEY is required."),
    new AmazonS3Config {
        ServiceURL = builder.Configuration["R2:ServiceUrl"], AuthenticationRegion = "auto",
        ForcePathStyle = true, RequestChecksumCalculation = Amazon.Runtime.RequestChecksumCalculation.WHEN_REQUIRED
    }));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("publicRequests", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var frontendOrigin = builder.Configuration["Frontend:Origin"]
    ?? (builder.Environment.IsDevelopment() ? "http://localhost:5173" : null);
if (!string.IsNullOrWhiteSpace(frontendOrigin))
{
    if (!Uri.TryCreate(frontendOrigin, UriKind.Absolute, out var origin)
        || (origin.Scheme != "https" && origin.Scheme != "http")
        || frontendOrigin != origin.GetLeftPart(UriPartial.Authority))
        throw new InvalidOperationException("Frontend:Origin must be an HTTP(S) origin without a path or trailing slash.");

    builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(frontendOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
}

builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("v1/swagger.json", "CRMsystem API v1");
});

app.UseHttpsRedirection();
app.UseRouting();
app.Use(async (context, next) =>
{
    if (context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == "publicRequests")
    {
        var bodyLimit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false })
            bodyLimit.MaxRequestBodySize = (long)limits.MaxPhotos * limits.MaxPhotoBytes + 65536;
        context.Features.Set<IFormFeature>(new FormFeature(context.Request, new FormOptions
        {
            MultipartBodyLengthLimit = Math.Max(limits.MaxPhotoBytes, 32768)
        }));
    }
    await next();
});
if (!string.IsNullOrWhiteSpace(frontendOrigin))
app.UseCors("Frontend");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.Run();

