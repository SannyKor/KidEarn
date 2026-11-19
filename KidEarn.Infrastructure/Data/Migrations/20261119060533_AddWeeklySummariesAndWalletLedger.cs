using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KidEarn.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklySummariesAndWalletLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_ChildId",
                table: "WalletTransactions");

            migrationBuilder.AddColumn<DateOnly>(
                name: "AccrualDate",
                table: "WalletTransactions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BalanceAfter",
                table: "WalletTransactions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "CurrentPeriodStartDate",
                table: "Children",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastDailyAccrualDate",
                table: "Children",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<decimal>(
                name: "NextWeekProjectedMultiplier",
                table: "Children",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 1.00m);

            migrationBuilder.CreateTable(
                name: "WeeklySummaries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ChildId = table.Column<int>(type: "int", nullable: false),
                    WeekStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WeekEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    GradesCount = table.Column<int>(type: "int", nullable: false),
                    EarnedMultiplier = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SnapshotDailyBaseAllowance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeeklySummaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WeeklySummaries_Children_ChildId",
                        column: x => x.ChildId,
                        principalTable: "Children",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_ChildId_AccrualDate",
                table: "WalletTransactions",
                columns: new[] { "ChildId", "AccrualDate" },
                unique: true,
                filter: "[AccrualDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklySummaries_ChildId_WeekStartDate",
                table: "WeeklySummaries",
                columns: new[] { "ChildId", "WeekStartDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WeeklySummaries");

            migrationBuilder.DropIndex(
                name: "IX_WalletTransactions_ChildId_AccrualDate",
                table: "WalletTransactions");

            migrationBuilder.DropColumn(
                name: "AccrualDate",
                table: "WalletTransactions");

            migrationBuilder.DropColumn(
                name: "BalanceAfter",
                table: "WalletTransactions");

            migrationBuilder.DropColumn(
                name: "CurrentPeriodStartDate",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "LastDailyAccrualDate",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "NextWeekProjectedMultiplier",
                table: "Children");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_ChildId",
                table: "WalletTransactions",
                column: "ChildId");
        }
    }
}
