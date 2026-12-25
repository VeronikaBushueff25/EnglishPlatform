namespace EnglishPlatform.Users.Contracts;

/// <summary>Подписка Plus для других модулей: открыть функцию или проверить бесплатный лимит.</summary>
public interface IPlusAccess
{
    /// <summary>Plus открыт пользователям (настройка Plus:Enabled). Выключен — бесплатные лимиты не действуют.</summary>
    bool Enabled { get; }

    /// <summary>Действует ли сейчас Plus у пользователя.</summary>
    Task<bool> HasPlusAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>До какого момента действует Plus у тех из <paramref name="userIds"/>, у кого он есть сейчас (для админки).</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ActiveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Все, у кого сейчас Plus (фильтр «Plus» в админке).</summary>
    Task<IReadOnlyList<Guid>> AllActiveAsync(CancellationToken cancellationToken);
}

/// <summary>Ошибка «нужен Plus»: по коду клиент показывает приглашение оформить подписку, а не просто ошибку.</summary>
public static class PlusRequired
{
    public const string Code = "plus.required";
}

/// <summary>Сколько можно без Plus за календарный месяц (UTC).</summary>
public static class PlusLimits
{
    /// <summary>Разборов субтитров (повторный разбор того же файла — например, на другом уровне — не считается).</summary>
    public const int SubtitlesPerMonth = 2;

    /// <summary>Своих текстов для чтения.</summary>
    public const int TextsPerMonth = 3;

    /// <summary>Первый момент текущего месяца — с него считаются бесплатные лимиты.</summary>
    public static DateTimeOffset MonthStart(DateTimeOffset now) => new(now.UtcDateTime.Year, now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero);
}
