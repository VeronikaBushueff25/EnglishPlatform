using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Plus;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Subtitles;

/// <summary>Текст файла субтитров (.srt, .vtt, .ass) или вставленный текст; <c>Level</c> — уровень для оценки (нет — B1).</summary>
public sealed record AnalyzeSubtitlesRequest(
    [property: Required(ErrorMessage = "Загрузите файл субтитров"), MaxLength(SubtitleService.MaxTextLength, ErrorMessage = "Файл слишком большой: не больше 1 МБ текста")] string Text,
    CefrLevel? Level = null);

/// <summary>Слово из субтитров; <c>LexemeId</c> и перевод — если слово есть в общей базе.</summary>
public sealed record SubtitleWordDto(
    string Text,
    int Count,
    IReadOnlyList<string> Forms,
    string Example,
    CefrLevel? Level,
    Guid? LexemeId,
    IReadOnlyList<string> Translations,
    string? Transcription);

/// <summary>
/// Разбор субтитров. <c>Total</c> — слов в репликах (без имён и междометий), <c>Known</c> — из них знакомых,
/// <c>KnownPercent</c> — доля знакомых; <c>NeededFor90/95</c> — сколько первых слов из <c>ToLearn</c> выучить для 90/95%
/// (−1 — в списке не хватает слов). <c>Text</c> — реплики абзацами, чтобы читать как текст.
/// </summary>
public sealed record SubtitleAnalysisDto(
    CefrLevel Level,
    int Cues,
    int Total,
    int Known,
    int Mine,
    int Unique,
    int Names,
    int KnownPercent,
    int NeededFor90,
    int NeededFor95,
    IReadOnlyList<SubtitleWordDto> ToLearn,
    IReadOnlyList<SubtitleWordDto> MyWords,
    string Text);

public sealed record AddSubtitleWord(
    [property: Required, MaxLength(Lexeme.MaxTextLength)] string Text,
    [property: MaxLength(Lexeme.MaxExampleLength)] string? Example);

public sealed record AddSubtitleWordsRequest(
    [property: Required, MinLength(1, ErrorMessage = "Не выбрано ни одного слова"), MaxLength(SubtitleService.MaxAddPerRequest, ErrorMessage = "Не больше 20 слов за раз")]
    IReadOnlyList<AddSubtitleWord> Words);

/// <summary>Добавленное слово: <c>Text</c> — как его прислали, <c>Translations</c> — что попало в словарь.</summary>
public sealed record AddedSubtitleWord(string Text, IReadOnlyList<string> Translations);

/// <summary><c>Added</c> — добавленные слова с переводами; <c>Skipped</c> — уже были в словаре.</summary>
public sealed record AddSubtitleWordsResult(IReadOnlyList<AddedSubtitleWord> Added, int Skipped);

public static class SubtitleErrors
{
    public static readonly Error NoWords = Error.Validation("subtitles.no_words", "В файле не нашлось английских реплик. Нужны субтитры .srt, .vtt или .ass на английском.");
}

