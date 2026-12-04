using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KidEarn.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SyncPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "PayoutRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CustomDailyPayoutLimit",
                table: "Children",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Type",
                table: "PayoutRequests");

            migrationBuilder.DropColumn(
                name: "CustomDailyPayoutLimit",
                table: "Children");
        }
    }
}
