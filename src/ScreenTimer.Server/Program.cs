using System.Reflection;
using Microsoft.EntityFrameworkCore;
using ScreenTimer.Contracts;
using ScreenTimer.Core;
using ScreenTimer.Server.Data;

var builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=screentime;Username=screentime;Password=screentime";

builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

// Apply migrations on startup (skippable for local runs without a database).
if (builder.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

// --- Health ---
app.MapGet("/health", () =>
    Results.Ok(new HealthResponse("ok", "screentime-server", version, DateTimeOffset.UtcNow)));

app.MapGet("/health/db", async (AppDbContext db) =>
{
    bool canConnect = await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new HealthResponse("ok", "postgres", version, DateTimeOffset.UtcNow))
        : Results.Json(new HealthResponse("unavailable", "postgres", version, DateTimeOffset.UtcNow), statusCode: 503);
});

// --- Demonstrates that ScreenTimer.Core runs unchanged on the server ---
app.MapGet("/api/config/default", () =>
{
    AppSettings s = AppSettings.Default;
    return Results.Ok(new ConfigDto
    {
        ScreenMinutes = s.Timer.ScreenLimit.TotalMinutes,
        RestMinutes = s.Timer.RestLimit.TotalMinutes,
        WarnBeforeLockMinutes = s.Timer.LockWarningLead.TotalMinutes,
        Manifestos = s.Manifesto.Options.ToList(),
        SelectedManifesto = s.Manifesto.Selected,
        Enabled = s.TimerEnabled,
        Meetings = new List<MeetingDto>(),
    });
});

app.MapGet("/", () => Results.Redirect("/health"));

app.Run();
