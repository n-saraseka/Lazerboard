using Lazerboard.Data.Database.Entities;

namespace Lazerboard.Data.Database.Repositories.Interfaces;

public interface IScoreRankRepository : IRepository<ScoreRank, long>
{
    Task<List<ScoreRank>> GetByScoreIDs(IList<ulong> scoreIDs, CancellationToken cancellationToken = default);
    Task UpsertRanksAsync(Dictionary<ulong, int?> scoreRanks, CancellationToken cancellationToken = default);
}