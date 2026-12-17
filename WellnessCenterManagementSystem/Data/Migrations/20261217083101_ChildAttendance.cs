using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellnessCenterManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChildAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChildRegistrations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    GuardianName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    GuardianPhone = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    RegisteredUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChildRegistrations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuthorizedPickupPersons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ChildRegistrationId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorizedPickupPersons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthorizedPickupPersons_ChildRegistrations_ChildRegistrationId",
                        column: x => x.ChildRegistrationId,
                        principalTable: "ChildRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChildAttendanceRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ChildRegistrationId = table.Column<int>(type: "INTEGER", nullable: false),
                    CheckInUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CheckOutUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AuthorizedPickupPersonId = table.Column<int>(type: "INTEGER", nullable: true),
                    PickedUpByName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChildAttendanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChildAttendanceRecords_AuthorizedPickupPersons_AuthorizedPickupPersonId",
                        column: x => x.AuthorizedPickupPersonId,
                        principalTable: "AuthorizedPickupPersons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChildAttendanceRecords_ChildRegistrations_ChildRegistrationId",
                        column: x => x.ChildRegistrationId,
                        principalTable: "ChildRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuthorizedPickupPersons_ChildRegistrationId",
                table: "AuthorizedPickupPersons",
                column: "ChildRegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_ChildAttendanceRecords_AuthorizedPickupPersonId",
                table: "ChildAttendanceRecords",
                column: "AuthorizedPickupPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChildAttendanceRecords_ChildRegistrationId",
                table: "ChildAttendanceRecords",
                column: "ChildRegistrationId",
                unique: true,
                filter: "\"CheckOutUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChildRegistrations_FullName",
                table: "ChildRegistrations",
                column: "FullName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChildAttendanceRecords");

            migrationBuilder.DropTable(
                name: "AuthorizedPickupPersons");

            migrationBuilder.DropTable(
                name: "ChildRegistrations");
        }
    }
}
