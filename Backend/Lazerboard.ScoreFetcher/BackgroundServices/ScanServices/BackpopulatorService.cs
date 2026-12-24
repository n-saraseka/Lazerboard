using Lazerboard.Data.ApiFetchers;
using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Lazerboard.ScoreFetcher.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Lazerboard.ScoreFetcher.BackgroundServices.ScanServices;

public class BackpopulatorService(IServiceProvider serviceProvider, ILogger<BackpopulatorService> logger) : BackgroundService
{
    private const int BatchSize = 15;
    private const int ScoresBatchSize = 5000;
    private const int DelayBetweenBatches = 500;
    private ulong _latestRankScoreId;
    private ulong _latestUnlistedRankScoreId;
    private bool _finishedCheckingUnlistedScores;
    private bool _finishedCheckingScores;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var startedAt = DateTime.UtcNow;
        try
        {
            while (await AddMissingUserAttributesToBeatmapsetsAsync(stoppingToken))
            {
                await Task.Delay(DelayBetweenBatches, stoppingToken);
            }
            var elapsed = DateTime.UtcNow - startedAt;
            logger.Log(LogLevel.Information, "Added missing user attributes in {executionTime}", elapsed);
        
            startedAt = DateTime.UtcNow;
            while (await AddMissingHealthAttributesAsync(stoppingToken))
            {
                await Task.Delay(DelayBetweenBatches, stoppingToken);
            }
            elapsed = DateTime.UtcNow - startedAt;
            logger.Log(LogLevel.Information, "Added missing health attributes in {executionTime}", elapsed);

            startedAt = DateTime.UtcNow;
            while (await AddMissingConvertFlagsAsync(stoppingToken))
            {
                await Task.Delay(DelayBetweenBatches, stoppingToken);
            }
            elapsed = DateTime.UtcNow - startedAt;
            logger.Log(LogLevel.Information, "Added missing convert flags in {executionTime}", elapsed);

            startedAt = DateTime.UtcNow;
            while (await AddMissingScoreRanksAsync(stoppingToken))
            {
                await Task.Delay(DelayBetweenBatches, stoppingToken);
            }
            elapsed = DateTime.UtcNow - startedAt;
            logger.Log(LogLevel.Information, "Added missing score ranks in {executionTime}", elapsed);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        { }
        catch (Exception ex)
        {
            logger.Log(LogLevel.Critical, ex, "Backpopulator service failed!");
        }
    }
    
    /// <summary>
    /// Add missing <see cref="Beatmapset.UserId"/>s
    /// </summary>
    /// <param name="token">A <see cref="CancellationToken"/></param>
    /// <returns>True if should continue backpopulation, false otherwise</returns>
    private async Task<bool> AddMissingUserAttributesToBeatmapsetsAsync(CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var beatmapsetRepo = scope.ServiceProvider.GetRequiredService<IBeatmapsetRepository>();
        var beatmapsets = await beatmapsetRepo
            .GetAll()
            .Where(b => b.UserId == null)
            .Take(BatchSize)
            .ToListAsync(token);
        if (beatmapsets.Count == 0) return false;
        
        logger.Log(LogLevel.Information, "Adding missing health attributes to {beatmapsetCount} beatmapsets", beatmapsets.Count);
        var apiFetcher = scope.ServiceProvider.GetRequiredService<IOsuApiFetcher>();
        var dataProcessor = scope.ServiceProvider.GetRequiredService<IDataProcessor>();
        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var beatmapRepo = scope.ServiceProvider.GetRequiredService<IBeatmapRepository>();
        
        var beatmapsetIds = beatmapsets.Select(b => b.Id).ToList();
        var beatmaps = await beatmapRepo.GetAll().Where(b => beatmapsetIds.Contains(b.BeatmapsetId)).ToListAsync(token);
        
        var apiBeatmaps = await apiFetcher.GetBeatmapsAsync(beatmaps.Select(b => b.Id).ToList(), token);
        var apiBeatmapsets = apiBeatmaps.Select(b => b.Beatmapset).DistinctBy(b => b.Id).ToList();
        
        var userIds = apiBeatmapsets.Select(b => b.UserId).Distinct().ToList();
        var apiUsers = await apiFetcher.GetUsersAsync(userIds, token);
        var apiCountries = apiUsers.Select(u => u.Country).DistinctBy(c => c.Code).ToList();
        await dataProcessor.ProcessCountriesAsync(apiCountries, token);
        await dataProcessor.ProcessUsersAsync(apiUsers, token);
        
        var apiUserIds = apiUsers.Select(u => u.Id).ToList();
        var deletedOrRestrictedUserIds = userIds.Where(id => !apiUserIds.Contains(id)).ToList();

        var deletedOrRestrictedUsers = deletedOrRestrictedUserIds.Select(id => new User
        {
            Id = id,
            Username = apiBeatmapsets.First(b => b.UserId == id).Creator
        });
        
        var existingUsers = await userRepo.GetBulkAsync(deletedOrRestrictedUserIds, token);
        var existingUserIds = existingUsers.Select(u => u.Id).ToList();
        var newUsers = deletedOrRestrictedUsers.Where(u => !existingUserIds.Contains(u.Id));
        userRepo.CreateBulk(newUsers);
        try
        {
            await userRepo.SaveChangesAsync(token);
        }
        catch (NpgsqlException ex)
        {
            logger.Log(LogLevel.Error, ex, "Method: IUserRepository.SaveChangesAsync; Users: {users}", newUsers);
        }
        
        foreach (var beatmapset in beatmapsets)
        {
            var respectiveApiBeatmapset = apiBeatmapsets.FirstOrDefault(b => b.Id == beatmapset.Id);
            beatmapset.Creator = respectiveApiBeatmapset?.Creator;
            beatmapset.UserId = respectiveApiBeatmapset?.UserId ?? 0;
            beatmapsetRepo.Update(beatmapset);
        }
        
        try
        {
            await beatmapsetRepo.SaveChangesAsync(token);
        }
        catch (NpgsqlException ex)
        {
            logger.Log(LogLevel.Error, ex, "Method: IBeatmapsetRepository.SaveChangesAsync; Beatmapsets: {@beatmapsets}", beatmapsets);
        }

        try
        {
            await beatmapsetRepo.SaveChangesAsync(token);
        }
        catch (NpgsqlException ex)
        {
            logger.Log(LogLevel.Error, ex, "Method: IBeatmapsetRepository.SaveChangesAsync; Beatmapsets: {@beatmapsets}", beatmapsets);
        }

        return true;
    }
    
