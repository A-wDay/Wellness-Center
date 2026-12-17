using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellnessCenterManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceDurationRange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DurationRange",
                table: "ServiceOfferings",
                type: "TEXT",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DurationRange",
                table: "ServiceOfferings");
        }
    }
}
