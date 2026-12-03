namespace Lazerboard.Data.Database.Entities;

public class Mod : IEntity<int>
{
    public int Id { get; set; }
    public string Acronym { get; set; } = string.Empty;
    public List<Score> Scores = new();
    public List<UnlistedScore> UnlistedScores = new();
}