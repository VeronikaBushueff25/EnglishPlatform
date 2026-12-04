using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LexemeFrequency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "frequency",
                schema: "vocabulary",
                table: "lexemes",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.CreateIndex(
                name: "ix_lexemes_frequency",
                schema: "vocabulary",
                table: "lexemes",
                column: "frequency");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_lexemes_frequency",
                schema: "vocabulary",
                table: "lexemes");

            migrationBuilder.DropColumn(
                name: "frequency",
                schema: "vocabulary",
                table: "lexemes");
        }
    }
}
