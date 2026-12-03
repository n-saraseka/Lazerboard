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
    private const int BeatmapBatchSize = 15;
    private const int ScoresBatchSize = 10000;
    private const int DelayBetweenBatches = 250;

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
            var page = 0;
            while (await AddModsDataToModsTableFromScores(page++, stoppingToken))
            {
                await Task.Delay(DelayBetweenBatches, stoppingToken);
            }
            elapsed = DateTime.UtcNow - startedAt;
            logger.Log(LogLevel.Information, "Added missing mods in {executionTime}", elapsed);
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
            .Take(BeatmapBatchSize)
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
            beatmapset.Creator = respectiveApiBeatmapset!.Creator;
            beatmapset.UserId = respectiveApiBeatmapset.UserId;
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
            .Take(BeatmapBatchSize)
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

    /// <summary>
    /// Add missing <see cref="Score.IsConvert"/> flags
    /// </summary>
    /// <param name="token">A <see cref="CancellationToken"/></param>
    /// <returns>True if should continue backpopulation, false otherwise</returns>
    private async Task<bool> AddMissingConvertFlagsAsync(CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var beatmapRepo = scope.ServiceProvider.GetRequiredService<IBeatmapRepository>();
        
        // Filter beatmaps to ones that have any scores with the null convert flag.
        var mapsWithNullConvertFlags = beatmapRepo
            .GetAll()
            .Where(b => b.Scores.Any(s => s.IsConvert == null));

        var batch = await mapsWithNullConvertFlags
            .Take(BeatmapBatchSize)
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

    /// <summary>
    /// Add missing mods data to mods table from scores
    /// </summary>
    /// <param name="page">The page of scores</param>
    /// <param name="token">A <see cref="CancellationToken"/></param>
    /// <returns></returns>
    private async Task<bool> AddModsDataToModsTableFromScores(int page, CancellationToken token)
    {
        using var scope = serviceProvider.CreateScope();
        var scoreRepo = scope.ServiceProvider.GetRequiredService<IScoreRepository>();
        var unlistedScoreRepo = scope.ServiceProvider.GetRequiredService<IUnlistedScoreRepository>();
        var modRepo = scope.ServiceProvider.GetRequiredService<IModRepository>();
        var dataProcessor = scope.ServiceProvider.GetRequiredService<IDataProcessor>();

        var scoresBatch = await scoreRepo
            .GetAll()
            .AsSplitQuery()
            .Include(s => s.Mods)
            .OrderBy(s => s.Id)
            .Skip(page * ScoresBatchSize)
            .Take(ScoresBatchSize)
            .ToListAsync(token);
        var unlistedScoresBatch = await unlistedScoreRepo
            .GetAll()
            .AsSplitQuery()
            .Include(s => s.Mods)
            .OrderBy(s => s.Id)
            .Skip(page * ScoresBatchSize)
            .Take(ScoresBatchSize)
            .ToListAsync(token);
        if (scoresBatch.Count == 0 && unlistedScoresBatch.Count == 0) return false;
        scoresBatch = scoresBatch.Where(s => s.ModAcronyms.Count > 0 && s.Mods.Count == 0).ToList();
        unlistedScoresBatch = unlistedScoresBatch.Where(s => s.ModAcronyms.Count > 0 && s.Mods.Count == 0).ToList();
        
        // If this batch is already processed, skip it but continue backpopulation.
        if (scoresBatch.Count == 0 && unlistedScoresBatch.Count == 0) return true;
        
        var modAcronyms = scoresBatch
            .SelectMany(s => s.ModAcronyms)
            .Concat(unlistedScoresBatch.SelectMany(s => s.ModAcronyms))
            .Distinct().ToList();
        var mods = await dataProcessor.ProcessModsAsync(modAcronyms, token);
        var modsDict = mods.ToDictionary(m => m.Acronym, m => m);

        scoresBatch = scoresBatch.Select(s =>
        {
            s.Mods.AddRange(s.ModAcronyms.Select(a => modsDict[a]));
            s.ModAcronyms = [];
            return s;
        }).ToList();
        unlistedScoresBatch = unlistedScoresBatch.Select(s =>
        {
            s.Mods.AddRange(s.ModAcronyms.Select(a => modsDict[a]));
            s.ModAcronyms = [];
            return s;
        }).ToList();
        
        scoreRepo.UpdateBulk(scoresBatch);
        unlistedScoreRepo.UpdateBulk(unlistedScoresBatch);
        await scoreRepo.SaveChangesAsync(token);
        if (scoresBatch.Count > 0)
        {
            logger.Log(LogLevel.Information, "Added missing mods from {scoresCount} scores between IDs {minId} and {maxId} to the database",
                scoresBatch.Count, scoresBatch.Min(s => s.Id), scoresBatch.Max(s => s.Id));
        }

        if (unlistedScoresBatch.Count > 0)
        {
            logger.Log(LogLevel.Information, "Added missing mods from {scoresCount} unlisted scores between IDs {minId} and {maxId} to the database",
                unlistedScoresBatch.Count, unlistedScoresBatch.Min(s => s.Id), unlistedScoresBatch.Max(s => s.Id));
        }
        return true;
    }
}