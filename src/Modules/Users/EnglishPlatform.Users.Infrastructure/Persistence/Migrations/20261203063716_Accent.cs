using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Users.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Accent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "accent",
                schema: "users",
                table: "user_profiles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                // У всех, кто уже учится, — британское произношение, как было.
                defaultValue: "British");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "accent",
                schema: "users",
                table: "user_profiles");
        }
    }
}
