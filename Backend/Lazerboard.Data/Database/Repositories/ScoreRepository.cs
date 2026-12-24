using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Entities.Enums;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Lazerboard.Data.LazerboardEntities;
using Lazerboard.Data.OsuEntities.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lazerboard.Data.Database.Repositories;

public class ScoreRepository(ScoreDataContext db) : BaseRepository<Score, ulong>(db), IScoreRepository
{
    public Task<List<Score>> GetByBeatmapIdAsync(int beatmapId, CancellationToken cancellationToken) =>
        Set
            .AsNoTracking()
            .Where(s => s.BeatmapId == beatmapId).ToListAsync(cancellationToken);
    
    public Task<List<Score>> GetByBeatmapIdWithUserDataAsync(int beatmapId, Mode mode, CancellationToken cancellationToken) =>
        Set
            .AsNoTracking()
            .Where(s => s.BeatmapId == beatmapId && s.Mode == mode)
            .Include(s => s.User)
            .ThenInclude(u => u!.Country)
            .Include(s => s.ScoreRank)
            .ToListAsync(cancellationToken);

    public Task<List<Score>> GetByBeatmapIdsAsync(IList<int> beatmapIds, CancellationToken cancellationToken) =>
        Set
            .AsNoTracking()
            .Where(s => beatmapIds.Any(id => id == s.BeatmapId))
            .ToListAsync(cancellationToken);

    public Task<List<StrippedDownScore>> GetStrippedBeatmapScoresAsync(IList<int> beatmapIds, CancellationToken cancellationToken = default)
    {
        var sql = """
                  SELECT id, beatmap_id, mode, user_id, total_score, date
                  FROM scores WHERE beatmap_id = ANY(@beatmap_ids)
                  """;
        var param = new NpgsqlParameter("@beatmap_ids", beatmapIds);
        return db.Database.SqlQueryRaw<StrippedDownScore>(sql, param).ToListAsync(cancellationToken);
    }

    // We have to do this because the generated LINQ by EF Core is literally 15 times more inefficient. (0.1s execution time vs 1.5s on a test DB)
    public Task<int> GetSecondHighestBeatmapsetIdAsync(CancellationToken cancellationToken) =>
        GetDbContext()
            .Database
            .SqlQueryRaw<int>("SELECT DISTINCT b.beatmapset_id AS \"Value\"\nFROM scores s INNER JOIN beatmaps b ON s.beatmap_id = b.id\nORDER BY b.beatmapset_id DESC\nOFFSET 1\nLIMIT 1")
            .FirstOrDefaultAsync(cancellationToken);
    
    public Task<int> GetMaxBeatmapsetIdAsync(CancellationToken cancellationToken) =>
        GetDbContext()
            .Database
            .SqlQueryRaw<int>("SELECT MAX(b.beatmapset_id) AS \"Value\"\nFROM scores s INNER JOIN beatmaps b ON s.beatmap_id = b.id")
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Score?> GetMaxFirehoseScoreAsync(CancellationToken cancellationToken) =>
        Set
            .AsNoTracking()
            .Where(s => s.ScoreSource == ScoreSource.ScoreFetcher)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public IQueryable<Score> GetByUserId(int userId) => Set
        .AsNoTracking()
        .Where(s => s.UserId == userId)
        .Include(s => s.ScoreRank);
    
    public IQueryable<Score> GetByUserIds(IList<int> userIds) => Set
        .AsNoTracking()
        .Where(s => userIds.Contains(s.UserId))
        .Include(s => s.ScoreRank)
        .OrderBy(s => s.Id);
    
    public IQueryable<Score> GetUnlistedByUserIds(IList<int> userIds) => Set
        .AsNoTracking()
        .Where(s => userIds.Contains(s.UserId) && s.ScoreRank!.Rank == null)
        .OrderBy(s => s.Id);

    public IQueryable<int> GetUserIdsFromScoresAfterDate(DateTime startTime, DateTime endTime) =>
        Set
            .AsNoTracking()
            .Where(s => s.Date >= startTime && s.Date <= endTime)
            .Select(s => s.UserId)
            .Distinct()
            .OrderBy(id => id);
    
    public Task<DateTime> GetLatestScoreDateAsync(CancellationToken cancellationToken = default) =>
        Set
            .AsNoTracking()
            .MaxAsync(s => s.Date, cancellationToken);
    
    public Task<List<int>> GetBeatmapsIdsWithScoresAsync(IList<int> ids, CancellationToken ct = default) =>
        Set
            .Where(b => ids.Any(id => id == b.BeatmapId))
            .Select(b => b.BeatmapId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(ct);

    public Task<int> GetTodaysScoresCountAsync(CancellationToken cancellationToken = default) {
        var today = DateTime.UtcNow.Date;
        return Set
                .Where(s => s.Date >= today)
                .CountAsync(cancellationToken);
    }
}
