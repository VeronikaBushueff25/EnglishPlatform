using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Grammar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ErrorSentences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "error_sentences",
                schema: "grammar",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    level = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    wrong = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    correct = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    explanation = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    topic_slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_error_sentences", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_error_sentences_is_active_level",
                schema: "grammar",
                table: "error_sentences",
                columns: new[] { "is_active", "level" });

            migrationBuilder.CreateIndex(
                name: "ix_error_sentences_wrong",
                schema: "grammar",
                table: "error_sentences",
                column: "wrong",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "error_sentences",
                schema: "grammar");
        }
    }
}
