using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.LazerboardEntities;
using Lazerboard.Data.OsuEntities.Enums;

namespace Lazerboard.Data.Database.Repositories.Interfaces;

public interface IScoreRepository : IRepository<Score, ulong>
{
    Task<List<Score>> GetByBeatmapIdAsync(int beatmapId, CancellationToken cancellationToke = default);
    Task<List<Score>> GetByBeatmapIdsAsync(IList<int> beatmapIds, CancellationToken cancellationToken);
    Task<List<Score>> GetByBeatmapIdWithUserDataAsync(int beatmapId, Mode mode, CancellationToken cancellationToken = default);
    Task<List<StrippedDownScore>> GetStrippedBeatmapScoresAsync(IList<int> beatmapIds, CancellationToken cancellationToken = default);
    Task<int> GetMaxBeatmapsetIdAsync(CancellationToken cancellationToken = default);
    Task<int> GetSecondHighestBeatmapsetIdAsync(CancellationToken cancellationToken = default);
    Task<Score?> GetMaxFirehoseScoreAsync(CancellationToken cancellationToken);
    IQueryable<Score> GetByUserId(int userId);
    IQueryable<Score> GetByUserIds(IList<int> userIds);
    IQueryable<Score> GetUnlistedByUserIds(IList<int> userIds);
    IQueryable<int> GetUserIdsFromScoresAfterDate(DateTime startTime, DateTime endTime);
    Task<DateTime> GetLatestScoreDateAsync(CancellationToken cancellationToken = default);
    Task<List<int>> GetBeatmapsIdsWithScoresAsync(IList<int> ids, CancellationToken ct = default);
    Task<int> GetTodaysScoresCountAsync(CancellationToken cancellationToken = default);
}