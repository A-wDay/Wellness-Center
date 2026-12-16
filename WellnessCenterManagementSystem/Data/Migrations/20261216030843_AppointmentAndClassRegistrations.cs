using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellnessCenterManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentAndClassRegistrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequiresMembership",
                table: "ClassOrEvents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ClassRegistrations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MemberId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClassOrEventId = table.Column<int>(type: "INTEGER", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassRegistrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassRegistrations_ClassOrEvents_ClassOrEventId",
                        column: x => x.ClassOrEventId,
                        principalTable: "ClassOrEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassRegistrations_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassRegistrations_ClassOrEventId",
                table: "ClassRegistrations",
                column: "ClassOrEventId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassRegistrations_MemberId_ClassOrEventId",
                table: "ClassRegistrations",
                columns: new[] { "MemberId", "ClassOrEventId" },
                unique: true,
                filter: "\"Status\" = 'Registered'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassRegistrations");

            migrationBuilder.DropColumn(
                name: "RequiresMembership",
                table: "ClassOrEvents");
        }
    }
}
