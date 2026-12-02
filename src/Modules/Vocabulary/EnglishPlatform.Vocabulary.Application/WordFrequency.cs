namespace EnglishPlatform.Vocabulary.Application;

/// <summary>
/// Насколько слово употребительно — шкала Zipf: 7 — the, of; 5 — house, decide; 4 — kettle, abandon; 3 и ниже — редкое.
/// </summary>
public interface IWordFrequency
{
    /// <summary>Zipf для одного слова; для неизвестного — <see cref="WordFrequencies.Unknown"/>.</summary>
    double Word(string word);
}

public static class WordFrequencies
{
    /// <summary>Слова нет в списке из 40 000 частых — значит, редкое.</summary>
    public const double Unknown = 1.5;

    /// <summary>Поправка за каждое слово выражения сверх первого.</summary>
    public const double PhrasePenalty = 1.0;

    /// <summary>
    /// Zipf выражения: частоты слов складываются как у wordfreq (1/f = Σ 1/fᵢ) — выражение не может встречаться
    /// чаще самого редкого своего слова, и ещё минус ступень за каждое слово сверх первого. «give up» — около 5.
    /// </summary>
    public static double Of(IWordFrequency frequency, string text)
    {
        string[] words = text.ToLowerInvariant()
            .Split((char[])[' ', '\t', '/'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim('.', ',', '!', '?', ';', ':', '"', '(', ')'))
            .Where(w => w.Length > 0)
            .ToArray();
        if (words.Length == 0)
        {
            return Unknown;
        }

        if (words.Length == 1)
        {
            return frequency.Word(words[0]);
        }

        // Это верхняя граница: «give up» встречается реже, чем вместе «give» и «up». Минус ступень за каждое лишнее слово.
        double inverse = words.Sum(w => 1 / Math.Pow(10, frequency.Word(w) - 9));
        return Math.Log10(1 / inverse) + 9 - (PhrasePenalty * (words.Length - 1));
    }
}
