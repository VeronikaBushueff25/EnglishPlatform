using System.ComponentModel.DataAnnotations;
using EnglishPlatform.Analytics.Contracts;
using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.Grammar.Contracts;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Grammar.Domain;
using EnglishPlatform.LearningProfiles.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Grammar.Application;

/// <summary>Вопрос тренировки: варианты уже перемешаны, <c>Correct</c> — номер верного.</summary>
public sealed record GrammarQuestionDto(
    string TopicSlug,
    string TopicTitle,
    string Prompt,
    IReadOnlyList<string> Options,
    int Correct,
    string? Explanation);

public sealed record GrammarPracticeDto(string Title, IReadOnlyList<GrammarQuestionDto> Questions);

public sealed record GrammarTopicProgressDto(
    string Slug,
    TopicStatus Status,
    int Attempts,
    int LastScore,
    int BestScore,
    int Strength,
    DateTimeOffset? DueAt);

public sealed record GrammarTopicCardDto(
    Guid Id,
    string Slug,
    string Title,
    string? Level,
    string? Section,
    string Summary,
    int ExerciseCount,
    GrammarTopicProgressDto Progress);

/// <summary>Тема, которую стоит потренировать, и почему.</summary>
public sealed record GrammarSuggestionDto(string Slug, string Title, string? Level, string Reason);

public sealed record GrammarOverviewDto(
    string Level,
    bool LevelFromTest,
    int Total,
    int Started,
    int Mastered,
    int Due,
    IReadOnlyList<GrammarSuggestionDto> Recommended,
    IReadOnlyList<GrammarTopicCardDto> Topics);

public sealed record GrammarTopicResult(
    [property: Required, MaxLength(GrammarTopic.MaxSlugLength)] string Slug,
    [property: Range(0, 50)] int Correct,
    [property: Range(1, 50)] int Total);

public sealed record SubmitGrammarPracticeRequest(
    [property: Required, MinLength(1), MaxLength(10)] IReadOnlyList<GrammarTopicResult> Results) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (GrammarTopicResult result in Results ?? [])
        {
            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(result, new ValidationContext(result), results, validateAllProperties: true))
            {
                foreach (ValidationResult error in results)
                {
                    yield return new ValidationResult(error.ErrorMessage, [nameof(Results)]);
                }
            }
            else if (result.Correct > result.Total)
            {
                yield return new ValidationResult("Верных ответов больше, чем вопросов", [nameof(Results)]);
            }
        }
    }
}

