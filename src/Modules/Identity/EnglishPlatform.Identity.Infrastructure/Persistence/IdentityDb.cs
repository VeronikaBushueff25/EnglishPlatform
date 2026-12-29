using EnglishPlatform.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Identity.Infrastructure.Persistence;

public sealed class AppUser : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Заблокирован администратором: войти нельзя, сессии закрыты. null — не заблокирован.</summary>
    public DateTimeOffset? BlockedAt { get; set; }

    /// <summary>Отписался от рассылок по ссылке из письма: обычные рассылки ему не уходят, служебные — да.</summary>
    public DateTimeOffset? UnsubscribedAt { get; set; }
}

/// <summary>Контекст модуля Identity на базе ASP.NET Core Identity, схема identity.</summary>
public sealed class IdentityDb(DbContextOptions<IdentityDb> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<EmailCode> EmailCodes => Set<EmailCode>();

    public DbSet<Mailing> Mailings => Set<Mailing>();

    public DbSet<MailingRecipient> MailingRecipients => Set<MailingRecipient>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        builder.Entity<RefreshToken>(token =>
        {
            token.ToTable("refresh_tokens");
            token.HasKey(t => t.Id);
            token.Property(t => t.Id).ValueGeneratedNever();
            token.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => new { t.UserId, t.ExpiresAt });
            token.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<EmailCode>(code =>
        {
            code.ToTable("email_codes");
            code.HasKey(c => c.Id);
            code.Property(c => c.Id).ValueGeneratedNever();
            code.Property(c => c.Purpose).HasConversion<string>().HasMaxLength(32);
            code.Property(c => c.CodeHash).HasMaxLength(64).IsRequired();
            code.Property(c => c.NewEmail).HasMaxLength(256);
            code.HasIndex(c => new { c.UserId, c.Purpose, c.CreatedAt });
            code.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Mailing>(mailing =>
        {
            mailing.ToTable("mailings");
            mailing.HasKey(m => m.Id);
            mailing.Property(m => m.Id).ValueGeneratedNever();
            mailing.Property(m => m.Subject).HasMaxLength(Mailing.MaxSubjectLength);
            mailing.Property(m => m.Title).HasMaxLength(Mailing.MaxTitleLength);
            mailing.Property(m => m.Body).HasMaxLength(Mailing.MaxBodyLength);
            mailing.Property(m => m.ButtonText).HasMaxLength(Mailing.MaxButtonTextLength);
            mailing.Property(m => m.ButtonUrl).HasMaxLength(Mailing.MaxUrlLength);
            mailing.Property(m => m.Note).HasMaxLength(Mailing.MaxNoteLength);
            mailing.Property(m => m.Audience).HasConversion<string>().HasMaxLength(16);
            mailing.Property(m => m.Status).HasConversion<string>().HasMaxLength(16);
            mailing.Ignore(m => m.Content);
            mailing.HasIndex(m => new { m.Status, m.CreatedAt });
        });

        builder.Entity<MailingRecipient>(recipient =>
        {
            recipient.ToTable("mailing_recipients");
            recipient.HasKey(r => r.Id);
            recipient.Property(r => r.Id).ValueGeneratedNever();
            recipient.Property(r => r.Email).HasMaxLength(256);
            recipient.Property(r => r.Error).HasMaxLength(MailingRecipient.MaxErrorLength);
            recipient.Ignore(r => r.Pending);
            recipient.HasIndex(r => new { r.MailingId, r.SentAt });
            recipient.HasOne<Mailing>().WithMany().HasForeignKey(r => r.MailingId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
    }

    private sealed class UtcConverter()
        : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, DateTimeOffset>(
            v => v.ToUniversalTime(), v => v.ToUniversalTime());
}
