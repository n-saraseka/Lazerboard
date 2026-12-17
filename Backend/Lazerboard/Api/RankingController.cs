using Lazerboard.Api.Dtos;
using Lazerboard.Api.Utils;
using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Lazerboard.Data.OsuEntities.Enums;
using Lazerboard.Data.Redis.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lazerboard.Api;

[ApiController]
[Route("api/[controller]")]
public class RankingController(IScoreRepository scoreRepository, 
    IUserRepository userRepository, 
    IScoreCacheRepository scoreCacheRepository) : ControllerBase
{
    private readonly TimeSpan _rankingTtl = TimeSpan.FromMinutes(15);
    private readonly BeatmapStatus[] _eligibleStatuses =
        [BeatmapStatus.Ranked, BeatmapStatus.Approved, BeatmapStatus.Loved];
    
    /// <summary>
    /// Get a user ranking by scores count
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="Score"/>s to return</param>
    /// <param name="ct">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetUserRankingAsync(
        [FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken ct = default)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");
        if (command.IncludeMods.Intersect(command.ExcludeMods).Any()) 
            return BadRequest($"{nameof(command.IncludeMods)} must not contain any mods from {nameof(command.ExcludeMods)}");
        if (command.BeatmapStatus != null && !_eligibleStatuses.Contains(command.BeatmapStatus.Value))
        {
            return BadRequest($"{nameof(command.BeatmapStatus)} must be ranked, approved or loved");
        }
        
        var query = scoreRepository.GetAll();
        
        var filteredCommand = new ScoreQueryCommand
        {
            Modes = command.Modes,
            RankRange = command.RankRange,
            PpRange = command.PpRange,
            AccuracyRange = command.AccuracyRange,
            SpeedRange = command.SpeedRange,
            CountryCode = command.CountryCode,
            ExcludeConverts = command.ExcludeConverts,
            RankedDateRange = command.RankedDateRange,
            BeatmapStatus = command.BeatmapStatus
        };

        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"userranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, ct));
    }
    
    /// <summary>
    /// Get an osu!mania millions ranking
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="UserRanking"/>s to return</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    [HttpPost("millions")]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetMillionsRankingAsync(
        [FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken cancellationToken)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");
        if (command.BeatmapStatus != null && !_eligibleStatuses.Contains(command.BeatmapStatus.Value))
        {
            return BadRequest($"{nameof(command.BeatmapStatus)} must be ranked, approved or loved");
        }
        
        var query = scoreRepository.GetAll().Where(s => s.TotalScore == 1000000 && s.Mode == Mode.Mania);

        var filteredCommand = new ScoreQueryCommand
        {
            ExcludeConverts = command.ExcludeConverts,
            RankedDateRange = command.RankedDateRange,
            StarRange = command.StarRange,
            PpRange = command.PpRange,
            CountryCode = command.CountryCode,
            BeatmapStatus = command.BeatmapStatus
        };
        
        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"maniamillionsranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, cancellationToken));
    }
    
    /// <summary>
    /// Get user ranking by scores count set within this week
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="UserRanking"/>s to return</param>
    /// <param name="ct">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    /// <remarks>These rankings reset every Monday.</remarks>
    [HttpPost("weekly")]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetWeeklyRankingAsync([FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken ct = default)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");

        var today = DateTime.Today;
        var dow = GetDayOfWeek(today);
        var startDate = DateOnly.FromDateTime(today.Subtract(TimeSpan.FromDays(dow)));
        
        var query = scoreRepository.GetAll();
        var filteredCommand = new ScoreQueryCommand
        {
            Modes = command.Modes,
            RankRange = command.RankRange,
            ExcludeConverts = command.ExcludeConverts,
            DateRange = [startDate, null],
            CountryCode = command.CountryCode
        };
        
        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"weeklyranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, ct));
    }
    
    /// <summary>
    /// Get user ranking by scores count set within this month
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="UserRanking"/>s to return</param>
    /// <param name="ct">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    /// /// <remarks>These rankings reset on the first of every month.</remarks>
    [HttpPost("monthly")]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetMonthlyRankingAsync([FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken ct = default)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");

        var today = DateTime.Today;
        var startDate = DateOnly.FromDateTime(today.Subtract(TimeSpan.FromDays(today.Day - 1)));
        
        var query = scoreRepository.GetAll();
        var filteredCommand = new ScoreQueryCommand
        {
            Modes = command.Modes,
            RankRange = command.RankRange,
            ExcludeConverts = command.ExcludeConverts,
            DateRange = [startDate, null],
            CountryCode = command.CountryCode
        };
        
        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"monthlyranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, ct));
    }
    
    /// <summary>
    /// Get user ranking by osu!mania 1 million scores count set within this week
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="UserRanking"/>s to return</param>
    /// <param name="ct">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    /// <remarks>These rankings reset every Monday.</remarks>
    [HttpPost("weeklymillions")]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetWeeklyMillionsRankingAsync([FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken ct = default)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");

        var today = DateTime.Today;
        var dow = GetDayOfWeek(today);
        var startDate = DateOnly.FromDateTime(today.Subtract(TimeSpan.FromDays(dow)));
        
        var query = scoreRepository.GetAll().Where(s => s.TotalScore == 1000000 && s.Mode == Mode.Mania);
        var filteredCommand = new ScoreQueryCommand
        {
            DateRange = [startDate, null],
            CountryCode = command.CountryCode,
            ExcludeConverts = command.ExcludeConverts
        };
        
        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"weeklyranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, ct));
    }
    
    /// <summary>
    /// Get user ranking by osu!mania 1 million scores count set within this month
    /// </summary>
    /// <param name="command">The <see cref="ScoreQueryCommand"/></param>
    /// <param name="page">Page (defaults to 1)</param>
    /// <param name="amount">Amount of <see cref="UserRanking"/>s to return</param>
    /// <param name="ct">A <see cref="CancellationToken"/></param>
    /// <returns>A <see cref="UserRankingResponse"/></returns>
    /// /// <remarks>These rankings reset on the first of every month.</remarks>
    [HttpPost("monthlymillions")]
    [AllowAnonymous]
    public async Task<ActionResult<UserRankingResponse>> GetMonthlyMillionsRankingAsync([FromBody] ScoreQueryCommand command,
        [FromQuery] int? page,
        [FromQuery] int? amount,
        CancellationToken ct = default)
    {
        var rankingPage = page ?? 1;
        var rankingAmount = amount ?? 10;
        
        if (rankingAmount > 50 || rankingAmount < 1) return BadRequest($"{nameof(rankingAmount)} must be between 1 and 50");

        var today = DateTime.Today;
        var startDate = DateOnly.FromDateTime(today.Subtract(TimeSpan.FromDays(today.Day - 1)));
        
        var query = scoreRepository.GetAll().Where(s => s.TotalScore == 1000000 && s.Mode == Mode.Mania);
        var filteredCommand = new ScoreQueryCommand
        {
            DateRange = [startDate, null],
            CountryCode = command.CountryCode,
            ExcludeConverts = command.ExcludeConverts
        };
        
        var clampedCommand = FilterUtils.GetCommandWithClampedRanges(filteredCommand);
        var commandHash = ResponseCachingUtils.GetScoreCommandHashForCache(clampedCommand);
        query = FilterUtils.FilterScoreQuery(query, clampedCommand);
        
        var scoresQueryString = ResponseCachingUtils.GetScoreQueryKeyForCache(commandHash, rankingAmount, rankingPage);
        var scoresResponseString = $"monthlyranking-{scoresQueryString}";
        return Ok(await GetRankingsFromQueryAsync(query, rankingAmount, rankingPage, scoresResponseString, ct));
    }

    private int GetDayOfWeek(DateTime date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek - 1;

    private async Task<UserRankingResponse?> GetRankingsFromQueryAsync(IQueryable<Score> query, 
        int rankingAmount,
        int rankingPage,
        string cacheString,
        CancellationToken cancellationToken = default)
    {
        var rankingResponseCache = await scoreCacheRepository.GetSerializedResponseAsync(cacheString);

        if (rankingResponseCache != null)
        {
            var cachedResponse = ResponseCachingUtils.GetDeserializedUserRankingResponse(rankingResponseCache);
            return cachedResponse;
        }

        var group = await query
            .GroupBy(s => s.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                ScoresCount = g.Count()
            })
            .OrderByDescending(r => r.ScoresCount)
            .ThenBy(r => r.UserId)
            .Skip((rankingPage - 1) * rankingAmount)
            .Take(rankingAmount + 1)
            .ToListAsync(cancellationToken);

        var moreAvailable = group.Count > rankingAmount;
        group = group.Take(rankingAmount).ToList();

        var users = await userRepository.GetBulkWithCountriesAsync(group.Select(g => g.UserId).ToList(),
            cancellationToken);

        var rankings = group.Select(g => new UserRanking
        {
            Rank = (rankingPage - 1) * rankingAmount + group.IndexOf(g) + 1,
            ScoresCount = g.ScoresCount,
            User = DbToApiObjectUtils.DbUserToApiUser(users.First(u => u.Id == g.UserId))
        }).ToList();
        
        var response = new UserRankingResponse
        {
            UserRankings = rankings,
            MoreAvailable = moreAvailable
        };
        
        var serializedString = ResponseCachingUtils.GetSerializedUserRankingResponse(response);
        await scoreCacheRepository.SetSerializedResponseAsync(cacheString, serializedString, _rankingTtl);

        return response;
    }
}