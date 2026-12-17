namespace EnglishPlatform.Pets.Domain;

/// <summary>
/// Праздничное событие: на время события всем питомцам дарится аксессуар, а хозяин один раз видит поздравление.
/// Подарок остаётся навсегда у тех, у кого питомец появился до конца события; кто завёл питомца позже — его не получит.
/// Рисунок аксессуара — на клиенте, поэтому события описаны в коде.
/// </summary>
public sealed record PetEvent(string Key, string Title, string Accessory, string AccessoryLabel, DateTimeOffset Start, DateTimeOffset End)
{
    public bool IsActive(DateTimeOffset now) => now >= Start && now < End;

    /// <summary>Подарок у питомца есть, если событие уже началось, а питомец появился до его конца.</summary>
    public bool Gifted(DateTimeOffset petCreatedAt, DateTimeOffset now) => now >= Start && petCreatedAt < End;
}

public static class PetEvents
{
    public const int MaxKeyLength = 32;

    /// <summary>Новый год 2027: новогодняя шапочка всем питомцам (по Москве с 15 декабря по 14 января включительно).</summary>
    public static readonly PetEvent NewYear2027 = new(
        "new-year-2027",
        "С Новым годом!",
        "santa",
        "Новогодняя шапочка",
        new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.FromHours(3)),
        new DateTimeOffset(2027, 1, 15, 0, 0, 0, TimeSpan.FromHours(3)));

    public static readonly IReadOnlyList<PetEvent> All = [NewYear2027];

    /// <summary>Аксессуары-подарки событий, которые есть у питомца.</summary>
    public static IEnumerable<string> GiftsFor(DateTimeOffset petCreatedAt, DateTimeOffset now) =>
        All.Where(e => e.Gifted(petCreatedAt, now)).Select(e => e.Accessory);

    /// <summary>Идущее сейчас событие, поздравление с которым пользователь ещё не видел.</summary>
    public static PetEvent? Unseen(string? seenEvent, DateTimeOffset now) =>
        All.FirstOrDefault(e => e.IsActive(now) && e.Key != seenEvent);

    public static PetEvent? Find(string key) => All.FirstOrDefault(e => e.Key == key);
}
