using Microsoft.EntityFrameworkCore;

namespace ScreenTimer.Server.Data;

/// <summary>The EF Core database context for the Screen Timer server (PostgreSQL).</summary>
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<UserConfig> Configs => Set<UserConfig>();
    public DbSet<TimerStateRecord> TimerStates => Set<TimerStateRecord>();
    public DbSet<NotificationJob> NotificationJobs => Set<NotificationJob>();
    public DbSet<CalendarMeeting> CalendarMeetings => Set<CalendarMeeting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.EntraObjectId).IsUnique();
            e.HasOne(u => u.Config).WithOne(c => c.User!).HasForeignKey<UserConfig>(c => c.UserId);
            e.HasMany(u => u.Devices).WithOne(d => d.User!).HasForeignKey(d => d.UserId);
        });

        b.Entity<UserConfig>(e =>
        {
            e.HasIndex(c => c.UserId).IsUnique();
            e.Property(c => c.ManifestosJson).HasColumnType("jsonb");
            e.Property(c => c.MeetingsJson).HasColumnType("jsonb");
        });

        b.Entity<TimerStateRecord>(e => e.HasIndex(t => t.UserId).IsUnique());

        b.Entity<NotificationJob>(e =>
        {
            e.HasIndex(n => new { n.Status, n.FireAt });
            e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId);
        });

        b.Entity<CalendarMeeting>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.SourceEventId }).IsUnique();
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId);
        });
    }
}