    /// <summary>
    /// Add missing <see cref="Beatmap.Health"/> attributes
    /// </summary>
    /// <param name="token">A <see cref="CancellationToken"/></param>
    /// <returns>True if should continue backpopulation, false otherwise</returns>
    private async Task<bool> AddMissingHealthAttributesAsync(CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var beatmapRepo = scope.ServiceProvider.GetRequiredService<IBeatmapRepository>();
        
        var beatmaps = await beatmapRepo
            .GetAll()
            .Where(b => b.Health == null)
            .Take(BatchSize)
            .ToListAsync(token);

        if (beatmaps.Count == 0) return false;
        
        logger.Log(LogLevel.Information, "Adding missing health attributes to {beatmapCount} beatmaps", beatmaps.Count);
        var apiFetcher = scope.ServiceProvider.GetRequiredService<IOsuApiFetcher>();
            
        var apiBeatmaps = await apiFetcher.GetBeatmapsAsync(beatmaps.Select(b => b.Id).ToList(), token);
        foreach (var beatmap in beatmaps)
        {
            var respectiveApiBeatmap = apiBeatmaps.FirstOrDefault(b => b.Id == beatmap.Id);
            beatmap.Health = respectiveApiBeatmap?.Health ?? 0;
            beatmap.DrainLength = respectiveApiBeatmap?.DrainLength ?? 0;
            beatmapRepo.Update(beatmap);
        }
        try
        {
            await beatmapRepo.SaveChangesAsync(token);
        }
        catch (NpgsqlException ex)
        {
            logger.Log(LogLevel.Error, ex, "Method: IBeatmapRepository.SaveChangesAsync; Beatmaps: {@beatmaps}", beatmaps);
        }

        return true;
    }

    private async Task<bool> AddMissingConvertFlagsAsync(CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var beatmapRepo = scope.ServiceProvider.GetRequiredService<IBeatmapRepository>();
        
        // Filter beatmaps to ones that have any scores with the null convert flag.
        var mapsWithNullConvertFlags = beatmapRepo
            .GetAll()
            .Where(b => b.Scores.Any(s => s.IsConvert == null));

        var batch = await mapsWithNullConvertFlags
            .Take(BatchSize)
            .ToDictionaryAsync(b => b.Id, b => b.Mode, token);
        if (batch.Count == 0) return false;
        
        logger.Log(LogLevel.Information, "Adding missing convert attributes to {beatmapCount} beatmaps", batch.Count);
        var scoreRepo = scope.ServiceProvider.GetRequiredService<IScoreRepository>();

        var updatedScores = await scoreRepo
            .GetDbContext()
            .Database
            .ExecuteSqlAsync($"UPDATE scores s SET is_convert = (s.mode != v.mode) FROM unnest({batch.Select(kvp => kvp.Key)}::int[], {batch.Select(kvp => kvp.Value)}::mode[]) AS v(beatmap_id, mode) WHERE s.beatmap_id = v.beatmap_id", 
                token);
        logger.Log(LogLevel.Information, "Added missing convert attributes to {scoreCount} scores", updatedScores);
        return true;
    }

