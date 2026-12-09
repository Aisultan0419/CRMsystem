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
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddSingleton<IAccessTokenGenerator, JwtAccessTokenGenerator>();
builder.Services.AddControllers();

var frontendOrigin = builder.Configuration["Frontend_Origin"]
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
if (!string.IsNullOrWhiteSpace(frontendOrigin))
    app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