/// <summary>
/// «Субтитры»: загрузил серию — увидел, какую долю слов понимаешь и какие слова выучить, чтобы понимать почти всё.
/// Без ИИ: частотный список, списки CEFR и личный словарь (см. <see cref="SubtitleAnalyzer"/>).
/// </summary>
public sealed class SubtitleService(
    IVocabularyDb db,
    IWordFrequency frequency,
    ICefrLevels levels,
    DictionaryLookup lookup,
    MyWordsService myWords,
    PlusQuota quota,
    ICurrentUser currentUser,
    TimeProvider time)
{
    /// <summary>Фильм в .srt — 60–150 КБ; 1 МБ с запасом и для .ass с оформлением.</summary>
    public const int MaxTextLength = 1_000_000;

    /// <summary>Слова не из базы ищутся во внешнем словаре — порции маленькие, чтобы запрос не тянулся долго.</summary>
    public const int MaxAddPerRequest = 20;

    public async Task<Result<SubtitleAnalysisDto>> AnalyzeAsync(AnalyzeSubtitlesRequest request, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> cues = SubtitleText.Cues(request.Text);
        if (cues.Count == 0)
        {
            return SubtitleErrors.NoWords;
        }

        Guid userId = currentUser.UserId;
        HashSet<string> mine = (await db.UserWords.AsNoTracking()
                .Where(w => w.UserId == userId)
                .Select(w => w.NormalizedText)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        CefrLevel level = request.Level ?? CefrLevel.B1;
        var knowledge = new SubtitleKnowledge(level, mine, frequency, text => levels.Find(text, null));
        SubtitleAnalysisResult result = SubtitleAnalyzer.Analyze(cues, knowledge);
        if (result.Total == 0)
        {
            return SubtitleErrors.NoWords;
        }

        // Без Plus — несколько разборов в месяц; тот же файл ещё раз (на другом уровне) не считается.
        Result used = await quota.UseAsync(PlusFeature.Subtitles, UsageKey(cues, time.GetUtcNow()), cancellationToken);
        if (!used.IsSuccess)
        {
            return used.Error!;
        }

        await db.SaveChangesAsync(cancellationToken);

        List<string> texts = result.ToLearn.Concat(result.MyWords).Select(w => w.Text).Distinct().ToList();
        Dictionary<string, Lexeme> lexemes = (await db.Lexemes.AsNoTracking()
                .Where(l => texts.Contains(l.NormalizedText) && l.Type == LexemeType.Word)
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.NormalizedText)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.Translations.Count).First(), StringComparer.Ordinal);

        SubtitleWordDto ToDto(SubtitleWord w)
        {
            lexemes.TryGetValue(w.Text, out Lexeme? lexeme);
            return new SubtitleWordDto(
                w.Text,
                w.Count,
                w.Forms,
                w.Example,
                lexeme?.Level ?? levels.Find(w.Text, null),
                lexeme?.Id,
                lexeme?.TranslationsFor(Lexeme.DefaultLanguage).Take(3).ToList() ?? [],
                lexeme?.Transcription);
        }

        return new SubtitleAnalysisDto(
            level,
            cues.Count,
            result.Total,
            result.Known,
            result.Mine,
            result.Unique,
            result.Names,
            (int)Math.Floor(100.0 * result.Known / result.Total),
            result.NeededFor90,
            result.NeededFor95,
            result.ToLearn.Select(ToDto).ToList(),
            result.MyWords.Select(ToDto).ToList(),
            SubtitleText.AsText(cues));
    }

    /// <summary>
    /// Добавляет выбранные слова в личный словарь: из общей базы (или внешнего словаря — тогда слово попадёт и в базу),
    /// а если перевода нигде нет — своим словом. Реплика из субтитров сохраняется в заметке как контекст.
    /// </summary>
    public async Task<AddSubtitleWordsResult> AddAsync(AddSubtitleWordsRequest request, CancellationToken cancellationToken)
    {
        var added = new List<AddedSubtitleWord>();
        int skipped = 0;
        foreach (AddSubtitleWord word in request.Words.DistinctBy(w => TextNormalizer.Normalize(w.Text)))
        {
            string text = TextNormalizer.Clean(word.Text);
            if (text.Length == 0)
            {
                continue;
            }

            string? note = string.IsNullOrWhiteSpace(word.Example) ? null : Truncate($"Из субтитров: {TextNormalizer.Clean(word.Example)}", Domain.UserWord.MaxNoteLength);
            (List<Lexeme> found, _) = await lookup.FindOrImportAsync(text, cancellationToken, withExample: false);
            Lexeme? lexeme = found.FirstOrDefault(l => l.Type == LexemeType.Word) ?? found.FirstOrDefault();

            AddMyWordRequest add = lexeme is not null
                ? new AddMyWordRequest(lexeme.Id, null, null, null, null, null, null, note)
                : new AddMyWordRequest(null, text, LexemeType.Word, null, null, word.Example, null, null);

            Result<MyWordDto> result = await myWords.AddAsync(add, cancellationToken);
            if (result.IsSuccess)
            {
                added.Add(new AddedSubtitleWord(word.Text, result.Value.Translations.Take(3).ToList()));
            }
            else
            {
                skipped++; // уже в словаре
            }
        }

        return new AddSubtitleWordsResult(added, skipped);
    }

    /// <summary>Месяц и отпечаток реплик: в новом месяце тот же файл считается заново.</summary>
    private static string UsageKey(IReadOnlyList<string> cues, DateTimeOffset now)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', cues)));
        return $"{now.UtcDateTime:yyyyMM}:{Convert.ToHexString(hash)[..32]}";
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
