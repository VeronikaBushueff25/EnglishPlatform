using System.Text.RegularExpressions;
using EnglishPlatform.Vocabulary.Domain;

namespace EnglishPlatform.Vocabulary.Application.Subtitles;

/// <summary>Слово субтитров: начальная форма, сколько раз встретилось, какие формы были и реплика-пример.</summary>
public sealed record SubtitleWord(string Text, int Count, IReadOnlyList<string> Forms, string Example, double Zipf);

/// <summary>
/// Итог разбора: <c>Total</c> — слов в репликах без имён и междометий; <c>Known</c> — из них знакомых (уровень или словарь);
/// <c>Mine</c> — сколько раз встретились слова из личного словаря; <c>ToLearn</c> — незнакомые по убыванию пользы;
/// <c>NeededFor90/95</c> — сколько первых слов <c>ToLearn</c> выучить, чтобы понимать 90/95% (−1 — не набирается).
/// </summary>
public sealed record SubtitleAnalysisResult(
    int Total,
    int Known,
    int Mine,
    int Unique,
    int Names,
    IReadOnlyList<SubtitleWord> ToLearn,
    IReadOnlyList<SubtitleWord> MyWords,
    int NeededFor90,
    int NeededFor95);

/// <summary>Что знает о словах анализатор: уровень пользователя, его словарь, частотность и уровни CEFR.</summary>
public sealed record SubtitleKnowledge(
    CefrLevel Level,
    IReadOnlySet<string> MyWords,
    IWordFrequency Frequency,
    Func<string, CefrLevel?> CefrOf);

/// <summary>
/// Считает, сколько слов серии пользователь, скорее всего, понимает, и какие незнакомые выучить в первую очередь.
/// «Знакомо» — слово из личного словаря, слово из списков CEFR не выше уровня пользователя или достаточно частое
/// для этого уровня (порог по Zipf). Имена (всегда с заглавной и редкие) и междометия (uh, hmm) не считаются.
/// </summary>
public static partial class SubtitleAnalyzer
{
    public const int MaxToLearn = 80;
    public const int MaxMyWords = 40;
    public const int MaxExampleLength = 160;

    private static readonly HashSet<string> Fillers = new(StringComparer.Ordinal)
    {
        "uh", "um", "umm", "hmm", "hm", "mm", "mmm", "mhm", "uh-huh", "ah", "ahh", "er", "erm", "ugh", "shh", "oh", "ooh", "aw",
        "whoa", "huh", "ha", "haha", "hahaha", "eh", "oops", "wow", "yo", "la", "na", "da", "ba", "uhh",
    };

    /// <summary>
    /// Порог частотности «скорее всего знакомо» по уровню (Zipf формы слова): A1 — около 1 000 самых частых форм,
    /// B1 — около 4 000, C2 — около 25 000. Оценка грубая, поэтому её дополняют списки CEFR и личный словарь.
    /// </summary>
    public static double ZipfThreshold(CefrLevel level) => level switch
    {
        CefrLevel.A1 => 5.3,
        CefrLevel.A2 => 4.9,
        CefrLevel.B1 => 4.5,
        CefrLevel.B2 => 4.1,
        CefrLevel.C1 => 3.6,
        _ => 3.2,
    };

    public static SubtitleAnalysisResult Analyze(IReadOnlyList<string> cues, SubtitleKnowledge knowledge)
    {
        // 1. Все слова с учётом регистра — чтобы отличить имена (Monica всегда с заглавной) от обычных слов.
        var forms = new Dictionary<string, FormStats>(StringComparer.Ordinal);
        foreach (string cue in cues)
        {
            foreach (Match m in WordPattern().Matches(cue))
            {
                string surface = m.Value.Replace('’', '\'');
                string lower = surface.ToLowerInvariant();
                // mom's, Kate's → mom, kate (it's, he's, that's есть в частотном списке и остаются как есть)
                if (lower.EndsWith("'s", StringComparison.Ordinal) && knowledge.Frequency.Word(lower) <= WordFrequencies.Unknown)
                {
                    lower = lower[..^2];
                    surface = surface[..^2];
                }

                if (!forms.TryGetValue(lower, out FormStats? stats))
                {
                    stats = new FormStats(cue);
                    forms[lower] = stats;
                }

                stats.Count++;
                stats.Consider(cue);
                if (!char.IsUpper(surface[0]))
                {
                    stats.Lowercase++;
                }
            }
        }

        double threshold = ZipfThreshold(knowledge.Level);
        int total = 0, known = 0, mine = 0, names = 0;
        var unknown = new Dictionary<string, Group>(StringComparer.Ordinal);
        var my = new Dictionary<string, Group>(StringComparer.Ordinal);

        foreach ((string form, FormStats stats) in forms)
        {
            if (Fillers.Contains(form) || form.Length < 2 && form is not ("a" or "i"))
            {
                continue;
            }

            double zipf = knowledge.Frequency.Word(form);
            if (stats.Lowercase == 0 && form != "i" && zipf < 4.5)
            {
                names += stats.Count; // имя или название: Monica, Ross, Brooklyn
                continue;
            }

            total += stats.Count;
            string? myLemma = Candidates(form).FirstOrDefault(knowledge.MyWords.Contains);
            if (myLemma is not null)
            {
                known += stats.Count;
                mine += stats.Count;
                Add(my, myLemma, form, stats, knowledge.Frequency.Word(myLemma));
                continue;
            }

            (string lemma, CefrLevel? level) = LemmaOf(form, knowledge);
            double bestZipf = Math.Max(zipf, knowledge.Frequency.Word(lemma));
            if (level is { } l && l <= knowledge.Level || bestZipf >= threshold)
            {
                known += stats.Count;
                continue;
            }

            Add(unknown, lemma, form, stats, bestZipf);
        }

        List<SubtitleWord> toLearn = unknown.Values
            .OrderByDescending(g => g.Count).ThenByDescending(g => g.Zipf).ThenBy(g => g.Text, StringComparer.Ordinal)
            .Select(g => g.ToWord())
            .ToList();

        return new SubtitleAnalysisResult(
            total,
            known,
            mine,
            forms.Count,
            names,
            toLearn.Take(MaxToLearn).ToList(),
            my.Values.OrderByDescending(g => g.Count).ThenBy(g => g.Text, StringComparer.Ordinal).Take(MaxMyWords).Select(g => g.ToWord()).ToList(),
            Needed(toLearn, total, known, 0.90),
            Needed(toLearn, total, known, 0.95));
    }

