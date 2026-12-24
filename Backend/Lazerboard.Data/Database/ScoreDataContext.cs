using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.EntityConfigurations;
using Microsoft.EntityFrameworkCore;

namespace Lazerboard.Data.Database;

public class ScoreDataContext(DbContextOptions<ScoreDataContext> options) : DbContext(options)
{
    public DbSet<Beatmap> Beatmaps { get; set; }
    public DbSet<Beatmapset> Beatmapsets { get; set; }
    public DbSet<Country> Countries { get; set; }
    public DbSet<Score> Scores { get; set; }
    public DbSet<ScoreRank> ScoreRanks { get; set; }
    public DbSet<UnlistedScore> UnlistedScores { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<BeatmapsetScanLog> BeatmapsetScanLogs { get; set; }
    public DbSet<RemovedBeatmapset> RemovedBeatmapsets { get; set; }
    public DbSet<UserScanLog> UserScanLogs { get; set; }
    public DbSet<UserReport> UserReports { get; set; }
    public DbSet<UserCooldown> UserCooldowns { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ScoreConfiguration());
        modelBuilder.ApplyConfiguration(new ScoreRankConfiguration());
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new BeatmapConfiguration());
        modelBuilder.ApplyConfiguration(new BeatmapsetConfiguration());
        modelBuilder.ApplyConfiguration(new UnlistedScoreConfiguration());
        modelBuilder.ApplyConfiguration(new UserReportConfiguration());
    }
}
    