using System.Text.RegularExpressions;

namespace EnglishPlatform.Vocabulary.Application.Subtitles;

/// <summary>
/// Субтитры (.srt, .vtt, .ass/.ssa) или просто текст → реплики без номеров, таймкодов, тегов и звуковых пометок.
/// </summary>
public static partial class SubtitleText
{
    /// <summary>Реплики по порядку; пустые и чисто служебные отброшены.</summary>
    public static IReadOnlyList<string> Cues(string raw)
    {
        string text = raw.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('﻿');
        return IsAss(text) ? AssCues(text) : BlockCues(text);
    }

    /// <summary>Реплики абзацами по <paramref name="perParagraph"/> — чтобы читать субтитры как текст.</summary>
    public static string AsText(IReadOnlyList<string> cues, int perParagraph = 6) =>
        string.Join("\n\n", cues.Chunk(perParagraph).Select(chunk => string.Join(' ', chunk)));

    private static bool IsAss(string text) =>
        text.Contains("[Script Info]", StringComparison.OrdinalIgnoreCase) || text.Contains("\nDialogue:", StringComparison.Ordinal);

    /// <summary>ASS/SSA: текст — всё после девятой запятой строки Dialogue; {\…} — оформление, \N — перенос.</summary>
    private static List<string> AssCues(string text)
    {
        var cues = new List<string>();
        foreach (string line in text.Split('\n'))
        {
            if (!line.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int comma = -1;
            for (int i = 0; i < 9 && comma < line.Length; i++)
            {
                comma = line.IndexOf(',', comma + 1);
                if (comma < 0)
                {
                    break;
                }
            }

            if (comma < 0)
            {
                continue;
            }

            string body = line[(comma + 1)..].Replace("\\N", " ").Replace("\\n", " ").Replace("\\h", " ");
            AddCue(cues, body);
        }

        return cues;
    }

    /// <summary>SRT, VTT и обычный текст: блоки через пустую строку; номера, таймкоды и заголовки VTT пропускаем.</summary>
    private static List<string> BlockCues(string text)
    {
        var cues = new List<string>();
        foreach (string block in text.Split("\n\n"))
        {
            var lines = new List<string>();
            bool skip = false;
            foreach (string rawLine in block.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (line.StartsWith("WEBVTT", StringComparison.Ordinal) || line.StartsWith("NOTE", StringComparison.Ordinal)
                    || line.StartsWith("STYLE", StringComparison.Ordinal) || line.StartsWith("REGION", StringComparison.Ordinal))
                {
                    skip = true; // служебный блок VTT целиком
                    break;
                }

                if (line.Contains("-->", StringComparison.Ordinal) || CueNumber().IsMatch(line))
                {
                    continue;
                }

                lines.Add(line);
            }

            if (!skip && lines.Count > 0)
            {
                AddCue(cues, string.Join(' ', lines));
            }
        }

        return cues;
    }

    private static void AddCue(List<string> cues, string body)
    {
        string cleaned = Clean(body);
        if (cleaned.Length > 0 && Word().IsMatch(cleaned))
        {
            cues.Add(cleaned);
        }
    }

    /// <summary>Убирает теги, звуковые пометки [music] (laughs), ноты и имя говорящего «JOHN:».</summary>
    internal static string Clean(string body)
    {
        string s = Tag().Replace(body, " ");
        s = Styling().Replace(s, " ");
        s = SoundNote().Replace(s, " ");
        s = s.Replace('♪', ' ').Replace('♫', ' ').Replace('#', ' ');
        s = Speaker().Replace(s, " ");
        s = s.Replace("- ", " ", StringComparison.Ordinal).Trim(' ', '-');
        return Spaces().Replace(s, " ").Trim();
    }

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex CueNumber();

    [GeneratedRegex(@"<[^>]{0,80}>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\{[^}]{0,200}\}")]
    private static partial Regex Styling();

    [GeneratedRegex(@"\[[^\]]{0,80}\]|\([^)]{0,80}\)")]
    private static partial Regex SoundNote();

    /// <summary>«JOHN:» или «MAN 2:» в начале реплики или после тире.</summary>
    [GeneratedRegex(@"(^|(?<=-\s?))[A-Z][A-Z0-9 .']{1,24}:\s")]
    private static partial Regex Speaker();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[A-Za-z]{2,}")]
    private static partial Regex Word();
}