/// <summary>
/// Тренировка грамматики: вопросы по теме и смешанные, прогресс с интервальным повторением и рекомендации
/// «что потренировать» — по сроку повторения, прошлым результатам, уровню пользователя и его частым ошибкам в занятиях.
/// </summary>
public sealed class GrammarPractice(
    IGrammarDb db,
    ISkillLevelsReader levels,
    IWeaknessReader weaknesses,
    ICurrentUser currentUser,
    IEventBus eventBus,
    TimeProvider time)
{
    public const int DefaultCount = 10;
    public const int MaxCount = 20;
    public const int Recommendations = 3;

    /// <summary>Ошибки этого типа — заметная доля ответов (и ответов достаточно, чтобы доле верить).</summary>
    public const double WeakTagShare = 0.05;
    public const int MinAnswersForWeakness = 20;

    private const string DefaultLevel = "A2";

    public async Task<GrammarOverviewDto> OverviewAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        List<GrammarTopic> topics = await db.Topics.AsNoTracking().OrderBy(t => t.SortOrder).ThenBy(t => t.Title).ToListAsync(cancellationToken);
        Dictionary<Guid, TopicProgress> progress = await ProgressAsync(cancellationToken);
        (string level, bool fromTest) = await LevelAsync(cancellationToken);
        Dictionary<Guid, string> weak = await WeakTopicsAsync(cancellationToken);

        List<GrammarTopicCardDto> cards = topics
            .Select(t => new GrammarTopicCardDto(t.Id, t.Slug, t.Title, t.Level, t.Section, t.Summary, t.Exercises.Count, ToDto(t.Slug, progress.GetValueOrDefault(t.Id), now)))
            .ToList();

        List<GrammarSuggestionDto> recommended = topics
            .Where(t => t.Exercises.Count > 0)
            .Select(t => (Topic: t, Pick: Score(t, progress.GetValueOrDefault(t.Id), level, weak.GetValueOrDefault(t.Id), now)))
            .Where(x => x.Pick.Score > 0)
            .OrderByDescending(x => x.Pick.Score)
            .ThenBy(x => x.Topic.SortOrder)
            .Take(Recommendations)
            .Select(x => new GrammarSuggestionDto(x.Topic.Slug, x.Topic.Title, x.Topic.Level, x.Pick.Reason))
            .ToList();

        return new GrammarOverviewDto(
            level,
            fromTest,
            cards.Count,
            cards.Count(c => c.Progress.Status != TopicStatus.New),
            cards.Count(c => c.Progress.Status == TopicStatus.Mastered),
            cards.Count(c => c.Progress.Status == TopicStatus.Due),
            recommended,
            cards);
    }

    public async Task<Result<GrammarTopicProgressDto>> TopicProgressAsync(string slug, CancellationToken cancellationToken)
    {
        GrammarTopic? topic = await FindAsync(slug, cancellationToken);
        if (topic is null)
        {
            return GrammarErrors.TopicNotFound;
        }

        TopicProgress? progress = await db.Progress.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == currentUser.UserId && p.TopicId == topic.Id, cancellationToken);
        return ToDto(topic.Slug, progress, time.GetUtcNow());
    }

    /// <summary>Вопросы по одной теме в случайном порядке.</summary>
    public async Task<Result<GrammarPracticeDto>> TopicAsync(string slug, int? count, CancellationToken cancellationToken)
    {
        GrammarTopic? topic = await FindAsync(slug, cancellationToken);
        if (topic is null)
        {
            return GrammarErrors.TopicNotFound;
        }

        int n = Math.Clamp(count ?? DefaultCount, 1, MaxCount);
        return new GrammarPracticeDto(topic.Title, Shuffle(topic.Exercises).Take(n).Select(e => Question(topic, e)).ToList());
    }

    /// <summary>
    /// Смешанная тренировка: несколько тем вперемешку. Сначала темы, которым пора на повторение, потом незакреплённые,
    /// потом рекомендованные новые. Перемешивание тем заставляет вспоминать правило, а не угадывать по шаблону.
    /// </summary>
    public async Task<GrammarPracticeDto> MixAsync(int? count, CancellationToken cancellationToken)
    {
        int n = Math.Clamp(count ?? DefaultCount + 2, 1, MaxCount);
        DateTimeOffset now = time.GetUtcNow();
        List<GrammarTopic> topics = (await db.Topics.AsNoTracking().ToListAsync(cancellationToken)).Where(t => t.Exercises.Count > 0).ToList();
        Dictionary<Guid, TopicProgress> progress = await ProgressAsync(cancellationToken);
        (string level, _) = await LevelAsync(cancellationToken);
        Dictionary<Guid, string> weak = await WeakTopicsAsync(cancellationToken);

        List<GrammarTopic> chosen = topics
            .Select(t => (Topic: t, Pick: Score(t, progress.GetValueOrDefault(t.Id), level, weak.GetValueOrDefault(t.Id), now)))
            .Where(x => x.Pick.Score > 0)
            .OrderByDescending(x => x.Pick.Score + Random.Shared.Next(10))
            .Take(4)
            .Select(x => x.Topic)
            .ToList();
        if (chosen.Count < 2)
        {
            // Всё усвоено — повторяем усвоенное, самое давнее первым.
            chosen.AddRange(topics.Where(t => !chosen.Contains(t))
                .OrderBy(t => progress.GetValueOrDefault(t.Id)?.LastPracticedAt ?? DateTimeOffset.MinValue)
                .Take(4 - chosen.Count));
        }

        if (chosen.Count == 0)
        {
            return new GrammarPracticeDto("Смешанная тренировка", []);
        }

        int each = (int)Math.Ceiling(n / (double)chosen.Count);
        List<GrammarQuestionDto> questions = chosen
            .SelectMany(t => Shuffle(t.Exercises).Take(each).Select(e => Question(t, e)))
            .OrderBy(_ => Random.Shared.Next())
            .Take(n)
            .ToList();
        return new GrammarPracticeDto("Смешанная тренировка", questions);
    }

    public async Task<Result<IReadOnlyList<GrammarTopicProgressDto>>> SubmitAsync(SubmitGrammarPracticeRequest request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        List<string> slugs = request.Results.Select(r => r.Slug.Trim().ToLowerInvariant()).Distinct().ToList();
        Dictionary<string, GrammarTopic> topics = await db.Topics.AsNoTracking().Where(t => slugs.Contains(t.Slug)).ToDictionaryAsync(t => t.Slug, cancellationToken);
        if (topics.Count != slugs.Count)
        {
            return GrammarErrors.TopicNotFound;
        }

        List<Guid> ids = topics.Values.Select(t => t.Id).ToList();
        Dictionary<Guid, TopicProgress> existing = await db.Progress
            .Where(p => p.UserId == currentUser.UserId && ids.Contains(p.TopicId))
            .ToDictionaryAsync(p => p.TopicId, cancellationToken);

        var updated = new List<GrammarTopicProgressDto>();
        var mastered = new List<GrammarTopic>();
        foreach (IGrouping<string, GrammarTopicResult> group in request.Results.GroupBy(r => r.Slug.Trim().ToLowerInvariant()))
        {
            GrammarTopic topic = topics[group.Key];
            if (!existing.TryGetValue(topic.Id, out TopicProgress? progress))
            {
                progress = TopicProgress.Start(currentUser.UserId, topic.Id);
                db.Progress.Add(progress);
                existing[topic.Id] = progress;
            }

            int total = group.Sum(r => r.Total);
            bool wasMastered = progress.Strength >= TopicProgress.MasteredStrength;
            progress.Record(group.Sum(r => Math.Min(r.Correct, r.Total)), total, now);
            if (!wasMastered && progress.StatusAt(now) == TopicStatus.Mastered)
            {
                mastered.Add(topic);
            }

            updated.Add(ToDto(topic.Slug, progress, now));
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (GrammarTopic topic in mastered)
        {
            await eventBus.PublishAsync(new GrammarTopicMastered(currentUser.UserId, topic.Slug, topic.Title, now), cancellationToken);
        }

        return Result.Success<IReadOnlyList<GrammarTopicProgressDto>>(updated);
    }

    private static (int Score, string Reason) Score(GrammarTopic topic, TopicProgress? progress, string level, string? weakTag, DateTimeOffset now)
    {
        TopicStatus status = progress?.StatusAt(now) ?? TopicStatus.New;
        (int score, string reason) = status switch
        {
            TopicStatus.Mastered => (0, string.Empty),
            TopicStatus.Due => (100 + ((TopicProgress.MaxStrength - progress!.Strength) * 5), "Пора повторить — так правило не забудется"),
            TopicStatus.Learning when progress!.LastScore < TopicProgress.WeakScore => (80, $"В прошлый раз {progress.LastScore}% — стоит закрепить"),
            TopicStatus.Learning => (45, "Ещё тренировка-другая — и тема усвоена"),
            _ => ForLevel(topic.Level, level),
        };

        if (weakTag is not null && status != TopicStatus.Mastered)
        {
            return (score + 60, $"Частая ошибка в ваших занятиях: {weakTag.ToLowerInvariant()}");
        }

        return (score, reason);
    }

    private static (int Score, string Reason) ForLevel(string? topicLevel, string userLevel)
    {
        int user = Array.IndexOf(ErrorSentence.Levels, userLevel);
        int topic = topicLevel is null ? user : Array.IndexOf(ErrorSentence.Levels, topicLevel);
        return (topic - user) switch
        {
            0 => (60, $"Тема вашего уровня {userLevel}"),
            -1 => (55, "Основа для вашего уровня — проверьте, что она уверенная"),
            1 => (35, "Следующая ступень — пора тянуться"),
            < -1 => (25, "Базовая тема — быстро проверьте себя"),
            _ => (5, "Тема на вырост"),
        };
    }

    private async Task<Dictionary<Guid, string>> WeakTopicsAsync(CancellationToken cancellationToken)
    {
        WeaknessProfile profile = await weaknesses.GetAsync(currentUser.UserId, cancellationToken);
        if (profile.TotalAnswers < MinAnswersForWeakness)
        {
            return [];
        }

        List<ErrorTagInfo> tags = await db.ErrorTags.AsNoTracking().Where(t => t.TopicId != null).ToListAsync(cancellationToken);
        return tags
            .Where(t => profile.TagShare(t.Code) >= WeakTagShare)
            .OrderByDescending(t => profile.TagShare(t.Code))
            .GroupBy(t => t.TopicId!.Value)
            .ToDictionary(g => g.Key, g => g.First().Title);
    }

    private async Task<Dictionary<Guid, TopicProgress>> ProgressAsync(CancellationToken cancellationToken) =>
        await db.Progress.AsNoTracking().Where(p => p.UserId == currentUser.UserId).ToDictionaryAsync(p => p.TopicId, cancellationToken);

    private async Task<(string Level, bool FromTest)> LevelAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<SkillLevelInfo> skills = await levels.GetAsync(currentUser.UserId, cancellationToken);
        string? tested = skills.FirstOrDefault(s => s.Skill == "Grammar")?.Level ?? skills.FirstOrDefault()?.Level;
        return tested is not null && ErrorSentence.Levels.Contains(tested) ? (tested, true) : (DefaultLevel, false);
    }

    private async Task<GrammarTopic?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        string key = slug.Trim().ToLowerInvariant();
        return await db.Topics.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == key, cancellationToken);
    }

    private static GrammarTopicProgressDto ToDto(string slug, TopicProgress? progress, DateTimeOffset now) => progress is null
        ? new GrammarTopicProgressDto(slug, TopicStatus.New, 0, 0, 0, 0, null)
        : new GrammarTopicProgressDto(slug, progress.StatusAt(now), progress.Attempts, progress.LastScore, progress.BestScore, progress.Strength, progress.DueAt);

    private static GrammarQuestionDto Question(GrammarTopic topic, GrammarExercise exercise)
    {
        List<string> options = Shuffle(exercise.Options).ToList();
        return new GrammarQuestionDto(topic.Slug, topic.Title, exercise.Prompt, options, options.IndexOf(exercise.Answer), exercise.Explanation);
    }

    private static IEnumerable<T> Shuffle<T>(IEnumerable<T> items) => items.OrderBy(_ => Random.Shared.Next());
}
