using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Vocabulary.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlusUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                schema: "vocabulary",
                table: "reading_texts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "owner_id",
                schema: "vocabulary",
                table: "reading_texts",
                type: "uuid",
                nullable: true);

            // У текстов библиотеки дата создания — дата последней правки (раньше её не хранили).
            migrationBuilder.Sql("UPDATE vocabulary.reading_texts SET created_at = updated_at;");

            migrationBuilder.CreateTable(
                name: "plus_usages",
                schema: "vocabulary",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plus_usages", x => new { x.user_id, x.feature, x.key });
                });

            migrationBuilder.CreateIndex(
                name: "ix_reading_texts_owner_id_created_at",
                schema: "vocabulary",
                table: "reading_texts",
                columns: new[] { "owner_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_plus_usages_user_id_used_at",
                schema: "vocabulary",
                table: "plus_usages",
                columns: new[] { "user_id", "used_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plus_usages",
                schema: "vocabulary");

            migrationBuilder.DropIndex(
                name: "ix_reading_texts_owner_id_created_at",
                schema: "vocabulary",
                table: "reading_texts");

            migrationBuilder.DropColumn(
                name: "created_at",
                schema: "vocabulary",
                table: "reading_texts");

            migrationBuilder.DropColumn(
                name: "owner_id",
                schema: "vocabulary",
                table: "reading_texts");
        }
    }
}
