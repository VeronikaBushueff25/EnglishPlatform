namespace EnglishPlatform.Vocabulary.Domain;

/// <summary>Функции с бесплатным лимитом в месяц (без Plus).</summary>
public enum PlusFeature
{
    Subtitles,
    OwnText,
}

/// <summary>
/// Использование функции с лимитом: одна запись на пользователя, функцию и ключ. Ключ — то, что считаем одним
/// использованием: месяц и отпечаток файла субтитров (тот же файл на другом уровне не считается), id своего текста
/// (удалённый текст лимит не возвращает).
/// </summary>
public sealed class PlusUsage
{
    public const int MaxKeyLength = 64;

    private PlusUsage()
    {
        Key = string.Empty;
    }

    public PlusUsage(Guid userId, PlusFeature feature, string key, DateTimeOffset usedAt)
    {
        UserId = userId;
        Feature = feature;
        Key = key;
        UsedAt = usedAt;
    }

    public Guid UserId { get; private set; }

    public PlusFeature Feature { get; private set; }

    public string Key { get; private set; }

    public DateTimeOffset UsedAt { get; private set; }
}
