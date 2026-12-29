using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Senses;

/// <summary>Значение при правке в админке: переводы, часть речи, подсказка и пример (по желанию).</summary>
public sealed record SaveSenseRequest(
    [property: Required, MinLength(1, ErrorMessage = "У значения нужен перевод"), MaxLength(LexemeSense.MaxTranslations, ErrorMessage = "Не больше трёх переводов")] IReadOnlyList<string> Translations,
    PartOfSpeech? PartOfSpeech,
    [property: MaxLength(LexemeSense.MaxHintLength)] string? Hint,
    [property: MaxLength(Lexeme.MaxExampleLength)] string? Example,
    [property: MaxLength(Lexeme.MaxExampleLength)] string? ExampleTranslation);

/// <summary>Значения слова целиком, в нужном порядке. Меньше двух — слово однозначное.</summary>
public sealed record SaveSensesRequest([property: Required, MaxLength(Lexeme.MaxSenses, ErrorMessage = "Не больше шести значений")] IReadOnlyList<SaveSenseRequest> Senses);

/// <summary>Подготовка многозначных слов: сколько разобрали сейчас, сколько слов уже годится для практики, сколько ещё в списке.</summary>
public sealed record PrepareSensesResult(int Processed, int Ready, int Remaining);

/// <summary>
/// Раунд практики «Многозначные слова». <c>Meaning</c> — предложение со словом, выбрать значение (варианты — значения слова);
/// <c>Sentence</c> — значение, выбрать предложение, где слово употреблено так (варианты — примеры других значений).
/// <c>Notes</c> — переводы вариантов-предложений, <c>Translation</c> — перевод предложения: показываются после ответа.
/// </summary>
public sealed record SenseRoundDto(
    string Kind,
    Guid LexemeId,
    string Word,
    string? Sentence,
    string? Highlight,
    string? Meaning,
    IReadOnlyList<string> Options,
    IReadOnlyList<string?> Notes,
    int Correct,
    string? Translation);

/// <summary>
/// Значения многозначных слов: правка в админке (с пересчётом номеров значений у слов пользователей), подготовка
/// частых многозначных слов и раунды практики.
/// </summary>
public sealed partial class SenseService(IVocabularyDb db, DictionaryLookup lookup, ICurrentUser currentUser, TimeProvider time)
{
    /// <summary>Частые многозначные слова — с них начинается практика.</summary>
    public static readonly string[] Common =
    [
        "get", "run", "set", "take", "make", "break", "light", "fair", "mean", "right", "play", "point", "close", "match",
        "watch", "bank", "bear", "book", "case", "change", "charge", "clear", "cover", "deal", "draw", "drive", "face",
        "fire", "fit", "hold", "keep", "kind", "land", "last", "lead", "leave", "line", "miss", "move", "order", "park",
        "pass", "pick", "place", "plant", "present", "raise", "rest", "ring", "rock", "rule", "save", "sign", "spring",
        "stand", "state", "stick", "still", "strike", "train", "turn", "well", "work", "pretty", "hard", "even", "fine",
    ];

    public const int MaxRounds = 20;

    public static readonly Error NotEnough = Error.Conflict("senses.not_enough", "Многозначных слов с примерами пока мало — загляните позже");

    // ---------- Админка ----------

