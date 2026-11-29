using Lazerboard.Data.OsuEntities.Enums;

namespace Lazerboard.Data.LazerboardEntities;

/// <summary>
/// Helper class for score fetcher's significant score checks.
/// Only includes the data necessary to determine whether the score is significant or not.
/// </summary>
public class StrippedDownScore
{
    public ulong Id { get; set; }
    public int BeatmapId { get; set; }
    public Mode Mode { get; set; }
    public int UserId { get; set; }
    public int TotalScore { get; set; }
    public DateTime Date { get; set; }
}