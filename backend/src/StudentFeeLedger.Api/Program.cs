using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Middleware;
using StudentFeeLedger.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Configuration ----------
var postgresConnection = builder.Configuration.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(postgresConnection))
{
    throw new InvalidOperationException(
        "PostgreSQL connection string is missing. Set ConnectionStrings__Postgres (see .env.example).");
}

var redisConnection = builder.Configuration.GetConnectionString("Redis");
var frontendOrigin = builder.Configuration["Frontend:ApiCorsOrigin"] ?? "http://localhost:5173";

// ---------- Services ----------
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();
builder.Services.AddMemoryCache();

// Note: the default retrying execution strategy cannot wrap user-initiated transactions.
// We use explicit transactions with row locks for concurrency, so retry-on-failure is
// intentionally not enabled (see DECISIONS.md).
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(postgresConnection));

if (!string.IsNullOrWhiteSpace(redisConnection))
{
    var redisOptions = ConfigurationOptions.Parse(redisConnection);
    redisOptions.AbortOnConnectFail = false;
    redisOptions.ConnectRetry = 3;
    redisOptions.ConnectTimeout = 5000;
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));
}

builder.Services.AddSingleton<ICacheService>(sp => new CacheService(
    sp.GetService<IConnectionMultiplexer>(),
    sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>(),
    sp.GetRequiredService<ILogger<CacheService>>()));

builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<CollectionService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(frontendOrigin)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

// ---------- Pipeline ----------
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }));

// ---------- Database migration for local/dev convenience ----------
if (app.Configuration.GetValue("Database:AutoMigrate", true))
{
    await ApplyMigrationsAsync(app);
}

app.Run();

static async Task ApplyMigrationsAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    const int maxAttempts = 10;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Database migrations applied.");
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            logger.LogWarning(ex, "Database not ready (attempt {Attempt}/{Max}). Retrying in 3s...", attempt, maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

public partial class Program { }