    /// <summary>Сколько первых незнакомых слов нужно выучить, чтобы доля знакомых достигла <paramref name="target"/>.</summary>
    public static int Needed(IReadOnlyList<SubtitleWord> toLearn, int total, int known, double target)
    {
        if (total == 0 || known >= total * target)
        {
            return 0;
        }

        int covered = known;
        for (int i = 0; i < toLearn.Count; i++)
        {
            covered += toLearn[i].Count;
            if (covered >= total * target)
            {
                return i + 1;
            }
        }

        return -1;
    }

    /// <summary>Сама форма и её возможные начальные формы: stopped → stopped, stop, stopp…</summary>
    private static IEnumerable<string> Candidates(string form)
    {
        yield return form;
        foreach (string lemma in Dictionary.DictionaryLookup.Lemmas(form))
        {
            yield return lemma;
        }
    }

    /// <summary>
    /// Начальная форма: сама форма, если она есть в списках CEFR; иначе первая из кандидатов, что есть в списках;
    /// иначе — сама форма (news не превращается в new, потому что news есть в списке).
    /// </summary>
    private static (string Lemma, CefrLevel? Level) LemmaOf(string form, SubtitleKnowledge knowledge)
    {
        if (knowledge.CefrOf(form) is { } own)
        {
            return (form, own);
        }

        foreach (string candidate in Dictionary.DictionaryLookup.Lemmas(form))
        {
            if (knowledge.CefrOf(candidate) is { } level)
            {
                return (candidate, level);
            }
        }

        return (form, null);
    }

    private static void Add(Dictionary<string, Group> groups, string lemma, string form, FormStats stats, double zipf)
    {
        if (!groups.TryGetValue(lemma, out Group? group))
        {
            group = new Group(lemma, zipf);
            groups[lemma] = group;
        }

        group.Count += stats.Count;
        group.Forms.Add(form);
        // Пример группы — из самой частой формы.
        if (group.Example is null || stats.Count > group.ExampleCount)
        {
            group.Example = stats.Example;
            group.ExampleForm = form;
            group.ExampleCount = stats.Count;
        }
    }

    /// <summary>Длинная реплика (вставили сплошной текст) — оставляем предложение со словом.</summary>
    internal static string ShortExample(string cue, string form)
    {
        if (cue.Length <= MaxExampleLength)
        {
            return cue;
        }

        foreach (string sentence in SentenceSplit().Split(cue))
        {
            if (sentence.Contains(form, StringComparison.OrdinalIgnoreCase))
            {
                return sentence.Length <= MaxExampleLength ? sentence.Trim() : sentence[..MaxExampleLength].TrimEnd() + "…";
            }
        }

        return cue[..MaxExampleLength].TrimEnd() + "…";
    }

    [GeneratedRegex(@"[A-Za-z]+(?:['’][A-Za-z]+)*")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceSplit();

    private sealed class FormStats(string example)
    {
        public string Example { get; private set; } = example;

        /// <summary>Пример — самая короткая реплика хотя бы из четырёх слов: её проще прочитать, и в ней есть контекст.</summary>
        public void Consider(string cue)
        {
            bool full = WordCount(cue) >= 4;
            bool currentFull = WordCount(Example) >= 4;
            if (full && !currentFull || full == currentFull && cue.Length < Example.Length)
            {
                Example = cue;
            }
        }

        private static int WordCount(string text) => text.Count(c => c == ' ') + 1;

        public int Count { get; set; }

        public int Lowercase { get; set; }
    }

    private sealed class Group(string text, double zipf)
    {
        public string Text { get; } = text;

        public double Zipf { get; } = zipf;

        public int Count { get; set; }

        public SortedSet<string> Forms { get; } = new(StringComparer.Ordinal);

        public string? Example { get; set; }

        public string ExampleForm { get; set; } = string.Empty;

        public int ExampleCount { get; set; }

        public SubtitleWord ToWord() =>
            new(Text, Count, Forms.Take(4).ToList(), ShortExample(Example ?? string.Empty, ExampleForm), Math.Round(Zipf, 2));
    }
}

/// <summary>Уровень текста: самый низкий, на котором знакомо не меньше 95% слов (иначе C2). Для своих текстов.</summary>
public static class TextLevel
{
    public const double Coverage = 0.95;

    public static CefrLevel Estimate(string body, IWordFrequency frequency, Func<string, CefrLevel?> cefrOf)
    {
        IReadOnlyList<string> cues = body.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        HashSet<string> none = [];
        foreach (CefrLevel level in Enum.GetValues<CefrLevel>().Order())
        {
            SubtitleAnalysisResult r = SubtitleAnalyzer.Analyze(cues, new SubtitleKnowledge(level, none, frequency, cefrOf));
            if (r.Total == 0 || r.Known >= Coverage * r.Total)
            {
                return level;
            }
        }

        return Enum.GetValues<CefrLevel>().Max();
    }
}
