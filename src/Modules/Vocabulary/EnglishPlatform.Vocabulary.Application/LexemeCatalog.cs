using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application;

public interface IVocabularyDb
{
    DbSet<Lexeme> Lexemes { get; }

    DbSet<Category> Categories { get; }

    DbSet<UserWord> UserWords { get; }

    DbSet<ReadingText> ReadingTexts { get; }

    DbSet<ReadingTextRead> ReadingTextReads { get; }

    DbSet<PlusUsage> PlusUsages { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Чтение общей базы лексики и категорий. Отмечает слова, которые уже есть в словаре текущего пользователя.</summary>
public sealed class LexemeCatalog(IVocabularyDb db, ICurrentUser currentUser)
{
    private const int TranslationsInList = 3;

    public async Task<PagedResult<LexemeSummaryDto>> SearchAsync(LexemeFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        IQueryable<Lexeme> query = db.Lexemes.AsNoTracking();

        string key = TextNormalizer.Normalize(filter.Search);
        if (key.Length > 0)
        {
            query = query.Where(l => l.SearchText.Contains(key));
        }

        if (filter.Type is { } type)
        {
            query = query.Where(l => l.Type == type);
        }

        if (filter.NoLevel)
        {
            query = query.Where(l => l.Level == null);
        }
        else if (filter.Level is { } level)
        {
            query = query.Where(l => l.Level == level);
        }

        if (filter.CategoryId is { } categoryId)
        {
            query = query.Where(l => l.CategoryIds.Contains(categoryId));
        }

        long total = await query.LongCountAsync(cancellationToken);

        // При поиске сначала точное совпадение, затем слова, начинающиеся с запроса, затем остальные — внутри групп
        // выбранный порядок. Без поиска — только выбранный порядок (по умолчанию самые употребительные).
        IOrderedQueryable<Lexeme> ordered = key.Length > 0
            ? Sort(query.OrderBy(l => l.NormalizedText == key ? 0 : l.NormalizedText.StartsWith(key) ? 1 : 2), filter.Sort)
            : Sort(query.OrderBy(_ => 0), filter.Sort);

        List<Lexeme> items = await ordered.ThenBy(l => l.Id)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        Dictionary<Guid, MyLexemeWords> mine = await MyWordIdsAsync(items.Select(l => l.Id).ToList(), cancellationToken);

        return new PagedResult<LexemeSummaryDto>(
            items.Select(l => new LexemeSummaryDto(
                    l.Id,
                    l.Text,
                    l.Type,
                    l.PartOfSpeech,
                    l.Transcription,
                    l.Level,
                    l.TranslationsFor(Lexeme.DefaultLanguage).Take(TranslationsInList).ToList(),
                    mine.TryGetValue(l.Id, out MyLexemeWords? my) ? my.FirstId : null))
                .ToList(),
            page.SafePage,
            page.SafePageSize,
            total);
    }

    private static IOrderedQueryable<Lexeme> Sort(IOrderedQueryable<Lexeme> query, LexemeSort sort) => sort switch
    {
        LexemeSort.Alphabet => query.ThenBy(l => l.NormalizedText),
        // Слова без уровня — в конце. Уровень хранится строкой «A1»…«C2», поэтому строковый порядок совпадает с порядком уровней.
        LexemeSort.Level => query.ThenBy(l => l.Level == null).ThenBy(l => l.Level).ThenByDescending(l => l.Frequency).ThenBy(l => l.NormalizedText),
        LexemeSort.Newest => query.ThenByDescending(l => l.CreatedAt),
        _ => query.ThenByDescending(l => l.Frequency).ThenBy(l => l.NormalizedText),
    };

    public async Task<Result<LexemeDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        Lexeme? lexeme = await db.Lexemes.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (lexeme is null)
        {
            return VocabularyErrors.LexemeNotFound;
        }

        List<CategoryRefDto> categories = await db.Categories.AsNoTracking()
            .Where(c => lexeme.CategoryIds.Contains(c.Id))
            .OrderBy(c => c.Name)
            .Select(c => new CategoryRefDto(c.Id, c.Name, c.Slug))
            .ToListAsync(cancellationToken);

        Dictionary<Guid, MyLexemeWords> mine = await MyWordIdsAsync([lexeme.Id], cancellationToken);
        return ToDto(lexeme, categories, mine.GetValueOrDefault(lexeme.Id));
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description, db.Lexemes.Count(l => l.CategoryIds.Contains(c.Id))))
            .ToListAsync(cancellationToken);

    internal static LexemeDto ToDto(Lexeme lexeme, IReadOnlyList<CategoryRefDto> categories, MyLexemeWords? mine) => new(
        lexeme.Id,
        lexeme.Text,
        lexeme.Type,
        lexeme.PartOfSpeech,
        lexeme.Transcription,
        lexeme.Level,
        lexeme.AudioUrl,
        lexeme.Translations.Select(t => new TranslationDto(t.Language, t.Text)).ToList(),
        lexeme.Examples.Select(e => new ExampleDto(e.Text, e.Translation)).ToList(),
        categories,
        mine?.FirstId,
        lexeme.UpdatedAt,
        lexeme.Senses
            .Select(s => new SenseDto(s.Translations, s.PartOfSpeech, s.Hint, s.Example is { } e ? new ExampleDto(e.Text, e.Translation) : null))
            .ToList(),
        mine?.Senses ?? []);

    private Task<Dictionary<Guid, MyLexemeWords>> MyWordIdsAsync(IReadOnlyCollection<Guid> lexemeIds, CancellationToken cancellationToken) =>
        currentUser.IsAuthenticated ? MineAsync(db, currentUser.UserId, lexemeIds, cancellationToken) : Task.FromResult(new Dictionary<Guid, MyLexemeWords>());

    /// <summary>Слова базы в словаре пользователя: первое его слово и какие значения он учит (пусто — слово целиком).</summary>
    internal static async Task<Dictionary<Guid, MyLexemeWords>> MineAsync(IVocabularyDb db, Guid userId, IReadOnlyCollection<Guid> lexemeIds, CancellationToken cancellationToken)
    {
        if (lexemeIds.Count == 0)
        {
            return [];
        }

        var words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && w.LexemeId != null && lexemeIds.Contains(w.LexemeId.Value))
            .OrderBy(w => w.AddedAt)
            .Select(w => new { LexemeId = w.LexemeId!.Value, w.Id, w.Sense })
            .ToListAsync(cancellationToken);
        return words.GroupBy(w => w.LexemeId).ToDictionary(
            g => g.Key,
            g => new MyLexemeWords(g.First().Id, g.Where(w => w.Sense != null).Select(w => w.Sense!.Value).Order().ToList()));
    }
}

/// <summary>Слово базы в словаре пользователя: первое добавленное и номера значений, которые он учит (пусто — слово целиком).</summary>
public sealed record MyLexemeWords(Guid FirstId, IReadOnlyList<int> Senses);
