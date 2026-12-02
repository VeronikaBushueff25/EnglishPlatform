using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.Vocabulary.Contracts;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application;

/// <summary>
/// Новые слова из общей базы. Порядок — чем полезнее слово сейчас: сначала самые употребительные слова своего уровня
/// (их встретишь в любом тексте), слова из тем ваших целей — чуть раньше, следующий уровень — когда частые слова
/// своего уже взяты, но самые ходовые слова следующего уровня — раньше редких своего. Небольшой личный разброс,
/// чтобы у всех не было одинакового набора, но у одного человека порядок стабилен.
/// </summary>
public sealed class StarterWords(IVocabularyDb db, IEventBus eventBus, IWordFrequency frequency, TimeProvider time) : IStarterWords
{
    public async Task<StarterWordsResult> AddAsync(
        Guid userId,
        IReadOnlyCollection<string> levels,
        IReadOnlyCollection<string> preferredCategorySlugs,
        int limit,
        CancellationToken cancellationToken)
    {
        List<CefrLevel> wanted = levels
            .Select(l => Enum.TryParse(l, ignoreCase: true, out CefrLevel level) ? level : (CefrLevel?)null)
            .Where(l => l is not null)
            .Select(l => l!.Value)
            .Distinct()
            .ToList();
        if (wanted.Count == 0 || limit <= 0)
        {
            return new StarterWordsResult(0, 0);
        }

        List<string> slugs = preferredCategorySlugs.Select(TextNormalizer.Normalize).ToList();
        HashSet<Guid> preferred = (await db.Categories.AsNoTracking()
                .Where(c => slugs.Contains(c.Slug))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var mine = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId)
            .Select(w => new { w.LexemeId, w.NormalizedText })
            .ToListAsync(cancellationToken);
        HashSet<Guid> ownLexemes = mine.Where(w => w.LexemeId != null).Select(w => w.LexemeId!.Value).ToHashSet();
        HashSet<string> ownTexts = mine.Select(w => w.NormalizedText).ToHashSet();

        List<Lexeme> candidates = (await db.Lexemes.AsNoTracking()
                .Where(l => l.Level != null && wanted.Contains(l.Level.Value))
                .ToListAsync(cancellationToken))
            .Where(l => !ownLexemes.Contains(l.Id) && !ownTexts.Contains(l.NormalizedText))
            .ToList();

        CefrLevel own = wanted.Min();
        List<Lexeme> chosen = candidates
            .DistinctBy(l => l.NormalizedText)
            .OrderByDescending(l => Usefulness(l, own, preferred, userId))
            .ThenBy(l => l.NormalizedText)
            .Take(limit)
            .ToList();

        DateTimeOffset now = time.GetUtcNow();
        List<UserWord> words = chosen.Select(l => UserWord.FromLexeme(userId, l, Lexeme.DefaultLanguage, now)).ToList();
        db.UserWords.AddRange(words);
        await db.SaveChangesAsync(cancellationToken);
        foreach (UserWord word in words)
        {
            await eventBus.PublishAsync(new UserWordAdded(userId, word.Id, now, ByUser: false), cancellationToken);
        }

        return new StarterWordsResult(words.Count, candidates.Count);
    }

    /// <summary>Штраф за ступень выше своей: частое слово следующего уровня идёт раньше редкого своего.</summary>
    public const double NextLevelPenalty = 0.7;

    /// <summary>Бонус словам из тем целей (путешествия, работа…).</summary>
    public const double GoalBonus = 0.4;

    /// <summary>Чем больше — тем раньше учить: частотность (Zipf) + цели − ступени выше своей ± личный разброс до 0,15.</summary>
    public double Usefulness(Lexeme lexeme, CefrLevel own, IReadOnlySet<Guid> preferredCategories, Guid userId)
    {
        double score = WordFrequencies.Of(frequency, lexeme.Text);
        if (lexeme.CategoryIds.Any(preferredCategories.Contains))
        {
            score += GoalBonus;
        }

        if (lexeme.Level is { } level && level > own)
        {
            score -= NextLevelPenalty * (level - own);
        }

        return score + Jitter(userId, lexeme.Id);
    }

    /// <summary>Стабильный для пары «пользователь — слово» разброс в ±0,15.</summary>
    private static double Jitter(Guid userId, Guid lexemeId)
    {
        int hash = HashCode.Combine(userId.GetHashCode(), lexemeId.GetHashCode());
        return ((hash & 0xFFFF) / 65535.0 - 0.5) * 0.3;
    }
}
