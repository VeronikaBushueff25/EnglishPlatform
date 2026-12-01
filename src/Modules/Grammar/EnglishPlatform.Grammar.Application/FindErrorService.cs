using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Grammar.Domain;
using EnglishPlatform.LearningProfiles.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Grammar.Application;

/// <summary>
/// Задание «Найди ошибку». <c>Tokens</c> — слова неправильного предложения (как их показывать кнопками),
/// ошибка — <c>ErrorStart</c>..<c>ErrorStart + ErrorLength - 1</c>, исправление этих слов — <c>Fix</c> (пусто — слово лишнее).
/// </summary>
public sealed record ErrorSentenceDto(
    Guid Id,
    string Level,
    string Category,
    string Wrong,
    string Correct,
    string Explanation,
    string? TopicSlug,
    bool IsActive,
    IReadOnlyList<string> Tokens,
    int ErrorStart,
    int ErrorLength,
    string Fix);

/// <summary>Раунд игры: уровень, под который подобраны задания (по тесту или выбранный), и сами задания.</summary>
public sealed record FindErrorRoundDto(string Level, bool LevelFromTest, IReadOnlyList<ErrorSentenceDto> Items);

public sealed record ErrorSentenceLevelCountDto(string Level, int Count, int Active);

public sealed record SaveErrorSentenceRequest(
    [property: Required, RegularExpression("^(A1|A2|B1|B2|C1|C2)$", ErrorMessage = "Уровень A1–C2")] string Level,
    [property: Required(ErrorMessage = "Укажите тему ошибки"), MaxLength(ErrorSentence.MaxCategoryLength)] string Category,
    [property: Required(ErrorMessage = "Введите предложение с ошибкой"), MaxLength(ErrorSentence.MaxSentenceLength)] string Wrong,
    [property: Required(ErrorMessage = "Введите исправленное предложение"), MaxLength(ErrorSentence.MaxSentenceLength)] string Correct,
    [property: Required(ErrorMessage = "Коротко объясните ошибку"), MaxLength(ErrorSentence.MaxExplanationLength)] string Explanation,
    [property: MaxLength(GrammarTopic.MaxSlugLength)] string? TopicSlug,
    bool IsActive = true) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ErrorSentence.Problem(Wrong ?? string.Empty, Correct ?? string.Empty) is { } problem)
        {
            yield return new ValidationResult(problem, [nameof(Correct)]);
        }
    }

    public ErrorSentenceData ToData() => new(Level, Category, Wrong, Correct, Explanation, TopicSlug, IsActive);
}

public static class FindErrorErrors
{
    public static readonly Error NotFound = Error.NotFound("grammar.error_sentence_not_found", "Задание не найдено");

    public static readonly Error Duplicate = Error.Conflict("grammar.error_sentence_duplicate", "Такое предложение с ошибкой уже есть");

    public static readonly Error UnknownTopic = Error.Validation("grammar.unknown_topic", "Нет темы грамматики с таким идентификатором");
}

/// <summary>«Найди ошибку»: раунды по уровню пользователя и банк заданий для администратора.</summary>
public sealed class FindErrorService(IGrammarDb db, ISkillLevelsReader levels, ICurrentUser currentUser, TimeProvider time)
{
    public const int MaxRound = 20;

    /// <summary>Если теста не было — начинаем с A2: A1 большинству скучно, а ниже не опустимся.</summary>
    public const string DefaultLevel = "A2";

    /// <summary>
    /// Задания на раунд: около 60% — своего уровня, четверть — на ступень ниже (закрепить), остальное — на ступень выше
    /// (тянуться). Если на каком-то уровне не хватает, добираем с соседних.
    /// </summary>
    public async Task<FindErrorRoundDto> RoundAsync(int count, string? level, CancellationToken cancellationToken)
    {
        count = Math.Clamp(count, 1, MaxRound);
        (string target, bool fromTest) = await TargetLevelAsync(level, cancellationToken);
        int index = Array.IndexOf(ErrorSentence.Levels, target);

        List<ErrorSentence> pool = await db.ErrorSentences.AsNoTracking().Where(s => s.IsActive).ToListAsync(cancellationToken);
        Dictionary<string, List<ErrorSentence>> byLevel = pool
            .GroupBy(s => s.Level)
            .ToDictionary(g => g.Key, g => g.OrderBy(_ => Random.Shared.Next()).ToList());

        int same = (int)Math.Ceiling(count * 0.6);
        int below = index > 0 ? (int)Math.Round(count * 0.25) : 0;
        int above = count - same - below;
        var picked = new List<ErrorSentence>();
        Take(target, same);
        if (index > 0)
        {
            Take(ErrorSentence.Levels[index - 1], below);
        }

        if (index < ErrorSentence.Levels.Length - 1)
        {
            Take(ErrorSentence.Levels[index + 1], above);
        }

        // Не хватило — добираем с ближайших уровней.
        foreach (string l in ErrorSentence.Levels.OrderBy(l => Math.Abs(Array.IndexOf(ErrorSentence.Levels, l) - index)))
        {
            Take(l, count - picked.Count);
        }

        return new FindErrorRoundDto(target, fromTest, picked.OrderBy(_ => Random.Shared.Next()).Select(ToDto).ToList());

        void Take(string l, int n)
        {
            if (n <= 0 || !byLevel.TryGetValue(l, out List<ErrorSentence>? list))
            {
                return;
            }

            picked.AddRange(list.Take(n));
            list.RemoveRange(0, Math.Min(n, list.Count));
        }
    }

