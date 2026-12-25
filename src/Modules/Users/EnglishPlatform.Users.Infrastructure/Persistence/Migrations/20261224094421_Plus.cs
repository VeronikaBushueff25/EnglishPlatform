using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnglishPlatform.Users.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Plus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Тариф больше не хранится: Plus действует, пока plus_until в будущем. У всех был Free.
            migrationBuilder.DropColumn(
                name: "plan",
                schema: "users",
                table: "user_profiles");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "plus_until",
                schema: "users",
                table: "user_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "plus_grants",
                schema: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    months = table.Column<int>(type: "integer", nullable: false),
                    days = table.Column<int>(type: "integer", nullable: false),
                    until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    granted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    promo_code_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plus_grants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "plus_promo_codes",
                schema: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    days = table.Column<int>(type: "integer", nullable: false),
                    max_uses = table.Column<int>(type: "integer", nullable: false),
                    uses = table.Column<int>(type: "integer", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plus_promo_codes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "plus_promo_redemptions",
                schema: "users",
                columns: table => new
                {
                    promo_code_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    redeemed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plus_promo_redemptions", x => new { x.promo_code_id, x.user_id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_user_profiles_plus_until",
                schema: "users",
                table: "user_profiles",
                column: "plus_until");

            migrationBuilder.CreateIndex(
                name: "ix_plus_grants_user_id_created_at",
                schema: "users",
                table: "plus_grants",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_plus_promo_codes_code",
                schema: "users",
                table: "plus_promo_codes",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plus_grants",
                schema: "users");

            migrationBuilder.DropTable(
                name: "plus_promo_codes",
                schema: "users");

            migrationBuilder.DropTable(
                name: "plus_promo_redemptions",
                schema: "users");

            migrationBuilder.DropIndex(
                name: "ix_user_profiles_plus_until",
                schema: "users",
                table: "user_profiles");

            migrationBuilder.DropColumn(
                name: "plus_until",
                schema: "users",
                table: "user_profiles");

            migrationBuilder.AddColumn<string>(
                name: "plan",
                schema: "users",
                table: "user_profiles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");
        }
    }
}