    private async Task<bool> AddMissingScoreRanksAsync(CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var scoreRepo = scope.ServiceProvider.GetRequiredService<IScoreRepository>();
        var unlistedScoreRepo = scope.ServiceProvider.GetRequiredService<IUnlistedScoreRepository>();
        var scoreRanksRepo = scope.ServiceProvider.GetRequiredService<IScoreRankRepository>();

        ulong minId = 0, maxId = 0, minUnlisted = 0, maxUnlisted = 0;

        var scoresWithoutRankQuery = scoreRepo.GetDbContext()
            .Set<Score>()
            .FromSqlInterpolated($@"
                SELECT s.* FROM scores s
                WHERE NOT EXISTS (SELECT 1 FROM score_ranks sr WHERE sr.score_id = s.id)");
        var unlistedScoresWithoutRankQuery = unlistedScoreRepo.GetDbContext()
            .Set<UnlistedScore>()
            .FromSqlInterpolated($@"
                SELECT s0.* FROM unlisted_scores s0
                WHERE NOT EXISTS (SELECT 1 FROM score_ranks sr WHERE sr.score_id = s0.id) AND NOT EXISTS(SELECT 1 from scores s1 WHERE s1.id = s0.id)");

        if (_latestRankScoreId == 0 && _latestUnlistedRankScoreId == 0)
        {
            var minQuery = await scoresWithoutRankQuery
                .MinAsync(s => (ulong?)s.Id, token);
            _latestRankScoreId = minQuery ?? 0;
        }

        if (_latestUnlistedRankScoreId == 0 && !_finishedCheckingUnlistedScores)
        {
            var minQuery = await unlistedScoresWithoutRankQuery
                .MinAsync(s => (ulong?)s.Id, token);
            _latestUnlistedRankScoreId = minQuery ?? _latestUnlistedRankScoreId;
        }

        if (!_finishedCheckingScores)
        {
            var scoresWithoutRank = await scoresWithoutRankQuery
                .Where(s => s.Id >= _latestRankScoreId)
                .OrderBy(s => s.Id)
                .Take(ScoresBatchSize)
                .ToListAsync(token);
            _finishedCheckingScores = scoresWithoutRank.Count < ScoresBatchSize;
            _latestRankScoreId = scoresWithoutRank.Count > 0 ? scoresWithoutRank.Max(s => s.Id) : _latestRankScoreId;
            
            var ranksDict = scoresWithoutRank.ToDictionary(s => s.Id, s => s.Rank);
        
            try
            {
                await scoreRanksRepo.UpsertRanksAsync(ranksDict, token);
            }
            catch (DbUpdateException)
            {
                logger.Log(LogLevel.Critical, "Couldn't update ranks!");
            }
        
            minId = scoresWithoutRank.Count > 0 ? scoresWithoutRank.Min(s => s.Id) : 0;
            maxId = scoresWithoutRank.Count > 0 ? scoresWithoutRank.Max(s => s.Id) : 0;
        }

        if (!_finishedCheckingUnlistedScores)
        {
            var unlistedScoresWithoutRank = await unlistedScoresWithoutRankQuery
                .Where(s => s.Id >= _latestUnlistedRankScoreId)
                .OrderBy(s => s.Id)
                .Take(ScoresBatchSize)
                .ToListAsync(token);
            _latestUnlistedRankScoreId = unlistedScoresWithoutRank.Count > 0 ? unlistedScoresWithoutRank.Max(s => s.Id) : _latestUnlistedRankScoreId;
            
            var newUnlistedScoresWithoutRank = unlistedScoresWithoutRank.Select(s =>
            {
                var score = new Score
                {
                    Id = s.Id,
                    BeatmapId = s.BeatmapId,
                    UserId = s.UserId,
                    Date = s.Date,
                    Grade = s.Grade,
                    ModAcronyms = s.ModAcronyms,
                    SpeedChange = s.SpeedChange,
                    Accuracy = s.Accuracy,
                    Combo = s.Combo,
                    TotalScore = s.TotalScore,
                    ClassicTotalScore = s.ClassicTotalScore,
                    LegacyTotalScore = s.LegacyTotalScore,
                    PP = s.PP,
                    ScoreSource = s.ScoreSource,
                    IsConvert = s.IsConvert,
                    IsLazerScore = s.IsLazerScore,
                    IsPerfectCombo = s.IsPerfectCombo,
                    Statistics = s.Statistics
                };
                score.ScoreRank = new ScoreRank
                {
                    ScoreId = s.Id,
                    Rank = null
                };
                return score;
            }).ToList();
        
            scoreRepo.CreateBulk(newUnlistedScoresWithoutRank);
            
            minUnlisted = newUnlistedScoresWithoutRank.Count > 0 ? newUnlistedScoresWithoutRank.Min(s => s.Id) : 0;
            maxUnlisted = newUnlistedScoresWithoutRank.Count > 0 ? newUnlistedScoresWithoutRank.Max(s => s.Id) : 0;
            
            _finishedCheckingUnlistedScores = newUnlistedScoresWithoutRank.Count < ScoresBatchSize;
        }
        
        if (_finishedCheckingScores && _finishedCheckingUnlistedScores) return false;
        
        logger.Log(LogLevel.Information, @"Added missing ranks to scores between IDs {minId} and {maxId}
                and unlisted scores between IDs {minUnlisted} and {maxUnlisted}", 
            minId, maxId, minUnlisted, maxUnlisted);

        return true;
    }
}