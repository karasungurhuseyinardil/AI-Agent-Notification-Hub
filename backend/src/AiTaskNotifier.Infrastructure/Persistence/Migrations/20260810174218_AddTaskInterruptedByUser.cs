using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiTaskNotifier.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskInterruptedByUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "InterruptedByUser",
                table: "TaskRuns",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InterruptedByUser",
                table: "TaskRuns");
        }
    }
}
