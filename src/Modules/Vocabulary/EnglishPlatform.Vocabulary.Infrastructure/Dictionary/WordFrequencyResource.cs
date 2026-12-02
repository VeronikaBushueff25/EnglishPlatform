using EnglishPlatform.Vocabulary.Application;

namespace EnglishPlatform.Vocabulary.Infrastructure.Dictionary;

/// <summary>Встроенный список частотности (Seed/word-frequency.csv: wordfreq, CC BY-SA 4.0 — см. заголовок файла).</summary>
internal sealed class WordFrequencyResource : IWordFrequency
{
    private readonly Dictionary<string, double> _zipf = Load();

    public double Word(string word) => _zipf.TryGetValue(word.ToLowerInvariant(), out double zipf) ? zipf : WordFrequencies.Unknown;

    private static Dictionary<string, double> Load()
    {
        using Stream stream = typeof(WordFrequencyResource).Assembly.GetManifestResourceStream("Seed.word-frequency.csv")
            ?? throw new InvalidOperationException("Не найден встроенный ресурс Seed.word-frequency.csv");
        using var reader = new StreamReader(stream);
        var result = new Dictionary<string, double>(50_000, StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            int semicolon = line.IndexOf(';');
            if (semicolon > 0 && double.TryParse(line.AsSpan(semicolon + 1), System.Globalization.CultureInfo.InvariantCulture, out double zipf))
            {
                result[line[..semicolon]] = zipf;
            }
        }

        return result;
    }
}
