using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReadingTextReads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reading_text_reads",
                schema: "vocabulary",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reading_text_id = table.Column<Guid>(type: "uuid", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reading_text_reads", x => new { x.user_id, x.reading_text_id });
                    table.ForeignKey(
                        name: "fk_reading_text_reads_reading_texts_reading_text_id",
                        column: x => x.reading_text_id,
                        principalSchema: "vocabulary",
                        principalTable: "reading_texts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reading_text_reads_reading_text_id",
                schema: "vocabulary",
                table: "reading_text_reads",
                column: "reading_text_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reading_text_reads",
                schema: "vocabulary");
        }
    }
}
