using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiTaskNotifier.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskCacheTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CacheCreationTokens",
                table: "TaskRuns",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CacheReadTokens",
                table: "TaskRuns",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CacheCreationTokens",
                table: "TaskRuns");

            migrationBuilder.DropColumn(
                name: "CacheReadTokens",
                table: "TaskRuns");
        }
    }
}
