using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CRMsystem")
    ?? builder.Configuration["ConnectionStrings_CRMsystem"]
    ?? throw new InvalidOperationException(
        "Database connection string is missing. Set ConnectionStrings_CRMsystem or ConnectionStrings:CRMsystem.");

builder.Services.AddDbContext<CRMsystem.Data.CRMsystemDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.MapOpenApi();
app.UseSwaggerUI();

app.UseHttpsRedirection();

app.Run();
