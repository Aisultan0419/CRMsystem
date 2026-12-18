using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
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

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in (builder.Configuration["TRUSTED_PROXY_IPS"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        options.KnownProxies.Add(IPAddress.Parse(proxy));
});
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
builder.Services.AddScoped<PasswordRecoveryRepository>();
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddHttpClient("gmail", client => client.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<IRecoveryEmailSender, GmailEmailSender>();
builder.Services.AddControllers();
var limits = builder.Configuration.GetRequiredSection("PublicRequests").Get<PhotoLimits>()!;
if (limits.MaxPhotos < 0 || limits.MaxPhotoBytes < 1)
    throw new InvalidOperationException("Invalid PublicRequests upload limits.");
builder.Services.AddSingleton(limits);
builder.Services.AddScoped<PublicRequestService>();
builder.Services.AddScoped<PublicRequestRepository>();
builder.Services.AddScoped<RequestPhotoStorage>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<PhotoCleanupOptions>().Bind(builder.Configuration.GetSection(PhotoCleanupOptions.Section))
    .ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddScoped<PhotoCleanupRepository>();
builder.Services.AddScoped<PhotoCleanupService>();
builder.Services.AddHostedService<PhotoCleanupBackgroundService>();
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
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.HttpContext.Response.WriteAsJsonAsync(new { detail = "Слишком много запросов. Попробуйте позже." }, ct);
    };
    options.AddPolicy("login", context => RateLimitPartition.GetSlidingWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new SlidingWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));
    options.AddPolicy("publicRead", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("clientReply", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // Bound simultaneous work and add a company budget for anonymous uploads.
    // These limits are per instance; an edge/shared limiter is still needed across replicas.
    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, string>(_ => RateLimitPartition.GetConcurrencyLimiter("api",
            _ => new ConcurrencyLimiterOptions { PermitLimit = 64, QueueLimit = 0 })),
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == "publicRequests"
                ? RateLimitPartition.GetFixedWindowLimiter("upload:" + context.Request.RouteValues["companyId"],
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                : RateLimitPartition.GetNoLimiter("other")));
    options.AddPolicy("passwordRecovery", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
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

app.Logger.LogInformation(
    "Gmail configuration presence: EMAIL_ADDRESS={EmailAddressPresent} GMAIL_CLIENT_ID={ClientIdPresent} GMAIL_CLIENT_SECRET={ClientSecretPresent} GMAIL_REFRESH_TOKEN={RefreshTokenPresent}",
    !string.IsNullOrWhiteSpace(app.Configuration["EMAIL_ADDRESS"]),
    !string.IsNullOrWhiteSpace(app.Configuration["GMAIL_CLIENT_ID"]),
    !string.IsNullOrWhiteSpace(app.Configuration["GMAIL_CLIENT_SECRET"]),
    !string.IsNullOrWhiteSpace(app.Configuration["GMAIL_REFRESH_TOKEN"]));

app.UseForwardedHeaders();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("v1/swagger.json", "CRMsystem API v1"));
}
else
{
    app.UseExceptionHandler(handler => handler.Run(async context =>
    {
        var imageUnavailable = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error
            is ImageProcessingUnavailableException;
        context.Response.StatusCode = imageUnavailable ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { detail = imageUnavailable
            ? "Обработка изображений временно недоступна. Повторите позже."
            : "Внутренняя ошибка сервера." });
    }));
    app.UseHsts();
}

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
app.UseMiddleware<ApiSecurityMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

