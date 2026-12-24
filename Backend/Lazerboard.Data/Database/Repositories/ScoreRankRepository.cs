using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Lazerboard.Data.Database.Repositories;

public class ScoreRankRepository(ScoreDataContext db) : BaseRepository<ScoreRank, long>(db), IScoreRankRepository
{
    public Task<List<ScoreRank>> GetByScoreIDs(IList<ulong> scoreIDs, CancellationToken cancellationToken = default) =>
        Set.Where(r => scoreIDs.Contains(r.ScoreId)).ToListAsync(cancellationToken);

    public Task UpsertRanksAsync(Dictionary<ulong, int?> scoreRanks, CancellationToken cancellationToken = default) =>
        GetDbContext().Database.ExecuteSqlInterpolatedAsync($@"
                                INSERT INTO score_ranks (score_id, rank)
                                SELECT * FROM unnest({scoreRanks.Keys}::bigint[], {scoreRanks.Values}::int[])
                                ON CONFLICT (score_id) DO UPDATE SET rank = EXCLUDED.rank", cancellationToken);
}