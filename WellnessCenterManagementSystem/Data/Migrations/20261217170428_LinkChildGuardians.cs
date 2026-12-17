using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellnessCenterManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class LinkChildGuardians : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GuardianMemberId",
                table: "ChildRegistrations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                table: "ChildRegistrations",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CheckedInByUserId",
                table: "ChildAttendanceRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckedOutByUserId",
                table: "ChildAttendanceRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChildRegistrations_GuardianMemberId_DateOfBirth_NameKey",
                table: "ChildRegistrations",
                columns: new[] { "GuardianMemberId", "DateOfBirth", "NameKey" },
                unique: true,
                filter: "\"GuardianMemberId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ChildRegistrations_Members_GuardianMemberId",
                table: "ChildRegistrations",
                column: "GuardianMemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChildRegistrations_Members_GuardianMemberId",
                table: "ChildRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_ChildRegistrations_GuardianMemberId_DateOfBirth_NameKey",
                table: "ChildRegistrations");

            migrationBuilder.DropColumn(
                name: "GuardianMemberId",
                table: "ChildRegistrations");

            migrationBuilder.DropColumn(
                name: "NameKey",
                table: "ChildRegistrations");

            migrationBuilder.DropColumn(
                name: "CheckedInByUserId",
                table: "ChildAttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckedOutByUserId",
                table: "ChildAttendanceRecords");
        }
    }
}
