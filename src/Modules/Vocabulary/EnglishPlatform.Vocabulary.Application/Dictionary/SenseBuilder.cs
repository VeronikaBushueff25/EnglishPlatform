using EnglishPlatform.Vocabulary.Domain;

namespace EnglishPlatform.Vocabulary.Application.Dictionary;

/// <summary>
/// Значения слова из статей словаря и примеры к ним. Викисловарь группирует переводы по значениям — берём эти группы.
/// Пример достаётся значению, если в русском переводе примера есть перевод этого значения (по основе слова:
/// «управлять» ↔ «управляет») и нет переводов других значений.
/// </summary>
public static class SenseBuilder
{
    /// <param name="entries">Статьи словаря, главная часть речи первой.</param>
    /// <param name="flat">Переводы слова в базе: значения строятся только вокруг них (новое слово — null, берём все).</param>
    /// <param name="examples">Примеры с переводом (Tatoeba), по релевантности.</param>
    public static List<LexemeSense> Build(
        IReadOnlyList<DictionaryEntry> entries,
        IReadOnlyCollection<string>? flat,
        IReadOnlyList<LexemeExample> examples)
    {
        var raw = new List<(PartOfSpeech? Pos, string? Hint, List<string> Words)>();
        foreach (DictionaryEntry entry in entries)
        {
            foreach (DictionarySense sense in entry.Senses ?? [])
            {
                raw.Add((entry.PartOfSpeech, sense.Hint, sense.Translations.ToList()));
            }
        }

        if (flat is not null)
        {
            List<string> base_ = flat.ToList();
            int IndexIn(string t) => base_.FindIndex(f => string.Equals(f, t, StringComparison.OrdinalIgnoreCase));

            // Только значения с переводом из базы; переводы базы — первыми, значения — по месту первого перевода в базе.
            raw = raw
                .Where(s => s.Words.Any(w => IndexIn(w) >= 0))
                .Select(s => (s.Pos, s.Hint, s.Words.OrderBy(w => IndexIn(w) is var i && i >= 0 ? i : int.MaxValue).ToList()))
                .OrderBy(s => s.Item3.Select(IndexIn).Where(i => i >= 0).DefaultIfEmpty(int.MaxValue).Min())
                .ToList();

            // Переводы базы, которых нет ни в одном значении, — отдельным значением в конце, чтобы не потерялись.
            List<string> rest = base_.Where(f => !raw.Any(s => s.Words.Contains(f, StringComparer.OrdinalIgnoreCase))).ToList();
            if (rest.Count > 0 && raw.Count > 0)
            {
                raw.Add((null, null, rest));
            }
        }

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var senses = new List<(PartOfSpeech? Pos, string? Hint, List<string> Words)>();
        foreach ((PartOfSpeech? pos, string? hint, List<string> words) in raw)
        {
            List<string> own = words.Where(used.Add).Take(LexemeSense.MaxTranslations).ToList();
            if (own.Count > 0)
            {
                senses.Add((pos, hint, own));
            }

            if (senses.Count == Lexeme.MaxSenses)
            {
                break;
            }
        }

        List<List<string>> stems = senses.Select(s => s.Words.SelectMany(StemsOf).Distinct().ToList()).ToList();
        var taken = new HashSet<LexemeExample>();
        var result = new List<LexemeSense>();
        for (int i = 0; i < senses.Count; i++)
        {
            LexemeExample? example = examples.FirstOrDefault(e =>
                !taken.Contains(e) && e.Translation is { } ru
                && Matches(ru, stems[i])
                && !stems.Where((_, j) => j != i).Any(other => Matches(ru, other)));
            if (example is not null)
            {
                taken.Add(example);
            }

            result.Add(new LexemeSense(senses[i].Words, senses[i].Pos, senses[i].Hint, example));
        }

        return result;
    }

    /// <summary>Есть ли в русском тексте слово с одной из основ.</summary>
    public static bool Matches(string russian, IReadOnlyCollection<string> stems)
    {
        if (stems.Count == 0)
        {
            return false;
        }

        IEnumerable<string> words = Normalize(russian).Split([' ', ',', '.', '!', '?', ';', ':', '—', '-', '«', '»', '"', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        return words.Any(w => stems.Any(s => w.StartsWith(s, StringComparison.Ordinal)));
    }

    private static readonly string[] Endings =
    [
        "ться", "тись", "ешь", "ать", "ять", "ить", "еть", "уть", "ыть", "ти", "ость", "ение", "ание",
        "ый", "ий", "ой", "ая", "яя", "ое", "ее", "ые", "ие", "ов", "ев", "ам", "ям",
        "а", "я", "о", "е", "ь", "ы", "и", "у", "ю", "й",
    ];

    private static readonly HashSet<string> Skip = ["себя", "кого", "чего", "кому", "чему", "что", "чтобы", "быть", "свой", "который", "очень", "нибудь"];

    /// <summary>Основы слов перевода: «управлять делами» → «управл», «дел». Короче трёх букв не берём — слишком много совпадений.</summary>
    public static IEnumerable<string> StemsOf(string translation)
    {
        foreach (string raw in Normalize(translation).Split([' ', ',', '(', ')', '-', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw.Length < 3 || Skip.Contains(raw))
            {
                continue;
            }

            string ending = Endings.FirstOrDefault(e => raw.EndsWith(e, StringComparison.Ordinal) && raw.Length - e.Length >= 3) ?? string.Empty;
            yield return raw[..^ending.Length];
        }
    }

    private static string Normalize(string text) => text.ToLowerInvariant().Replace('ё', 'е');
}
