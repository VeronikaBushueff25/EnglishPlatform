using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Grammar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GrammarPractice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "exercises",
                schema: "grammar",
                table: "grammar_topics",
                type: "jsonb",
                nullable: true);

            // У существующих тем упражнений пока нет — пустой список, а не null (стартовые упражнения допишет инициализатор).
            migrationBuilder.Sql("UPDATE grammar.grammar_topics SET exercises = '[]'::jsonb WHERE exercises IS NULL;");

            migrationBuilder.AddColumn<string>(
                name: "section",
                schema: "grammar",
                table: "grammar_topics",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "topic_progress",
                schema: "grammar",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_score = table.Column<int>(type: "integer", nullable: false),
                    best_score = table.Column<int>(type: "integer", nullable: false),
                    strength = table.Column<int>(type: "integer", nullable: false),
                    questions_answered = table.Column<int>(type: "integer", nullable: false),
                    questions_correct = table.Column<int>(type: "integer", nullable: false),
                    last_practiced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_progress", x => new { x.user_id, x.topic_id });
                    table.ForeignKey(
                        name: "fk_topic_progress_grammar_topics_topic_id",
                        column: x => x.topic_id,
                        principalSchema: "grammar",
                        principalTable: "grammar_topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_topic_progress_topic_id",
                schema: "grammar",
                table: "topic_progress",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_progress_user_id_due_at",
                schema: "grammar",
                table: "topic_progress",
                columns: new[] { "user_id", "due_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "topic_progress",
                schema: "grammar");

            migrationBuilder.DropColumn(
                name: "exercises",
                schema: "grammar",
                table: "grammar_topics");

            migrationBuilder.DropColumn(
                name: "section",
                schema: "grammar",
                table: "grammar_topics");
        }
    }
}
