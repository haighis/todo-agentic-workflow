using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Violet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLastNudgeReasonAndConversationType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LastNudgeReason",
                table: "TodoItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Conversations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastNudgeReason",
                table: "TodoItems");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Conversations");
        }
    }
}