    public async Task<Result<LexemeDto>> SaveAsync(Guid lexemeId, SaveSensesRequest request, CancellationToken cancellationToken)
    {
        Lexeme? lexeme = await db.Lexemes.SingleOrDefaultAsync(l => l.Id == lexemeId, cancellationToken);
        if (lexeme is null)
        {
            return VocabularyErrors.LexemeNotFound;
        }

        List<LexemeSense> before = lexeme.Senses.ToList();
        DateTimeOffset now = time.GetUtcNow();
        lexeme.SetSenses(request.Senses.Select(s => new LexemeSense(
            s.Translations,
            s.PartOfSpeech,
            s.Hint,
            string.IsNullOrWhiteSpace(s.Example) ? null : new LexemeExample(s.Example, s.ExampleTranslation))), now);
        lexeme.MarkReviewed(now);
        await RemapAsync(db, lexeme, before, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return LexemeCatalog.ToDto(lexeme, [], null);
    }

    /// <summary>Разобрать значения заново из Викисловаря (вокруг переводов из базы).</summary>
    public async Task<Result<LexemeDto>> RebuildAsync(Guid lexemeId, CancellationToken cancellationToken)
    {
        Lexeme? lexeme = await db.Lexemes.SingleOrDefaultAsync(l => l.Id == lexemeId, cancellationToken);
        if (lexeme is null)
        {
            return VocabularyErrors.LexemeNotFound;
        }

        List<LexemeSense> before = lexeme.Senses.ToList();
        DateTimeOffset now = time.GetUtcNow();
        lexeme.ResetSenses(now);
        await lookup.CompleteAsync(lexeme, cancellationToken);
        await RemapAsync(db, lexeme, before, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return LexemeCatalog.ToDto(lexeme, [], null);
    }

    /// <summary>Готовит частые многозначные слова (из словаря и с примерами): за раз не больше <paramref name="limit"/> — это сетевые запросы.</summary>
    public async Task<PrepareSensesResult> PrepareAsync(int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 20);
        List<string> keys = Common.Select(TextNormalizer.Normalize).ToList();
        HashSet<string> done = (await db.Lexemes.AsNoTracking()
                .Where(l => keys.Contains(l.NormalizedText) && l.SensesChecked)
                .Select(l => l.NormalizedText)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        int processed = 0;
        foreach (string text in keys.Where(k => !done.Contains(k)).Take(limit))
        {
            (List<Lexeme> found, string? _) = await lookup.FindOrImportAsync(text, cancellationToken);
            if (found.FirstOrDefault(l => l.NormalizedText == text) is { } lexeme && DictionaryLookup.NeedsSenses(lexeme))
            {
                await lookup.CompleteAsync(lexeme, cancellationToken);
            }

            processed++;
        }

        int remaining = keys.Count - done.Count - processed;
        return new PrepareSensesResult(processed, (await PoolAsync([], cancellationToken)).Count, Math.Max(0, remaining));
    }

    /// <summary>
    /// Значения переставили, поменяли или убрали — у слов пользователей номер значения пересчитывается по переводам
    /// (значение с теми же переводами), иначе — свободный номер за последним значением. Номера сначала уводятся в сторону:
    /// уникальный индекс не даст поменять два номера местами за одно сохранение.
    /// </summary>
    public static async Task RemapAsync(IVocabularyDb db, Lexeme lexeme, IReadOnlyList<LexemeSense> before, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<UserWord> words = await db.UserWords.Where(w => w.LexemeId == lexeme.Id && w.Sense != null).ToListAsync(cancellationToken);
        if (words.Count == 0)
        {
            return;
        }

        var plan = new List<(UserWord Word, int Sense)>();
        foreach (IGrouping<Guid, UserWord> user in words.GroupBy(w => w.UserId))
        {
            var taken = new HashSet<int>();
            foreach (UserWord word in user.OrderBy(w => w.Sense))
            {
                HashSet<string> keys = UserWordsReader.MeaningKeys(before.ElementAtOrDefault(word.Sense!.Value)?.Translations ?? word.Translations);
                keys.UnionWith(UserWordsReader.MeaningKeys(word.Translations));
                int index = lexeme.Senses.FindIndex(s => UserWordsReader.MeaningKeys(s.Translations).Overlaps(keys));
                if (index < 0 || taken.Contains(index))
                {
                    index = lexeme.Senses.Count;
                    while (taken.Contains(index))
                    {
                        index++;
                    }
                }

                taken.Add(index);
                plan.Add((word, index));
            }
        }

        if (plan.All(p => p.Word.Sense == p.Sense))
        {
            return;
        }

        foreach ((UserWord word, int sense) in plan)
        {
            word.MoveToSense(sense + 1000, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach ((UserWord word, int sense) in plan)
        {
            word.MoveToSense(sense, now);
        }
    }

    // ---------- Практика ----------

    public async Task<Result<IReadOnlyList<SenseRoundDto>>> RoundsAsync(int count, CancellationToken cancellationToken)
    {
        count = Math.Clamp(count, 1, MaxRounds);
        Guid userId = currentUser.UserId;
        List<Guid> mine = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && w.LexemeId != null)
            .Select(w => w.LexemeId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        List<Lexeme> pool = await PoolAsync(mine, cancellationToken);
        if (pool.Count == 0)
        {
            return NotEnough;
        }

        var random = Random.Shared;
        // Сначала слова из своего словаря, затем остальные; по одному-два раунда на слово.
        List<Lexeme> order = pool.OrderByDescending(l => mine.Contains(l.Id)).ThenBy(_ => random.Next()).ToList();
        var rounds = new List<SenseRoundDto>();
        for (int i = 0; rounds.Count < count && i < order.Count * 2; i++)
        {
            Lexeme lexeme = order[i % order.Count];
            SenseRoundDto? round = i < order.Count ? MeaningRound(lexeme, random) : SentenceRound(lexeme, random);
            if (round is not null)
            {
                rounds.Add(round);
            }
        }

        return rounds.OrderBy(_ => random.Next()).ToList();
    }

    /// <summary>Слова, у которых хотя бы два значения с примером, где слово есть в предложении.</summary>
    private async Task<List<Lexeme>> PoolAsync(IReadOnlyCollection<Guid> preferred, CancellationToken cancellationToken)
    {
        List<Lexeme> candidates = await db.Lexemes.AsNoTracking()
            .Where(l => l.SensesChecked && (preferred.Contains(l.Id) || l.Frequency > 0))
            .OrderByDescending(l => preferred.Contains(l.Id))
            .ThenByDescending(l => l.Frequency)
            .Take(600)
            .ToListAsync(cancellationToken);
        return candidates.Where(l => Usable(l).Count >= 2).ToList();
    }

    private static List<(int Index, LexemeSense Sense, string Highlight)> Usable(Lexeme lexeme) =>
        lexeme.Senses
            .Select((s, i) => (Index: i, Sense: s, Highlight: s.Example is { } e ? Find(lexeme.Text, e.Text) : null))
            .Where(x => x.Highlight is not null)
            .Select(x => (x.Index, x.Sense, x.Highlight!))
            .ToList();

    private static string Meaning(LexemeSense sense) => string.Join(", ", sense.Translations.Take(2));

    private static SenseRoundDto? MeaningRound(Lexeme lexeme, Random random)
    {
        List<(int Index, LexemeSense Sense, string Highlight)> usable = Usable(lexeme);
        if (usable.Count == 0 || lexeme.Senses.Count < 2)
        {
            return null;
        }

        (int index, LexemeSense sense, string highlight) = usable[random.Next(usable.Count)];
        List<string> options = lexeme.Senses.Where((_, i) => i != index).OrderBy(_ => random.Next()).Take(3).Select(Meaning)
            .Append(Meaning(sense)).Distinct().OrderBy(_ => random.Next()).ToList();
        return new SenseRoundDto("Meaning", lexeme.Id, lexeme.Text, sense.Example!.Text, highlight, null, options, [], options.IndexOf(Meaning(sense)), sense.Example.Translation);
    }

    private static SenseRoundDto? SentenceRound(Lexeme lexeme, Random random)
    {
        List<(int Index, LexemeSense Sense, string Highlight)> usable = Usable(lexeme);
        if (usable.Count < 2)
        {
            return null;
        }

        List<(int Index, LexemeSense Sense, string Highlight)> picked = usable.OrderBy(_ => random.Next()).Take(3).ToList();
        (int _, LexemeSense target, string _) = picked[0];
        List<(int Index, LexemeSense Sense, string Highlight)> shuffled = picked.OrderBy(_ => random.Next()).ToList();
        return new SenseRoundDto(
            "Sentence",
            lexeme.Id,
            lexeme.Text,
            null,
            null,
            Meaning(target),
            shuffled.Select(x => x.Sense.Example!.Text).ToList(),
            shuffled.Select(x => x.Sense.Example!.Translation).ToList(),
            shuffled.FindIndex(x => x.Sense == target),
            null);
    }

    /// <summary>Слово в предложении — само или в простой форме (runs, ran не найдём): то, что выделить.</summary>
    public static string? Find(string word, string sentence)
    {
        string target = word.Trim().ToLowerInvariant();
        foreach (Match token in Word().Matches(sentence))
        {
            string value = token.Value.ToLowerInvariant();
            if (value == target || DictionaryLookup.Lemmas(value).Contains(target))
            {
                return token.Value;
            }
        }

        return null;
    }

    [GeneratedRegex(@"[A-Za-z]+(?:'[A-Za-z]+)?")]
    private static partial Regex Word();
}
