namespace Lazerboard.Data.Database.Entities;

public class ScoreRank : IEntity<long>
{
    public long Id { get; set; }
    public Score? Score { get; set; }
    public ulong ScoreId { get; set; }
    public int? Rank { get; set; }
}