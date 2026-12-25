using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Plus;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Reading;

/// <summary>Выделенный кусок текста — несколько слов, предложение или абзац.</summary>
public sealed record GlossRequest(
    [property: Required(ErrorMessage = "Выделите слова"), MaxLength(PhraseGloss.MaxLength, ErrorMessage = "Выделите не больше абзаца")] string Text);

/// <summary>Слово выделения: как в тексте, начальная форма из базы и её переводы (пусто — в базе нет).</summary>
public sealed record GlossWordDto(string Text, string? Lemma, IReadOnlyList<string> Translations, string? Transcription, CefrLevel? Level, Guid? LexemeId = null);

public sealed record GlossDto(IReadOnlyList<GlossWordDto> Words);

/// <summary>
/// Разбор выделения по словам (Plus): перевод каждого слова из общей базы, с начальной формой (went → go не найдёт,
/// cats → cat найдёт). Без ИИ и внешних запросов — быстро даже для абзаца. Перевод всего предложения целиком
/// без машинного перевода не сделать, поэтому показываем слова, а фразы и идиомы ищет обычный поиск по словарю.
/// </summary>
public sealed partial class PhraseGloss(IVocabularyDb db, PlusQuota quota)
{
    public const int MaxLength = 1200;
    public const int MaxWords = 200;

    public async Task<Result<GlossDto>> GlossAsync(GlossRequest request, CancellationToken cancellationToken)
    {
        if (!await quota.HasPlusAsync(cancellationToken))
        {
            return PlusQuota.Required("Перевод предложений и фраз по словам — в Plus.");
        }

        List<string> words = Word().Matches(request.Text).Select(m => m.Value).Take(MaxWords).ToList();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (string w in words)
        {
            string n = TextNormalizer.Normalize(w);
            keys.Add(n);
            keys.UnionWith(DictionaryLookup.Lemmas(n));
            if (n.EndsWith("'s", StringComparison.Ordinal))
            {
                keys.Add(n[..^2]);
            }
        }

        List<string> keyList = keys.ToList();
        Dictionary<string, Lexeme> found = (await db.Lexemes.AsNoTracking()
                .Where(l => keyList.Contains(l.NormalizedText) && l.Type == LexemeType.Word)
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.NormalizedText)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.Translations.Count).First(), StringComparer.Ordinal);

        GlossWordDto ToDto(string text)
        {
            string n = TextNormalizer.Normalize(text);
            IEnumerable<string> candidates = [n, .. DictionaryLookup.Lemmas(n), .. n.EndsWith("'s", StringComparison.Ordinal) ? [n[..^2]] : Array.Empty<string>()];
            Lexeme? lexeme = candidates.Select(c => found.GetValueOrDefault(c)).FirstOrDefault(l => l is not null && l.TranslationsFor(Lexeme.DefaultLanguage).Count > 0);
            return lexeme is null
                ? new GlossWordDto(text, null, [], null, null)
                : new GlossWordDto(text, lexeme.Text, lexeme.TranslationsFor(Lexeme.DefaultLanguage).Take(3).ToList(), lexeme.Transcription, lexeme.Level, lexeme.Id);
        }

        return new GlossDto(words.Select(ToDto).ToList());
    }

    [GeneratedRegex("[A-Za-z]+(?:['’][A-Za-z]+)*")]
    private static partial Regex Word();
}
