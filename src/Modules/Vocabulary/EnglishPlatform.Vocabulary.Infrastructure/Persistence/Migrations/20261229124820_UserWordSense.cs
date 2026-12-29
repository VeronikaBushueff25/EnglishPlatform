using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserWordSense : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_words_user_id_lexeme_id",
                schema: "vocabulary",
                table: "user_words");

            migrationBuilder.AddColumn<int>(
                name: "sense",
                schema: "vocabulary",
                table: "user_words",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_words_user_id_lexeme_id_sense",
                schema: "vocabulary",
                table: "user_words",
                columns: new[] { "user_id", "lexeme_id", "sense" },
                unique: true,
                filter: "lexeme_id IS NOT NULL")
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_words_user_id_lexeme_id_sense",
                schema: "vocabulary",
                table: "user_words");

            migrationBuilder.DropColumn(
                name: "sense",
                schema: "vocabulary",
                table: "user_words");

            migrationBuilder.CreateIndex(
                name: "ix_user_words_user_id_lexeme_id",
                schema: "vocabulary",
                table: "user_words",
                columns: new[] { "user_id", "lexeme_id" },
                unique: true,
                filter: "lexeme_id IS NOT NULL");
        }
    }
}
