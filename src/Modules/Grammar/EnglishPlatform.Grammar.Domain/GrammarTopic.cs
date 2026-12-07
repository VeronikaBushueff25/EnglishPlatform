using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Grammar.Domain;

/// <summary>Пример к правилу. <c>IsWrong</c> — так говорить нельзя (показывается зачёркнутым рядом с правильным).</summary>
public sealed class GrammarExample(string text, string? translation, bool isWrong)
{
    public string Text { get; private set; } = text;

    public string? Translation { get; private set; } = translation;

    public bool IsWrong { get; private set; } = isWrong;
}

/// <summary>
/// Упражнение к теме: предложение с пропуском «___» и варианты. Первый вариант — верный (при показе варианты
/// перемешиваются). Пояснение показывается после ответа — почему именно так.
/// </summary>
public sealed class GrammarExercise(string prompt, List<string> options, string? explanation)
{
    public const int MaxPromptLength = 300;
    public const int MaxOptionLength = 80;
    public const int MaxExplanationLength = 400;
    public const int MinOptions = 2;
    public const int MaxOptions = 4;

    public string Prompt { get; private set; } = prompt;

    public List<string> Options { get; private set; } = options;

    public string? Explanation { get; private set; } = explanation;

    public string Answer => Options[0];
}

/// <summary>Грамматическая тема: короткое правило для разбора ошибки и подробное объяснение с примерами.</summary>
public sealed class GrammarTopic : Entity<Guid>
{
    public const int MaxSlugLength = 64;
    public const int MaxTitleLength = 128;
    public const int MaxSummaryLength = 600;
    public const int MaxBodyLength = 8000;
    public const int MaxExamples = 20;
    public const int MaxExercises = 60;
    public const int MaxSectionLength = 64;

    private GrammarTopic()
    {
        Slug = string.Empty;
        Title = string.Empty;
        Summary = string.Empty;
        Body = string.Empty;
        Examples = [];
        Exercises = [];
    }

    public string Slug { get; private set; }

    public string Title { get; private set; }

    /// <summary>Уровень CEFR, с которого тема нужна (A1–C2), строкой.</summary>
    public string? Level { get; private set; }

    /// <summary>Правило в двух-трёх предложениях — его показывают сразу после ошибки.</summary>
    public string Summary { get; private set; }

    /// <summary>Подробное объяснение: абзацы через пустую строку.</summary>
    public string Body { get; private set; }

    public List<GrammarExample> Examples { get; private set; }

    /// <summary>Раздел, в котором тема показывается в списке: «Времена», «Модальные глаголы»…</summary>
    public string? Section { get; private set; }

    /// <summary>Упражнения для тренировки темы.</summary>
    public List<GrammarExercise> Exercises { get; private set; }

    public int SortOrder { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static GrammarTopic Create(GrammarTopicData data, DateTimeOffset now)
    {
        var topic = new GrammarTopic { Id = Guid.CreateVersion7() };
        topic.Update(data, now);
        return topic;
    }

    public void Update(GrammarTopicData data, DateTimeOffset now)
    {
        Slug = data.Slug.Trim().ToLowerInvariant();
        Title = data.Title.Trim();
        Level = string.IsNullOrWhiteSpace(data.Level) ? null : data.Level.Trim().ToUpperInvariant();
        Summary = data.Summary.Trim();
        Body = data.Body.Trim().Replace("\r\n", "\n");
        Examples = data.Examples.Where(e => !string.IsNullOrWhiteSpace(e.Text)).Take(MaxExamples).ToList();
        Section = string.IsNullOrWhiteSpace(data.Section) ? null : data.Section.Trim();
        Exercises = (data.Exercises ?? [])
            .Select(e => new GrammarExercise(
                e.Prompt.Trim(),
                e.Options.Select(o => o.Trim()).Where(o => o.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(GrammarExercise.MaxOptions).ToList(),
                string.IsNullOrWhiteSpace(e.Explanation) ? null : e.Explanation.Trim()))
            .Where(e => e.Prompt.Length > 0 && e.Options.Count >= GrammarExercise.MinOptions)
            .Take(MaxExercises)
            .ToList();
        SortOrder = data.SortOrder;
        UpdatedAt = now;
    }

    /// <summary>
    /// Дополнить тему из стартового набора, не трогая правки администратора: раздел и упражнения ставятся,
    /// только если их ещё нет. true — что-то изменилось.
    /// </summary>
    public bool FillMissing(GrammarTopicData data, DateTimeOffset now)
    {
        bool changed = false;
        if (Section is null && !string.IsNullOrWhiteSpace(data.Section))
        {
            Section = data.Section.Trim();
            changed = true;
        }

        if (Exercises.Count == 0 && data.Exercises is { Count: > 0 } exercises)
        {
            Exercises = exercises.Take(MaxExercises).ToList();
            changed = true;
        }

        if (changed)
        {
            UpdatedAt = now;
        }

        return changed;
    }
}

public sealed record GrammarTopicData(
    string Slug,
    string Title,
    string? Level,
    string Summary,
    string Body,
    IReadOnlyList<GrammarExample> Examples,
    int SortOrder,
    string? Section = null,
    IReadOnlyList<GrammarExercise>? Exercises = null);

/// <summary>Тип ошибки из проверки ответа (Typo, Article…) с человеческим названием и ссылкой на тему.</summary>
public sealed class ErrorTagInfo
{
    public const int MaxTitleLength = 64;
    public const int MaxDescriptionLength = 300;

    private ErrorTagInfo()
    {
        Code = string.Empty;
        Title = string.Empty;
        Description = string.Empty;
    }

    public string Code { get; private set; }

    public string Title { get; private set; }

    public string Description { get; private set; }

    public Guid? TopicId { get; private set; }

    public static ErrorTagInfo Create(string code, string title, string description, Guid? topicId) => new()
    {
        Code = code,
        Title = title.Trim(),
        Description = description.Trim(),
        TopicId = topicId,
    };

    public void Update(string title, string description, Guid? topicId)
    {
        Title = title.Trim();
        Description = description.Trim();
        TopicId = topicId;
    }
}