    public async Task<PagedResult<ErrorSentenceDto>> ListAsync(string? level, string? search, PageRequest page, CancellationToken cancellationToken)
    {
        IQueryable<ErrorSentence> query = db.ErrorSentences.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(level))
        {
            string l = level.Trim().ToUpperInvariant();
            query = query.Where(s => s.Level == l);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim().ToLower();
            query = query.Where(s => s.Wrong.ToLower().Contains(term) || s.Correct.ToLower().Contains(term) || s.Category.ToLower().Contains(term));
        }

        long total = await query.LongCountAsync(cancellationToken);
        List<ErrorSentence> items = await query.OrderBy(s => s.Level).ThenBy(s => s.Category).ThenBy(s => s.Wrong)
            .Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
        return new PagedResult<ErrorSentenceDto>(items.Select(ToDto).ToList(), page.SafePage, page.SafePageSize, total);
    }

    public async Task<IReadOnlyList<ErrorSentenceLevelCountDto>> LevelCountsAsync(CancellationToken cancellationToken)
    {
        var rows = await db.ErrorSentences.AsNoTracking()
            .GroupBy(s => s.Level)
            .Select(g => new { Level = g.Key, Count = g.Count(), Active = g.Count(s => s.IsActive) })
            .ToListAsync(cancellationToken);
        return ErrorSentence.Levels
            .Select(l => rows.FirstOrDefault(r => r.Level == l) is { } r ? new ErrorSentenceLevelCountDto(l, r.Count, r.Active) : new ErrorSentenceLevelCountDto(l, 0, 0))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken) =>
        await db.ErrorSentences.AsNoTracking().Select(s => s.Category).Distinct().OrderBy(c => c).ToListAsync(cancellationToken);

    public async Task<Result<ErrorSentenceDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ErrorSentences.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken) is { } sentence
            ? ToDto(sentence)
            : FindErrorErrors.NotFound;

    public async Task<Result<ErrorSentenceDto>> CreateAsync(SaveErrorSentenceRequest request, CancellationToken cancellationToken)
    {
        if (await CheckAsync(request, null, cancellationToken) is { } error)
        {
            return error;
        }

        var sentence = ErrorSentence.Create(request.ToData(), time.GetUtcNow());
        db.ErrorSentences.Add(sentence);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(sentence);
    }

    public async Task<Result<ErrorSentenceDto>> UpdateAsync(Guid id, SaveErrorSentenceRequest request, CancellationToken cancellationToken)
    {
        ErrorSentence? sentence = await db.ErrorSentences.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (sentence is null)
        {
            return FindErrorErrors.NotFound;
        }

        if (await CheckAsync(request, id, cancellationToken) is { } error)
        {
            return error;
        }

        sentence.Update(request.ToData(), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(sentence);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        ErrorSentence? sentence = await db.ErrorSentences.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (sentence is null)
        {
            return FindErrorErrors.NotFound;
        }

        db.ErrorSentences.Remove(sentence);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public static ErrorSentenceDto ToDto(ErrorSentence s)
    {
        ErrorSpan span = s.Span;
        return new ErrorSentenceDto(
            s.Id, s.Level, s.Category, s.Wrong, s.Correct, s.Explanation, s.TopicSlug, s.IsActive,
            ErrorSentence.Tokens(s.Wrong), span.Start, span.Length, span.Fix);
    }

    /// <summary>Уровень раунда: выбранный в игре, иначе грамматика по тесту, иначе общий уровень теста, иначе A2.</summary>
    private async Task<(string Level, bool FromTest)> TargetLevelAsync(string? requested, CancellationToken cancellationToken)
    {
        string? chosen = requested?.Trim().ToUpperInvariant();
        if (chosen is not null && ErrorSentence.Levels.Contains(chosen))
        {
            return (chosen, false);
        }

        IReadOnlyList<SkillLevelInfo> skills = await levels.GetAsync(currentUser.UserId, cancellationToken);
        string? tested = skills.FirstOrDefault(s => s.Skill == "Grammar")?.Level ?? skills.FirstOrDefault()?.Level;
        return tested is not null && ErrorSentence.Levels.Contains(tested) ? (tested, true) : (DefaultLevel, false);
    }

    private async Task<Error?> CheckAsync(SaveErrorSentenceRequest request, Guid? id, CancellationToken cancellationToken)
    {
        string wrong = ErrorSentence.Normalize(request.Wrong);
        if (await db.ErrorSentences.AnyAsync(s => s.Wrong == wrong && s.Id != id, cancellationToken))
        {
            return FindErrorErrors.Duplicate;
        }

        string? slug = string.IsNullOrWhiteSpace(request.TopicSlug) ? null : request.TopicSlug.Trim().ToLowerInvariant();
        if (slug is not null && !await db.Topics.AnyAsync(t => t.Slug == slug, cancellationToken))
        {
            return FindErrorErrors.UnknownTopic;
        }

        return null;
    }
}
