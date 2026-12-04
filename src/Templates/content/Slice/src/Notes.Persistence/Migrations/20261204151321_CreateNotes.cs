using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Meadowlark.Starling.Notes.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204151321_CreateNotes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "notes");

        migrationBuilder.CreateTable(
            name: "notes",
            schema: "notes",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notes", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_notes_author_written_at_id",
            schema: "notes",
            table: "notes",
            columns: new[] { "author", "written_at", "id" },
            descending: new[] { false, true, true });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notes",
            schema: "notes");
    }
}
