using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ScreenTimer.Server.Data;

/// <summary>
/// Lets the EF Core CLI (<c>dotnet ef migrations …</c>) build the context at design time without a
/// live database. Uses the configured connection string if present, otherwise a local placeholder
/// (migrations are generated from the model, not from a live connection).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        string conn = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                      ?? "Host=localhost;Port=5432;Database=screentime;Username=screentime;Password=screentime";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(conn)
            .Options;

        return new AppDbContext(options);
    }
}
