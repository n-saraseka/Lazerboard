using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OsuScoreStats.Migrations
{
    /// <inheritdoc />
    public partial class ProperlyAddModsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mods",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    acronym = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mods", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mod_score",
                columns: table => new
                {
                    mods_id = table.Column<int>(type: "integer", nullable: false),
                    scores_id = table.Column<decimal>(type: "numeric(20,0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mod_score", x => new { x.mods_id, x.scores_id });
                    table.ForeignKey(
                        name: "fk_mod_score_mods_mods_id",
                        column: x => x.mods_id,
                        principalTable: "mods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_mod_score_scores_scores_id",
                        column: x => x.scores_id,
                        principalTable: "scores",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mod_unlisted_score",
                columns: table => new
                {
                    mods_id = table.Column<int>(type: "integer", nullable: false),
                    unlisted_scores_id = table.Column<decimal>(type: "numeric(20,0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mod_unlisted_score", x => new { x.mods_id, x.unlisted_scores_id });
                    table.ForeignKey(
                        name: "fk_mod_unlisted_score_mods_mods_id",
                        column: x => x.mods_id,
                        principalTable: "mods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_mod_unlisted_score_unlisted_scores_unlisted_scores_id",
                        column: x => x.unlisted_scores_id,
                        principalTable: "unlisted_scores",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_mod_score_scores_id",
                table: "mod_score",
                column: "scores_id");

            migrationBuilder.CreateIndex(
                name: "ix_mod_unlisted_score_unlisted_scores_id",
                table: "mod_unlisted_score",
                column: "unlisted_scores_id");

            migrationBuilder.CreateIndex(
                name: "ix_mods_acronym",
                table: "mods",
                column: "acronym",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mod_score");

            migrationBuilder.DropTable(
                name: "mod_unlisted_score");

            migrationBuilder.DropTable(
                name: "mods");
        }
    }
}
