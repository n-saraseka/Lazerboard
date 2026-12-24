using Lazerboard.Data.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lazerboard.Data.Database.EntityConfigurations;

public class ScoreRankConfiguration : IEntityTypeConfiguration<ScoreRank>
{
    public void Configure(EntityTypeBuilder<ScoreRank> builder)
    {
        builder.HasOne(r => r.Score)
            .WithOne(s => s.ScoreRank)
            .HasForeignKey<ScoreRank>(s => s.ScoreId);
    }
}