using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OsuScoreStats.Migrations
{
    /// <inheritdoc />
    public partial class AddPeriodicRankingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_scores_date_mode_user_id_is_convert",
                table: "scores",
                columns: new[] { "date", "mode", "user_id", "is_convert" });

            migrationBuilder.CreateIndex(
                name: "ix_scores_date_user_id_is_convert",
                table: "scores",
                columns: new[] { "date", "user_id", "is_convert" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_scores_date_mode_user_id_is_convert",
                table: "scores");

            migrationBuilder.DropIndex(
                name: "ix_scores_date_user_id_is_convert",
                table: "scores");
        }
    }
}
