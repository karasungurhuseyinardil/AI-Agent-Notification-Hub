using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiTaskNotifier.Migrations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddRecordOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TaskRuns_ExternalId",
                table: "TaskRuns");

            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "TaskRuns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "NotificationChannels",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ApiKeys",
                type: "uuid",
                nullable: true);

            BackfillOwnership(migrationBuilder);

            migrationBuilder.CreateIndex(
                name: "IX_TaskRuns_ExternalId_OwnerUserId",
                table: "TaskRuns",
                columns: new[] { "ExternalId", "OwnerUserId" },
                unique: true,
                filter: "\"ExternalId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TaskRuns_OwnerUserId",
                table: "TaskRuns",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_OwnerUserId",
                table: "Notifications",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationChannels_OwnerUserId",
                table: "NotificationChannels",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_OwnerUserId",
                table: "ApiKeys",
                column: "OwnerUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeys_Users_OwnerUserId",
                table: "ApiKeys",
                column: "OwnerUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NotificationChannels_Users_OwnerUserId",
                table: "NotificationChannels",
                column: "OwnerUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Users_OwnerUserId",
                table: "Notifications",
                column: "OwnerUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TaskRuns_Users_OwnerUserId",
                table: "TaskRuns",
                column: "OwnerUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeys_Users_OwnerUserId",
                table: "ApiKeys");

            migrationBuilder.DropForeignKey(
                name: "FK_NotificationChannels_Users_OwnerUserId",
                table: "NotificationChannels");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Users_OwnerUserId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_TaskRuns_Users_OwnerUserId",
                table: "TaskRuns");

            migrationBuilder.DropIndex(
                name: "IX_TaskRuns_ExternalId_OwnerUserId",
                table: "TaskRuns");

            migrationBuilder.DropIndex(
                name: "IX_TaskRuns_OwnerUserId",
                table: "TaskRuns");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_OwnerUserId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_NotificationChannels_OwnerUserId",
                table: "NotificationChannels");

            migrationBuilder.DropIndex(
                name: "IX_ApiKeys_OwnerUserId",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "TaskRuns");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "NotificationChannels");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ApiKeys");

            migrationBuilder.CreateIndex(
                name: "IX_TaskRuns_ExternalId",
                table: "TaskRuns",
                column: "ExternalId",
                unique: true,
                filter: "\"ExternalId\" IS NOT NULL");
        }

        /// <summary>
        /// Yükseltme öncesinde açılmış kayıtları var olan ilk kullanıcıya bağlar ve o
        /// kullanıcıyı yönetici yapar.
        /// </summary>
        /// <remarks>
        /// Backfill olmasaydı eski görevler sahipsiz kalır, sahiplik filtresi devreye
        /// girdiği anda oturum açan kullanıcı kendi geçmişini göremezdi. Buluta alınmış
        /// kurulumun tek gerçek yükseltme yolu bu migration'dan geçiyor.
        /// </remarks>
        private static void BackfillOwnership(MigrationBuilder migrationBuilder)
        {
            const string FirstUser = "SELECT \"Id\" FROM \"Users\" ORDER BY \"CreatedAt\" LIMIT 1";

            foreach (var table in new[] { "TaskRuns", "ApiKeys", "NotificationChannels", "Notifications" })
            {
                migrationBuilder.Sql(
                    $"""
                     UPDATE "{table}"
                     SET "OwnerUserId" = ({FirstUser})
                     WHERE "OwnerUserId" IS NULL AND EXISTS (SELECT 1 FROM "Users");
                     """);
            }

            // Yükseltmede tek kullanıcı vardı ve panelin tüm yetkisi ondaydı; rol alanı
            // eklenirken varsayılan Member'a düşerse kimse kullanıcı yönetemez hâle gelir.
            migrationBuilder.Sql(
                $"""
                 UPDATE "Users" SET "Role" = 1 WHERE "Id" = ({FirstUser});
                 """);
        }
    }
}
