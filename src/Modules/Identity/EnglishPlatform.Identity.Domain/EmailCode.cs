using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Identity.Domain;

/// <summary>Для чего код из письма.</summary>
public enum EmailCodePurpose
{
    ConfirmEmail,
    ResetPassword,

    /// <summary>Смена почты: код уходит на новый адрес (<see cref="EmailCode.NewEmail"/>).</summary>
    ChangeEmail,
}

/// <summary>
/// Шестизначный код из письма. В базе только хеш; код действует <see cref="Lifetime"/>, после
/// <see cref="MaxAttempts"/> неверных попыток сгорает — перебрать миллион вариантов не выйдет.
/// Новый код того же назначения гасит старый.
/// </summary>
public sealed class EmailCode : Entity<Guid>
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>Не чаще одного письма в минуту на пользователя и назначение.</summary>
    public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(60);

    private EmailCode()
    {
        CodeHash = string.Empty;
    }

    private EmailCode(Guid userId, EmailCodePurpose purpose, string codeHash, DateTimeOffset now, string? newEmail)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        NewEmail = newEmail;
        Purpose = purpose;
        CodeHash = codeHash;
        CreatedAt = now;
        ExpiresAt = now + Lifetime;
    }

    public Guid UserId { get; private set; }

    public EmailCodePurpose Purpose { get; private set; }

    public string CodeHash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Для смены почты — на какой адрес меняем.</summary>
    public string? NewEmail { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static EmailCode Issue(Guid userId, EmailCodePurpose purpose, string codeHash, DateTimeOffset now, string? newEmail = null) =>
        new(userId, purpose, codeHash, now, newEmail);

    public bool IsActive(DateTimeOffset now) => UsedAt is null && now < ExpiresAt && Attempts < MaxAttempts;

    /// <summary>Проверка кода: верный — код погашен; неверный — минус попытка.</summary>
    public bool TryUse(string codeHash, DateTimeOffset now)
    {
        if (!IsActive(now))
        {
            return false;
        }

        if (!string.Equals(codeHash, CodeHash, StringComparison.Ordinal))
        {
            Attempts++;
            return false;
        }

        UsedAt = now;
        return true;
    }

    /// <summary>Погасить без использования (выдан новый код).</summary>
    public void Cancel(DateTimeOffset now) => UsedAt ??= now;
}
