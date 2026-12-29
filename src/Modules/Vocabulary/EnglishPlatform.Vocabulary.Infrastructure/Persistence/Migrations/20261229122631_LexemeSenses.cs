using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LexemeSenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "senses",
                schema: "vocabulary",
                table: "lexemes",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "senses_checked",
                schema: "vocabulary",
                table: "lexemes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Значений у старых слов пока нет: пустой список, а не null. Значения появятся, когда слово откроют.
            migrationBuilder.Sql("UPDATE vocabulary.lexemes SET senses = '[]' WHERE senses IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "senses",
                schema: "vocabulary",
                table: "lexemes");

            migrationBuilder.DropColumn(
                name: "senses_checked",
                schema: "vocabulary",
                table: "lexemes");
        }
    }
}
