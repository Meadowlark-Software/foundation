using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Meadowlark.Starling.Host.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207004328_AddSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "sessions",
            schema: "host",
            columns: table => new
            {
                key = table.Column<string>(type: "text", nullable: false),
                person = table.Column<string>(type: "text", nullable: true),
                ticket = table.Column<string>(type: "text", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sessions", x => x.key);
            });

        migrationBuilder.CreateIndex(
            name: "ix_sessions_expires_at",
            schema: "host",
            table: "sessions",
            column: "expires_at");

        migrationBuilder.CreateIndex(
            name: "ix_sessions_person",
            schema: "host",
            table: "sessions",
            column: "person");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "sessions",
            schema: "host");
    }
}
