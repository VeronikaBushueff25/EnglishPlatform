using EnglishPlatform.Vocabulary.Contracts;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application;

public sealed class UserWordsReader(IVocabularyDb db, IWordFrequency frequency) : IUserWordsReader
{
    private const int CandidatePool = 200;

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.AddedAt)
            .ThenBy(w => w.Id)
            .Select(w => w.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Свои слова — первыми (их выбрали сами): приоритет выше любого слова из базы.</summary>
    public const double OwnWordPriority = 100;

    /// <summary>На сколько ступень уровня CEFR «стоит» в частотности: A2-слово раньше столь же частого B2.</summary>
    public const double LevelStep = 0.3;

    public async Task<IReadOnlyDictionary<Guid, double>> GetLearningPriorityAsync(Guid userId, IReadOnlyCollection<Guid> wordIds, CancellationToken cancellationToken)
    {
        List<Guid> ids = wordIds.Distinct().ToList();
        var words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && ids.Contains(w.Id))
            .Select(w => new { w.Id, w.LexemeId, w.Text, w.Level })
            .ToListAsync(cancellationToken);
        return words.ToDictionary(
            w => w.Id,
            w => w.LexemeId is null
                ? OwnWordPriority
                : WordFrequencies.Of(frequency, w.Text) - (w.Level is { } level ? LevelStep * (int)level : 0));
    }

    public async Task<IReadOnlyList<LearningWord>> GetAsync(Guid userId, IReadOnlyCollection<Guid> wordIds, CancellationToken cancellationToken)
    {
        List<Guid> ids = wordIds.Distinct().ToList();
        List<UserWord> words = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && ids.Contains(w.Id))
            .ToListAsync(cancellationToken);

        List<Guid> lexemeIds = words.Where(w => w.LexemeId != null).Select(w => w.LexemeId!.Value).Distinct().ToList();
        Dictionary<Guid, Lexeme> lexemes = await db.Lexemes.AsNoTracking()
            .Where(l => lexemeIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, cancellationToken);
        List<Guid> polysemous = lexemes.Values.Where(l => l.Senses.Count > 1).Select(l => l.Id).ToList();
        var learning = (await db.UserWords.AsNoTracking()
                .Where(w => w.UserId == userId && w.LexemeId != null && polysemous.Contains(w.LexemeId.Value) && w.Sense != null)
                .Select(w => new { LexemeId = w.LexemeId!.Value, Sense = w.Sense!.Value })
                .ToListAsync(cancellationToken))
            .Select(w => (w.LexemeId, w.Sense))
            .ToHashSet();

        IReadOnlyList<LearningSense>? OthersOf(UserWord word)
        {
            if (word.LexemeId is not { } id || !lexemes.TryGetValue(id, out Lexeme? lexeme) || lexeme.Senses.Count < 2)
            {
                return null;
            }

            // Слово в одном значении — остальные значения «другие»; слово целиком — те значения, переводов которых у него нет.
            HashSet<string> own = MeaningKeys(word.Translations);
            return lexeme.Senses
                .Select((s, i) => (Sense: s, Index: i))
                .Where(x => word.Sense is { } mine ? x.Index != mine : !own.Overlaps(MeaningKeys(x.Sense.Translations)))
                .Select(x => new LearningSense(x.Index, string.Join(", ", x.Sense.Translations.Take(2)), learning.Contains((id, x.Index))))
                .ToList();
        }

        return words.Select(w => new LearningWord(
                w.Id,
                w.LexemeId,
                w.Text,
                w.Type.ToString(),
                w.PartOfSpeech?.ToString(),
                w.Level?.ToString(),
                w.Transcription,
                w.Translations,
                w.Example,
                w.ExampleTranslation,
                w.LexemeId is { } lexemeId ? lexemes.GetValueOrDefault(lexemeId)?.AudioUrl : null,
                w.Sense,
                OthersOf(w)))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetEnglishDistractorsAsync(Guid userId, Guid wordId, int count, CancellationToken cancellationToken)
    {
        UserWord? word = await db.UserWords.AsNoTracking().SingleOrDefaultAsync(w => w.Id == wordId && w.UserId == userId, cancellationToken);
        if (word is null || count <= 0)
        {
            return [];
        }

        // Правдоподобные варианты: тот же тип и часть речи, длина ±40%; сначала свои слова, затем общая база.
        // Синоним среди вариантов сделал бы два правильных ответа: слова с общим переводом не берём.
        HashSet<string> meanings = MeaningKeys(word.Translations);
        var own = (await db.UserWords.AsNoTracking()
                .Where(w => w.UserId == userId && w.Id != wordId && w.NormalizedText != word.NormalizedText)
                .Select(w => new { w.Text, w.Type, w.PartOfSpeech, w.Translations })
                .Take(CandidatePool)
                .ToListAsync(cancellationToken))
            .Where(w => !meanings.Overlaps(MeaningKeys(w.Translations)))
            .ToList();
        var shared = (await db.Lexemes.AsNoTracking()
                .Where(l => l.NormalizedText != word.NormalizedText && l.Type == word.Type)
                .OrderBy(l => l.Id)
                .Take(CandidatePool)
                .ToListAsync(cancellationToken))
            .Where(l => !meanings.Overlaps(MeaningKeys(l.TranslationsFor(Lexeme.DefaultLanguage))))
            .Select(l => new { l.Text, l.Type, l.PartOfSpeech })
            .ToList();

        int length = word.Text.Length;
        return own.Select(c => (c.Text, c.Type, c.PartOfSpeech, Own: true))
            .Concat(shared.Select(c => (c.Text, c.Type, c.PartOfSpeech, Own: false)))
            .Select(c => (c.Text, Score: (c.Type == word.Type ? 2 : 0) + (c.PartOfSpeech == word.PartOfSpeech ? 1 : 0)
                                          + (Math.Abs(c.Text.Length - length) <= Math.Max(2, length * 0.4) ? 1 : 0) + (c.Own ? 1 : 0)))
            .GroupBy(c => c.Text.ToLowerInvariant())
            .Select(g => g.First())
            .OrderByDescending(c => c.Score)
            .ThenBy(_ => Random.Shared.Next())
            .Take(count)
            .Select(c => c.Text)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetSynonymsAsync(Guid userId, Guid wordId, CancellationToken cancellationToken)
    {
        UserWord? word = await db.UserWords.AsNoTracking().SingleOrDefaultAsync(w => w.Id == wordId && w.UserId == userId, cancellationToken);
        if (word is null)
        {
            return [];
        }

        HashSet<string> meanings = MeaningKeys(word.Translations);
        if (meanings.Count == 0)
        {
            return [];
        }

        var others = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && w.Id != wordId && w.NormalizedText != word.NormalizedText)
            .Select(w => new { w.Text, w.Translations })
            .ToListAsync(cancellationToken);
        return others.Where(w => meanings.Overlaps(MeaningKeys(w.Translations)))
            .Select(w => w.Text)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Значения из переводов для сравнения: «справиться (с), совладать» → «справиться», «совладать».
    /// Пояснения в скобках и регистр не важны.
    /// </summary>
    public static HashSet<string> MeaningKeys(IEnumerable<string> translations)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string translation in translations)
        {
            string text = System.Text.RegularExpressions.Regex.Replace(TextNormalizer.Normalize(translation), @"\([^)]*\)", " ");
            foreach (string part in text.Split([',', ';', '/'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string key = string.Join(' ', part.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', '!', '?', '…');
                if (key.Length > 1)
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    public async Task<IReadOnlyList<string>> GetDistractorsAsync(Guid userId, Guid wordId, int count, CancellationToken cancellationToken)
    {
        UserWord? word = await db.UserWords.AsNoTracking().SingleOrDefaultAsync(w => w.Id == wordId && w.UserId == userId, cancellationToken);
        if (word is null || count <= 0)
        {
            return [];
        }

        var own = new HashSet<string>(word.Translations.Select(TextNormalizer.Normalize));
        var picked = new List<string>();
        var seen = new HashSet<string>(own);

        void Take(IEnumerable<(string Translation, bool SamePart)> candidates)
        {
            // Сначала та же часть речи и тот же тип — так варианты правдоподобнее; внутри группы — случайно.
            foreach ((string translation, _) in candidates.OrderByDescending(c => c.SamePart).ThenBy(_ => Random.Shared.Next()))
            {
                if (picked.Count >= count)
                {
                    return;
                }

                if (seen.Add(TextNormalizer.Normalize(translation)))
                {
                    picked.Add(translation);
                }
            }
        }

        // Другое значение того же слова (run — «бежать» при вопросе про «управлять») — не неправильный вариант, а второй правильный.
        var userCandidates = await db.UserWords.AsNoTracking()
            .Where(w => w.UserId == userId && w.Id != wordId && w.NormalizedText != word.NormalizedText)
            .OrderByDescending(w => w.PartOfSpeech == word.PartOfSpeech && w.Type == word.Type)
            .ThenByDescending(w => w.AddedAt)
            .Take(CandidatePool)
            .Select(w => new { w.Translations, w.PartOfSpeech, w.Type })
            .ToListAsync(cancellationToken);
        Take(userCandidates.Where(c => c.Translations.Count > 0)
            .Select(c => (c.Translations[0], c.PartOfSpeech == word.PartOfSpeech && c.Type == word.Type)));

        if (picked.Count < count)
        {
            List<Lexeme> lexemes = await db.Lexemes.AsNoTracking()
                .Where(l => l.NormalizedText != word.NormalizedText)
                .OrderByDescending(l => l.PartOfSpeech == word.PartOfSpeech && l.Type == word.Type)
                .ThenBy(l => l.Id)
                .Take(CandidatePool)
                .ToListAsync(cancellationToken);
            Take(lexemes
                .Select(l => (Translation: l.TranslationsFor(Lexeme.DefaultLanguage).FirstOrDefault(), SamePart: l.PartOfSpeech == word.PartOfSpeech && l.Type == word.Type))
                .Where(c => c.Translation is not null)
                .Select(c => (c.Translation!, c.SamePart)));
        }

        return picked;
    }
}
