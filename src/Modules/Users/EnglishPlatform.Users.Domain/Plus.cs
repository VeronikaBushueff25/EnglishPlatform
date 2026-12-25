using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Users.Domain;

/// <summary>Откуда взялся Plus: включил администратор (после оплаты по ссылке) или пользователь ввёл промокод.</summary>
public enum PlusSource
{
    Admin,
    Promo,
    Cancel,
}

/// <summary>
/// Запись журнала Plus: кто, на сколько и почему продлил или отменил подписку. Только дописывается — по журналу видно
/// историю оплат пользователя и сколько раз использован промокод.
/// </summary>
public sealed class PlusGrant : Entity<Guid>
{
    public const int MaxNoteLength = 200;

    private PlusGrant()
    {
    }

    public PlusGrant(Guid userId, PlusSource source, int months, int days, DateTimeOffset? until, string? note, Guid? grantedBy, Guid? promoCodeId, DateTimeOffset now)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        Source = source;
        Months = months;
        Days = days;
        Until = until;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        GrantedBy = grantedBy;
        PromoCodeId = promoCodeId;
        CreatedAt = now;
    }

    public Guid UserId { get; private set; }

    public PlusSource Source { get; private set; }

    public int Months { get; private set; }

    public int Days { get; private set; }

    /// <summary>До какого момента стал действовать Plus после этой записи (null — отменён).</summary>
    public DateTimeOffset? Until { get; private set; }

    /// <summary>Пометка администратора: «Boosty, 299 ₽», «тестировщик».</summary>
    public string? Note { get; private set; }

    public Guid? GrantedBy { get; private set; }

    public Guid? PromoCodeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}

/// <summary>Промокод на Plus: сколько дней даёт, сколько раз можно ввести, до какого числа действует. Один пользователь — один раз.</summary>
public sealed class PlusPromoCode : Entity<Guid>
{
    public const int MinCodeLength = 4;
    public const int MaxCodeLength = 32;
    public const int MaxDays = 366;
    public const int MaxUsesLimit = 100_000;

    private PlusPromoCode()
    {
        Code = string.Empty;
    }

    public PlusPromoCode(string code, int days, int maxUses, DateTimeOffset? expiresAt, string? note, DateTimeOffset now)
        : base(Guid.CreateVersion7())
    {
        Code = Normalize(code);
        Days = days;
        MaxUses = maxUses;
        ExpiresAt = expiresAt;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        IsActive = true;
        CreatedAt = now;
    }

    /// <summary>Код в верхнем регистре без пробелов: пользователь может ввести «owl plus» как «OWLPLUS».</summary>
    public string Code { get; private set; }

    public int Days { get; private set; }

    public int MaxUses { get; private set; }

    public int Uses { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public string? Note { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static string Normalize(string code) =>
        new string(code.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();

    public bool CanBeUsed(DateTimeOffset now) => IsActive && Uses < MaxUses && (ExpiresAt is null || ExpiresAt > now);

    public void Use() => Uses++;

    public void SetActive(bool active) => IsActive = active;
}

/// <summary>Кто какой промокод ввёл — чтобы один код нельзя было ввести дважды.</summary>
public sealed class PlusPromoRedemption
{
    private PlusPromoRedemption()
    {
    }

    public PlusPromoRedemption(Guid promoCodeId, Guid userId, DateTimeOffset now)
    {
        PromoCodeId = promoCodeId;
        UserId = userId;
        RedeemedAt = now;
    }

    public Guid PromoCodeId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset RedeemedAt { get; private set; }
}
