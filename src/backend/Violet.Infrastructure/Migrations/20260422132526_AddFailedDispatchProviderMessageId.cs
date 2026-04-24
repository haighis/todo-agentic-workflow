using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Violet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFailedDispatchProviderMessageId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProviderMessageId",
                table: "FailedDispatches",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FailedDispatches_ProviderMessageId",
                table: "FailedDispatches",
                column: "ProviderMessageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FailedDispatches_ProviderMessageId",
                table: "FailedDispatches");

            migrationBuilder.DropColumn(
                name: "ProviderMessageId",
                table: "FailedDispatches");
        }
    }
}
