using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Users.Domain;

public enum InterfaceLanguage
{
    Ru,
    En,
}

/// <summary>Произношение английских слов: британское или американское.</summary>
public enum Accent
{
    British,
    American,
}

public enum LearningGoal
{
    Conversation,
    Travel,
    Work,
    Exams,
    Reading,
    MoviesAndSeries,
    Writing,
}

public enum SubscriptionPlan
{
    Free,
    Plus,
}

/// <summary>Профиль и настройки обучения. Ключ совпадает с идентификатором пользователя из Identity.</summary>
public sealed class UserProfile : Entity<Guid>
{
    public const int MinDailyNewWords = 1;
    public const int MaxDailyNewWords = 100;
    public const int MinDailyReviews = 10;
    public const int MaxDailyReviews = 1000;
    public const int MaxDisplayNameLength = 64;

    private UserProfile()
    {
        TimeZone = DefaultTimeZone;
        Goals = [];
    }

    private UserProfile(Guid userId, DateTimeOffset now)
        : base(userId)
    {
        InterfaceLanguage = InterfaceLanguage.Ru;
        Goals = [];
        DailyNewWords = 10;
        DailyReviews = 100;
        TimeZone = DefaultTimeZone;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public static string DefaultTimeZone => "Europe/Moscow";

    public string? DisplayName { get; private set; }

    public InterfaceLanguage InterfaceLanguage { get; private set; }

    public List<LearningGoal> Goals { get; private set; }

    public int DailyNewWords { get; private set; }

    public int DailyReviews { get; private set; }

    /// <summary>Свои новые слова закончились — занятие само добавляет слова своего уровня из общей базы.</summary>
    public bool AutoAddWords { get; private set; } = true;

    public Accent Accent { get; private set; } = Accent.British;

    /// <summary>Часовой пояс IANA: по нему считается, когда начинается новый учебный день.</summary>
    public string TimeZone { get; private set; }

    /// <summary>До какого момента действует Plus (null — не было или отменён). Продлевается от большего из «сейчас» и этой даты.</summary>
    public DateTimeOffset? PlusUntil { get; private set; }

    public bool HasPlus(DateTimeOffset now) => PlusUntil > now;

    public SubscriptionPlan PlanAt(DateTimeOffset now) => HasPlus(now) ? SubscriptionPlan.Plus : SubscriptionPlan.Free;

    /// <summary>Продлить Plus на <paramref name="months"/> месяцев (или на <paramref name="days"/> дней — для пробного периода).</summary>
    public void ExtendPlus(int months, int days, DateTimeOffset now)
    {
        DateTimeOffset from = PlusUntil > now ? PlusUntil.Value : now;
        PlusUntil = from.AddMonths(months).AddDays(days);
        UpdatedAt = now;
    }

    public void CancelPlus(DateTimeOffset now)
    {
        PlusUntil = null;
        UpdatedAt = now;
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Когда пользователь отметил, что поддержал проект (на доверии: оплата идёт через внешний сервис).</summary>
    public DateTimeOffset? SupporterSince { get; private set; }

    public bool IsSupporter => SupporterSince is not null;

    public void MarkSupporter(DateTimeOffset now)
    {
        SupporterSince ??= now;
        UpdatedAt = now;
    }

    public static UserProfile CreateDefault(Guid userId, DateTimeOffset now) => new(userId, now);

    public void UpdateProfile(string? displayName, string timeZone, DateTimeOffset now)
    {
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        TimeZone = timeZone;
        UpdatedAt = now;
    }

    public void UpdateSettings(
        InterfaceLanguage language,
        IEnumerable<LearningGoal> goals,
        int dailyNewWords,
        int dailyReviews,
        DateTimeOffset now,
        bool? autoAddWords = null,
        Accent? accent = null)
    {
        AutoAddWords = autoAddWords ?? AutoAddWords;
        Accent = accent ?? Accent;
        InterfaceLanguage = language;
        Goals = goals.Distinct().Order().ToList();
        DailyNewWords = Math.Clamp(dailyNewWords, MinDailyNewWords, MaxDailyNewWords);
        DailyReviews = Math.Clamp(dailyReviews, MinDailyReviews, MaxDailyReviews);
        UpdatedAt = now;
    }
}
