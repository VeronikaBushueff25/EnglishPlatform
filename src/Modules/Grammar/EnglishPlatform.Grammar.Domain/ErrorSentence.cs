using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Grammar.Domain;

/// <summary>
/// Где ошибка: слова <c>Start</c>..<c>Start + Length - 1</c> неправильного предложения (по пробелам) заменяются на <c>Fix</c>
/// (пустая строка — слово лишнее, его надо убрать).
/// </summary>
public sealed record ErrorSpan(int Start, int Length, string Fix);

/// <summary>
/// Задание «Найди ошибку»: предложение с одной ошибкой и оно же исправленное. Место ошибки не хранится, а вычисляется
/// сравнением двух предложений — администратору достаточно написать оба варианта.
/// </summary>
public sealed class ErrorSentence : Entity<Guid>
{
    public const int MaxSentenceLength = 300;
    public const int MaxCategoryLength = 64;
    public const int MaxExplanationLength = 500;

    /// <summary>Сколько слов подряд может занимать ошибка: больше — это уже другое предложение, а не ошибка.</summary>
    public const int MaxErrorWords = 3;

    public static readonly string[] Levels = ["A1", "A2", "B1", "B2", "C1", "C2"];

    private ErrorSentence()
    {
        Level = string.Empty;
        Category = string.Empty;
        Wrong = string.Empty;
        Correct = string.Empty;
        Explanation = string.Empty;
    }

    public string Level { get; private set; }

    /// <summary>Тема ошибки для подсказки и фильтра: «Present Simple», «Артикли», «Предлоги»…</summary>
    public string Category { get; private set; }

    public string Wrong { get; private set; }

    public string Correct { get; private set; }

    /// <summary>Почему так нельзя — показывается после ответа.</summary>
    public string Explanation { get; private set; }

    /// <summary>Тема грамматики с правилом (необязательно).</summary>
    public string? TopicSlug { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public ErrorSpan Span => Locate(Wrong, Correct) ?? new ErrorSpan(0, 0, string.Empty);

    public static ErrorSentence Create(ErrorSentenceData data, DateTimeOffset now)
    {
        var sentence = new ErrorSentence { Id = Guid.CreateVersion7() };
        sentence.Update(data, now);
        return sentence;
    }

    public void Update(ErrorSentenceData data, DateTimeOffset now)
    {
        Level = data.Level.Trim().ToUpperInvariant();
        Category = data.Category.Trim();
        Wrong = Normalize(data.Wrong);
        Correct = Normalize(data.Correct);
        Explanation = data.Explanation.Trim();
        TopicSlug = string.IsNullOrWhiteSpace(data.TopicSlug) ? null : data.TopicSlug.Trim().ToLowerInvariant();
        IsActive = data.IsActive;
        UpdatedAt = now;
    }

    public static string[] Tokens(string sentence) => sentence.Split((char[])[' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

    public static string Normalize(string sentence) => string.Join(' ', Tokens(sentence));

    /// <summary>
    /// Ошибка = слова, которыми предложения различаются после общего начала и общего конца. null — сравнить нельзя:
    /// предложения совпадают, в исправлении только добавлено слово (нажать не на что) или различий слишком много.
    /// </summary>
    public static ErrorSpan? Locate(string wrong, string correct)
    {
        string[] w = Tokens(wrong);
        string[] c = Tokens(correct);
        int prefix = 0;
        while (prefix < w.Length && prefix < c.Length && w[prefix] == c[prefix])
        {
            prefix++;
        }

        int suffix = 0;
        while (suffix < w.Length - prefix && suffix < c.Length - prefix && w[^(suffix + 1)] == c[^(suffix + 1)])
        {
            suffix++;
        }

        int length = w.Length - prefix - suffix;
        if (length < 1 || length > MaxErrorWords)
        {
            return null;
        }

        return new ErrorSpan(prefix, length, string.Join(' ', c[prefix..(c.Length - suffix)]));
    }

    /// <summary>Почему пару нельзя сохранить (по-русски) или null, если всё в порядке.</summary>
    public static string? Problem(string wrong, string correct)
    {
        string[] w = Tokens(wrong);
        string[] c = Tokens(correct);
        if (w.SequenceEqual(c))
        {
            return "Предложения совпадают — ошибки нет";
        }

        if (Locate(wrong, correct) is not null)
        {
            return null;
        }

        return w.Length < c.Length && Locate(correct, wrong) is { } added && added.Fix.Length == 0
            ? "В исправлении слово только добавлено — на что нажать? Пусть ошибка будет в слове, которое есть в предложении"
            : $"Предложения отличаются больше чем {MaxErrorWords} словами подряд — сделайте одну ошибку";
    }
}

public sealed record ErrorSentenceData(
    string Level,
    string Category,
    string Wrong,
    string Correct,
    string Explanation,
    string? TopicSlug,
    bool IsActive = true);
