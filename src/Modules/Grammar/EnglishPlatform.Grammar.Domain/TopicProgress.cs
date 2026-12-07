namespace EnglishPlatform.Grammar.Domain;

/// <summary>Состояние темы для пользователя.</summary>
public enum TopicStatus
{
    /// <summary>Ещё не тренировал.</summary>
    New,

    /// <summary>Тренировал, но пока не закрепил.</summary>
    Learning,

    /// <summary>Пора повторить: подошёл срок.</summary>
    Due,

    /// <summary>Усвоено: несколько хороших тренировок подряд, срок повторения не подошёл.</summary>
    Mastered,
}

/// <summary>
/// Прогресс пользователя по грамматической теме с интервальным повторением: хорошая тренировка (от 85%) поднимает
/// «силу» темы и отодвигает повторение (1 → 2 → 4 → 8 → 16 → 32 дня), слабая (ниже 60%) — опускает и возвращает тему
/// на следующий день. Так тема вспоминается как раз тогда, когда начинает забываться.
/// </summary>
public sealed class TopicProgress
{
    public const int MaxStrength = 5;
    public const int GoodScore = 85;
    public const int WeakScore = 60;
    public const int MasteredStrength = 3;

    private static readonly int[] IntervalDays = [1, 2, 4, 8, 16, 32];

    private TopicProgress()
    {
    }

    public Guid UserId { get; private set; }

    public Guid TopicId { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>Результат последней тренировки, проценты.</summary>
    public int LastScore { get; private set; }

    public int BestScore { get; private set; }

    /// <summary>0–5: сколько раз подряд тема давалась хорошо (с поправкой на неудачи).</summary>
    public int Strength { get; private set; }

    public int QuestionsAnswered { get; private set; }

    public int QuestionsCorrect { get; private set; }

    public DateTimeOffset LastPracticedAt { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public static TopicProgress Start(Guid userId, Guid topicId) => new() { UserId = userId, TopicId = topicId };

    public void Record(int correct, int total, DateTimeOffset now)
    {
        total = Math.Max(1, total);
        correct = Math.Clamp(correct, 0, total);
        int score = (int)Math.Round(correct * 100.0 / total);

        Attempts++;
        QuestionsAnswered += total;
        QuestionsCorrect += correct;
        LastScore = score;
        BestScore = Math.Max(BestScore, score);
        Strength = score >= GoodScore ? Math.Min(MaxStrength, Strength + 1)
            : score < WeakScore ? Math.Max(0, Strength - 1)
            : Math.Max(1, Strength);

        // Тренировка из пары вопросов (смешанная) — слабый сигнал: срок не отодвигаем дальше 4 дней.
        int days = IntervalDays[Strength];
        if (total < 4)
        {
            days = Math.Min(days, 4);
        }

        LastPracticedAt = now;
        DueAt = now.AddDays(score < WeakScore ? 1 : days);
    }

    public TopicStatus StatusAt(DateTimeOffset now) =>
        Attempts == 0 ? TopicStatus.New
        : DueAt <= now ? TopicStatus.Due
        : Strength >= MasteredStrength && LastScore >= GoodScore - 10 ? TopicStatus.Mastered
        : TopicStatus.Learning;
}
