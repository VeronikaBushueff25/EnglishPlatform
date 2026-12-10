using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishPlatform.Vocabulary.Application.Topics;

/// <summary>Откуда брать слова темы. Пустой список — ничего нет; <see cref="DictionaryUnavailableException"/> — источник не ответил.</summary>
public interface ITopicWordSource
{
    /// <summary>Слова и выражения тематической категории Викисловаря (Category:en:…).</summary>
    Task<IReadOnlyList<string>> CategoryMembersAsync(string category, CancellationToken cancellationToken);

    /// <summary>Слова, близкие по смыслу к английскому слову или выражению.</summary>
    Task<IReadOnlyList<string>> RelatedWordsAsync(string seed, CancellationToken cancellationToken);
}

/// <summary>
/// Тема в подсказке. <c>CategoryId</c> — тема уже есть в базе (слов: <c>LexemeCount</c>); <c>CanLoad</c> — можно
/// подгрузить ещё слов из словаря.
/// </summary>
public sealed record TopicSuggestionDto(string Slug, string Name, Guid? CategoryId, int LexemeCount, bool CanLoad);

/// <summary>
/// Подгрузить слова темы: из каталога или уже созданной (<c>Slug</c>) либо по своему запросу (<c>Query</c>).
/// <c>Type</c> и <c>PartOfSpeech</c> — только слова этого типа (фразы, идиомы…) и этой части речи.
/// </summary>
public sealed record LoadTopicRequest(
    [property: MaxLength(Category.MaxSlugLength)] string? Slug,
    [property: MaxLength(TopicWords.MaxQueryLength)] string? Query,
    LexemeType? Type = null,
    PartOfSpeech? PartOfSpeech = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Slug) && string.IsNullOrWhiteSpace(Query))
        {
            yield return new ValidationResult("Выберите тему или напишите свою", [nameof(Query)]);
        }
    }
}

/// <summary>
/// Итог подгрузки. <c>Added</c> — сколько слов добавилось в тему сейчас, <c>Total</c> — сколько в ней всего,
/// <c>HasMore</c> — можно подгрузить ещё.
/// </summary>
public sealed record TopicLoadResultDto(Guid? CategoryId, string Slug, string Name, int Added, int Total, bool HasMore, bool DictionaryUnavailable);

public static class TopicErrors
{
    public static readonly Error NotFound = Error.NotFound("vocabulary.topic_not_found", "Такой темы нет");

    public static readonly Error NotUnderstood = Error.Validation(
        "vocabulary.topic_not_understood", "Не получилось понять тему. Попробуйте другое слово или напишите тему по-английски, например manicure.");

    public static readonly Error CannotLoad = Error.Validation("vocabulary.topic_cannot_load", "Для этой темы словарь слов не подбирает");
}

