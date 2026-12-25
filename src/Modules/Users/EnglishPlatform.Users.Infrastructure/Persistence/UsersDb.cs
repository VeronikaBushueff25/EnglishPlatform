using EnglishPlatform.BuildingBlocks.Infrastructure.Persistence;
using EnglishPlatform.Users.Application;
using EnglishPlatform.Users.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnglishPlatform.Users.Infrastructure.Persistence;

public sealed class UsersDb(DbContextOptions<UsersDb> options) : ModuleDbContext(options), IUsersDb
{
    public const string SchemaName = "users";

    public override string Schema => SchemaName;

    public DbSet<UserProfile> Profiles => Set<UserProfile>();

    public DbSet<PlusGrant> Grants => Set<PlusGrant>();

    public DbSet<PlusPromoCode> PromoCodes => Set<PlusPromoCode>();

    public DbSet<PlusPromoRedemption> PromoRedemptions => Set<PlusPromoRedemption>();
}

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> profile)
    {
        profile.ToTable("user_profiles");
        profile.HasKey(p => p.Id);
        profile.Property(p => p.Id).HasColumnName("user_id").ValueGeneratedNever();
        profile.Property(p => p.DisplayName).HasMaxLength(UserProfile.MaxDisplayNameLength);
        profile.Property(p => p.InterfaceLanguage).HasConversion<string>().HasMaxLength(8);
        profile.Property(p => p.Accent).HasConversion<string>().HasMaxLength(16);
        profile.HasIndex(p => p.PlusUntil);
        profile.Property(p => p.TimeZone).HasMaxLength(64);

        // Цели храним массивом строк PostgreSQL: так их видно в базе и легко расширять.
        profile.PrimitiveCollection(p => p.Goals).ElementType(e => e.HasConversion<string>());
    }
}

internal sealed class PlusGrantConfiguration : IEntityTypeConfiguration<PlusGrant>
{
    public void Configure(EntityTypeBuilder<PlusGrant> grant)
    {
        grant.ToTable("plus_grants");
        grant.HasKey(g => g.Id);
        grant.Property(g => g.Id).ValueGeneratedNever();
        grant.Property(g => g.Source).HasConversion<string>().HasMaxLength(16);
        grant.Property(g => g.Note).HasMaxLength(PlusGrant.MaxNoteLength);
        grant.HasIndex(g => new { g.UserId, g.CreatedAt });
    }
}

internal sealed class PlusPromoCodeConfiguration : IEntityTypeConfiguration<PlusPromoCode>
{
    public void Configure(EntityTypeBuilder<PlusPromoCode> code)
    {
        code.ToTable("plus_promo_codes");
        code.HasKey(c => c.Id);
        code.Property(c => c.Id).ValueGeneratedNever();
        code.Property(c => c.Code).HasMaxLength(PlusPromoCode.MaxCodeLength);
        code.HasIndex(c => c.Code).IsUnique();
        code.Property(c => c.Note).HasMaxLength(PlusGrant.MaxNoteLength);

        // Счётчик использований растёт одновременно у разных пользователей — без версии строки два ввода дали бы +1.
        code.Property(c => c.Uses).IsConcurrencyToken();
    }
}

internal sealed class PlusPromoRedemptionConfiguration : IEntityTypeConfiguration<PlusPromoRedemption>
{
    public void Configure(EntityTypeBuilder<PlusPromoRedemption> redemption)
    {
        redemption.ToTable("plus_promo_redemptions");
        redemption.HasKey(r => new { r.PromoCodeId, r.UserId });
    }
}
