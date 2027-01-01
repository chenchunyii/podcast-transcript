using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Podcast.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTokenUsageToEpisodeSummaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "input_tokens",
                table: "episode_summaries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "output_tokens",
                table: "episode_summaries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "thought_tokens",
                table: "episode_summaries",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "input_tokens",
                table: "episode_summaries");

            migrationBuilder.DropColumn(
                name: "output_tokens",
                table: "episode_summaries");

            migrationBuilder.DropColumn(
                name: "thought_tokens",
                table: "episode_summaries");
        }
    }
}