/// <summary>
/// Слова по темам: подсказки тем (каталог + уже созданные) и подгрузка слов темы в общую базу. Кандидаты берутся из
/// тематических категорий Викисловаря и близких по смыслу слов, сортируются по употребительности; перевод — из
/// внешнего словаря, как при обычном поиске. Каждый вызов добавляет небольшую порцию, чтобы ответ был быстрым.
/// </summary>
public sealed partial class TopicWords(
    IVocabularyDb db,
    DictionaryLookup lookup,
    ITopicWordSource source,
    IWordFrequency frequency,
    IServiceScopeFactory scopes,
    TimeProvider time)
{
    public const int MaxQueryLength = 40;
    public const int MaxSuggestions = 12;

    /// <summary>Сколько слов добавлять за один вызов.</summary>
    public const int BatchSize = 8;

    /// <summary>Своя тема (по запросу) — слаг «q-…» из английского слова, по нему же подгружается ещё.</summary>
    public const string QueryPrefix = "q-";

    /// <summary>Слова реже этого (Zipf) пропускаем: в категориях Викисловаря много редкой и устаревшей лексики.</summary>
    public const double MinFrequency = 2.0;

    /// <summary>Близкие по смыслу слова: берём только первые по близости и не слишком редкие.</summary>
    public const int MaxRelated = 60;

    public const double MinRelatedFrequency = 2.5;

    /// <summary>Сколько близких слов брать в ключи темы для проверки толкований: дальше по списку слишком общие.</summary>
    public const int MaxKeyWords = 100;

    private const int MaxWordsInPhrase = 3;
    private const int Parallelism = 4;
    private static readonly TimeSpan TimeBudget = TimeSpan.FromSeconds(12);

    public async Task<IReadOnlyList<TopicSuggestionDto>> SuggestAsync(string? search, CancellationToken cancellationToken)
    {
        string key = TextNormalizer.Normalize(search);
        var categories = await db.Categories.AsNoTracking()
            .Select(c => new { c.Id, c.Name, c.Slug, Count = db.Lexemes.Count(l => l.CategoryIds.Contains(c.Id)) })
            .ToListAsync(cancellationToken);
        var bySlug = categories.ToDictionary(c => c.Slug, StringComparer.OrdinalIgnoreCase);

        var items = new List<(TopicSuggestionDto Topic, int Rank)>();
        foreach (TopicDefinition topic in TopicCatalog.All)
        {
            var existing = bySlug.GetValueOrDefault(topic.Slug);
            string name = existing?.Name ?? topic.Name;
            int rank = Rank(key, name, [topic.Name, .. topic.Aliases, .. topic.Sources, .. topic.Seeds, topic.Slug]);
            if (rank >= 0 && (topic.CanLoad || existing is { Count: > 0 }))
            {
                items.Add((new TopicSuggestionDto(topic.Slug, name, existing?.Id, existing?.Count ?? 0, topic.CanLoad), rank));
            }
        }

        foreach (var category in categories.Where(c => TopicCatalog.Find(c.Slug) is null))
        {
            bool custom = category.Slug.StartsWith(QueryPrefix, StringComparison.Ordinal);
            int rank = Rank(key, category.Name, [custom ? SeedOf(category.Slug) : category.Slug]);
            if (rank >= 0)
            {
                items.Add((new TopicSuggestionDto(category.Slug, category.Name, category.Id, category.Count, custom), rank));
            }
        }

        return items
            .OrderBy(i => i.Rank)
            .ThenByDescending(i => i.Topic.LexemeCount)
            .ThenBy(i => i.Topic.Name, StringComparer.Create(CultureInfo.GetCultureInfo("ru-RU"), ignoreCase: true))
            .Take(MaxSuggestions)
            .Select(i => i.Topic)
            .ToList();
    }

    /// <param name="batchSize">Сколько слов добавить за вызов; фоновое пополнение из админки берёт порции больше.</param>
    public async Task<Result<TopicLoadResultDto>> LoadAsync(
        LoadTopicRequest request, CancellationToken cancellationToken, int batchSize = BatchSize, TimeSpan? timeBudget = null)
    {
        TimeSpan budget = timeBudget ?? TimeBudget;
        Result<TopicDefinition> resolved = await ResolveAsync(request, cancellationToken);
        if (!resolved.IsSuccess)
        {
            return resolved.Error;
        }

        TopicDefinition topic = resolved.Value;
        if (!topic.CanLoad)
        {
            return TopicErrors.CannotLoad;
        }

        Category? category = await db.Categories.SingleOrDefaultAsync(c => c.Slug == topic.Slug, cancellationToken);
        List<string> candidates;
        HashSet<string> needCheck;
        HashSet<string> keys;
        try
        {
            (candidates, needCheck) = await CandidatesAsync(topic, cancellationToken);
            keys = needCheck.Count > 0 ? await TopicKeysAsync(topic, cancellationToken) : [];
        }
        catch (DictionaryUnavailableException)
        {
            return await ResultAsync(topic, category, 0, hasMore: true, unavailable: true, cancellationToken);
        }

        HashSet<string> inTopic = category is null
            ? []
            : (await db.Lexemes.AsNoTracking()
                .Where(l => l.CategoryIds.Contains(category.Id))
                .Select(l => l.NormalizedText)
                .ToListAsync(cancellationToken)).ToHashSet();
        // Тип виден заранее хотя бы по числу слов: «слово» — одно, фразы и идиомы — несколько.
        List<string> pending = candidates
            .Where(c => !inTopic.Contains(c) && (request.Type is not { } wanted || (wanted == LexemeType.Word) == !c.Contains(' ')))
            .ToList();

        // Слова, которые уже есть в общей базе, добавляются в тему без словаря.
        Dictionary<string, Lexeme> known = (await db.Lexemes
                .Where(l => pending.Contains(l.NormalizedText))
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.NormalizedText)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.NeedsReview).ThenBy(l => l.CreatedAt).First());

        DateTimeOffset now = time.GetUtcNow();
        var stopwatch = Stopwatch.StartNew();
        int added = 0;
        int index = 0;
        bool unavailable = false;
        while (added < batchSize && index < pending.Count && stopwatch.Elapsed < budget)
        {
            List<string> chunk = pending.Skip(index).Take(Parallelism * 2).ToList();
            index += chunk.Count;

            // Словарь нужен и для слов из базы: по нему видно, тематическое ли это значение слова.
            if (!await PrefetchAsync(chunk, cancellationToken) && added == 0 && chunk.All(w => !known.ContainsKey(w)))
            {
                unavailable = true;
                break;
            }

            foreach (string word in chunk)
            {
                if (needCheck.Contains(word) && !IsOnTopic(await EntriesAsync(word, cancellationToken), keys))
                {
                    continue;
                }

                // Только само слово: saw (пила) словарь считает и формой see — see в тему «Инструменты» не нужен.
                Lexeme? lexeme = known.GetValueOrDefault(word)
                    ?? (await lookup.FindOrImportAsync(word, cancellationToken, withExample: false)).Lexemes.FirstOrDefault(l => l.NormalizedText == word);
                if (lexeme is null
                    || (request.Type is { } type && lexeme.Type != type)
                    || (request.PartOfSpeech is { } partOfSpeech && lexeme.PartOfSpeech != partOfSpeech)
                    || !inTopic.Add(lexeme.NormalizedText))
                {
                    continue;
                }

                category ??= await CreateCategoryAsync(topic, cancellationToken);
                lexeme.AddCategory(category.Id, now);
                added++;
                if (added >= batchSize)
                {
                    index -= chunk.Count - chunk.IndexOf(word) - 1;
                    break;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return await ResultAsync(topic, category, added, index < pending.Count, unavailable, cancellationToken);
    }

    /// <summary>
    /// Кандидаты темы: слова категорий Викисловаря и близкие по смыслу к «зёрнам». Без имён собственных и длинных
    /// выражений, только достаточно употребительные — самые частые первыми.
    /// </summary>
    private async Task<(List<string> Words, HashSet<string> NeedCheck)> CandidatesAsync(TopicDefinition topic, CancellationToken cancellationToken)
    {
        var members = new List<string>();
        foreach (string category in topic.Sources)
        {
            members.AddRange(await source.CategoryMembersAsync(category, cancellationToken));
        }

        var related = new List<string>();
        foreach (string seed in topic.Seeds)
        {
            related.Add(seed);
            related.AddRange((await source.RelatedWordsAsync(seed, cancellationToken)).Take(MaxRelated));
        }

        List<string> byFrequency = Clean(members, MinFrequency)
            .OrderByDescending(w => WordFrequencies.Of(frequency, w))
            .ThenBy(w => w, StringComparer.Ordinal)
            .ToList();
        // Близкие по смыслу идут в порядке близости: по частоте наверх всплыли бы общие слова (about, thing).
        List<string> byRelevance = Clean(related, MinRelatedFrequency).ToList();

        var result = new List<string>();
        for (int i = 0; i < Math.Max(byFrequency.Count, byRelevance.Count); i++)
        {
            if (i < byRelevance.Count)
            {
                result.Add(byRelevance[i]);
            }

            if (i < byFrequency.Count)
            {
                result.Add(byFrequency[i]);
            }
        }

        // Слова категорий бывают в теме лишь одним из дальних значений (say — ткань «саржа», spider — сковорода):
        // такие проверяем по толкованию. Близкие по смыслу и так о теме.
        HashSet<string> needCheck = byFrequency.Except(byRelevance).ToHashSet();
        return (result.Distinct().ToList(), needCheck);
    }

    private IEnumerable<string> Clean(IEnumerable<string> words, double minFrequency) =>
        words.Where(w => IsCommonForm(w))
            .Select(TextNormalizer.Normalize)
            .Distinct()
            .Where(w => WordFrequencies.Of(frequency, w) >= minFrequency);

    /// <summary>
    /// Слова темы для проверки толкований: названия категорий, «зёрна» и близкие к ним по смыслу (Datamuse) — в виде основ.
    /// </summary>
    private async Task<HashSet<string>> TopicKeysAsync(TopicDefinition topic, CancellationToken cancellationToken)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string term in topic.Sources.Concat(topic.Seeds))
        {
            foreach (string word in Words(term))
            {
                keys.Add(word);
            }

            foreach (string related in (await source.RelatedWordsAsync(term.ToLowerInvariant(), cancellationToken)).Take(MaxKeyWords))
            {
                if (!related.Contains(' '))
                {
                    keys.Add(Stem(related.ToLowerInvariant()));
                }
            }
        }

        keys.ExceptWith(GlossStopWords);
        return keys;
    }

    /// <summary>
    /// О теме ли слово в первую очередь: в толковании его первых значений есть слово темы (otter — «aquatic mammal»).
    /// say попал в «Ткани» из-за редкого значения «саржа», а толкуется как «to pronounce» — не тема.
    /// </summary>
    public static bool IsOnTopic(IReadOnlyList<DictionaryEntry> entries, IReadOnlySet<string> keys) =>
        entries.Take(2).Any(e => e.MainGlosses is { } glosses && Words(glosses).Any(keys.Contains));

    private static IEnumerable<string> Words(string text) =>
        WordPattern().Matches(text.ToLowerInvariant()).Select(m => Stem(m.Value)).Where(w => !GlossStopWords.Contains(w));

    [GeneratedRegex("[a-z]+")]
    private static partial Regex WordPattern();

    /// <summary>Грубая основа для сравнения: dishes → dish, berries → berry, textiles → textile, cooking → cook.</summary>
    public static string Stem(string word)
    {
        if (word.Length > 4 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        if (word.Length > 4 && word.EndsWith("es", StringComparison.Ordinal) && (word[^3] is 's' or 'x' or 'z' || word.EndsWith("ches", StringComparison.Ordinal) || word.EndsWith("shes", StringComparison.Ordinal)))
        {
            return word[..^2];
        }

        if (word.Length > 3 && word[^1] == 's' && word[^2] is not ('s' or 'u' or 'i'))
        {
            return word[..^1];
        }

        foreach (string suffix in (string[])["ing", "ed"])
        {
            if (word.Length - suffix.Length >= 4 && word.EndsWith(suffix, StringComparison.Ordinal))
            {
                return word[..^suffix.Length];
            }
        }

        return word;
    }

    /// <summary>Слова, которые есть почти в любом толковании, — по ним тему не узнать.</summary>
    private static readonly HashSet<string> GlossStopWords =
    [
        "a", "an", "the", "of", "to", "and", "or", "in", "on", "for", "with", "from", "by", "as", "at", "is", "be", "that",
        "this", "which", "any", "some", "one", "us", "other", "it", "into", "such", "like", "form", "hold", "head", "part",
        "kind", "type", "make", "made", "thing", "small", "larg", "large", "person", "people", "way", "state", "act", "often",
        "especially", "usual", "usually", "hav", "have", "has", "not", "more", "most", "very", "also", "variou", "various",
        "typical", "typically", "something", "someone", "used", "use", "us", "its", "their", "who", "what", "being", "being",
        "certain", "group", "piece", "set", "place", "time", "general", "term", "name", "object", "item", "material",
    ];

    /// <summary>Строчная буква в начале (не имя собственное), только буквы, пробел, дефис и апостроф, до трёх слов.</summary>
    public static bool IsCommonForm(string text) => IsCommonForm(text, MaxWordsInPhrase);

    /// <param name="maxWords">Для идиом из списков Викисловаря — до пяти слов (once in a blue moon).</param>
    public static bool IsCommonForm(string text, int maxWords) =>
        text.Length is >= 2 and <= 40
        && CommonForm().IsMatch(text)
        && text.Split(' ').Length <= maxWords;

    [GeneratedRegex(@"^[a-z][a-z' \-]*[a-z]$")]
    private static partial Regex CommonForm();

    private async Task<IReadOnlyList<DictionaryEntry>> EntriesAsync(string word, CancellationToken cancellationToken)
    {
        using IServiceScope scope = scopes.CreateScope();
        try
        {
            return await scope.ServiceProvider.GetRequiredService<IDictionarySource>().LookupAsync(word, cancellationToken);
        }
        catch (DictionaryUnavailableException)
        {
            return [];
        }
    }

    /// <summary>Заранее и параллельно запрашивает словарь (ответы кешируются в базе). False — словарь не ответил ни разу.</summary>
    private async Task<bool> PrefetchAsync(IReadOnlyList<string> words, CancellationToken cancellationToken)
    {
        int failures = 0;
        await Parallel.ForEachAsync(
            words,
            new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellationToken },
            async (word, token) =>
            {
                using IServiceScope scope = scopes.CreateScope();
                try
                {
                    await scope.ServiceProvider.GetRequiredService<IDictionarySource>().LookupAsync(word, token);
                }
                catch (DictionaryUnavailableException)
                {
                    Interlocked.Increment(ref failures);
                }
            });
        return failures < words.Count;
    }

    private async Task<Result<TopicDefinition>> ResolveAsync(LoadTopicRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Slug))
        {
            string slug = request.Slug.Trim();
            if (TopicCatalog.Find(slug) is { } known)
            {
                return known;
            }

            Category? custom = await db.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Slug == slug.ToLowerInvariant(), cancellationToken);
            return custom is not null && custom.Slug.StartsWith(QueryPrefix, StringComparison.Ordinal)
                ? new TopicDefinition(custom.Slug, custom.Name, [], [SeedOf(custom.Slug)], [])
                : TopicErrors.NotFound;
        }

        string query = TextNormalizer.Clean(request.Query);
        string key = TextNormalizer.Normalize(query);
        if (key.Length < 2 || !key.All(c => char.IsLetter(c) || c is ' ' or '-' or '\''))
        {
            return TopicErrors.NotUnderstood;
        }

        // Тема из каталога под другим названием: «маникюр», «ногти».
        TopicDefinition? match = TopicCatalog.All.FirstOrDefault(t =>
            t.CanLoad && (TextNormalizer.Normalize(t.Name) == key || t.Aliases.Any(a => TextNormalizer.Normalize(a) == key) || t.Seeds.Contains(key)));
        if (match is not null)
        {
            return match;
        }

        string? seed = await EnglishSeedAsync(key, cancellationToken);
        if (seed is null)
        {
            return TopicErrors.NotUnderstood;
        }

        string slugOf = QueryPrefix + string.Join('-', seed.Split([' ', '\''], StringSplitOptions.RemoveEmptyEntries));
        if (slugOf.Length > Category.MaxSlugLength)
        {
            return TopicErrors.NotUnderstood;
        }

        Category? existing = await db.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Slug == slugOf, cancellationToken);
        string name = existing?.Name ?? char.ToUpper(query[0], CultureInfo.GetCultureInfo("ru-RU")) + query[1..];
        return new TopicDefinition(slugOf, name, [], [seed], []);
    }

    /// <summary>Английское слово для поиска близких: сам запрос, если он по-английски, иначе самое частое слово базы с таким переводом.</summary>
    private async Task<string?> EnglishSeedAsync(string key, CancellationToken cancellationToken)
    {
        if (key.All(c => char.IsAsciiLetter(c) || c is ' ' or '-' or '\''))
        {
            return key;
        }

        string middle = "\n" + key + "\n";
        string end = "\n" + key;
        return await db.Lexemes.AsNoTracking()
            .Where(l => l.SearchText.Contains(middle) || l.SearchText.EndsWith(end))
            .OrderByDescending(l => l.Frequency)
            .Select(l => l.NormalizedText)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<Category> CreateCategoryAsync(TopicDefinition topic, CancellationToken cancellationToken)
    {
        string? description = topic.Slug.StartsWith(QueryPrefix, StringComparison.Ordinal) ? $"Слова по теме «{SeedOf(topic.Slug)}»" : null;
        Category category = Category.Create(topic.Name, topic.Slug, description);
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return category;
        }
        catch (DbUpdateException)
        {
            // Эту же тему только что создал другой запрос — берём её.
            db.Categories.Entry(category).State = EntityState.Detached;
            return await db.Categories.SingleAsync(c => c.Slug == topic.Slug, cancellationToken);
        }
    }

    private async Task<Result<TopicLoadResultDto>> ResultAsync(
        TopicDefinition topic, Category? category, int added, bool hasMore, bool unavailable, CancellationToken cancellationToken)
    {
        int total = category is null ? 0 : await db.Lexemes.CountAsync(l => l.CategoryIds.Contains(category.Id), cancellationToken);
        return new TopicLoadResultDto(category?.Id, topic.Slug, category?.Name ?? topic.Name, added, total, hasMore, unavailable);
    }

    private static string SeedOf(string slug) => slug[QueryPrefix.Length..].Replace('-', ' ');

    /// <summary>0 — название начинается с запроса, 1 — какое-то слово названия или синоним, 2 — где угодно; −1 — не подходит.</summary>
    public static int Rank(string key, string name, IEnumerable<string> aliases)
    {
        if (key.Length == 0)
        {
            return 2;
        }

        string title = TextNormalizer.Normalize(name);
        if (title.StartsWith(key, StringComparison.Ordinal))
        {
            return 0;
        }

        List<string> all = [.. aliases.Select(TextNormalizer.Normalize), title];
        if (all.Any(a => a.StartsWith(key, StringComparison.Ordinal) || a.Split(' ', '-').Any(w => w.StartsWith(key, StringComparison.Ordinal))))
        {
            return 1;
        }

        return key.Length >= 3 && all.Any(a => a.Contains(key, StringComparison.Ordinal)) ? 2 : -1;
    }
}
