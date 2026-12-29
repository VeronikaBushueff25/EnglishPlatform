using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Vocabulary.Domain;

public enum LexemeType
{
    Word,
    Phrase,
    Idiom,
    PhrasalVerb,
}

public enum PartOfSpeech
{
    Noun,
    Verb,
    Adjective,
    Adverb,
    Pronoun,
    Preposition,
    Conjunction,
    Determiner,
    Interjection,
    Numeral,
}

/// <summary>Откуда слово в общей базе: вручную администратором, стартовый набор, импорт файла, внешний словарь.</summary>
public enum LexemeSource
{
    Manual,
    Seed,
    Import,
    Dictionary,
}

public enum CefrLevel
{
    A1,
    A2,
    B1,
    B2,
    C1,
    C2,
}

/// <summary>Перевод единицы лексики на язык пользователя (в MVP русский). Класс, а не record: EF хранит его как owned-тип.</summary>
public sealed class LexemeTranslation(string language, string text)
{
    public string Language { get; private set; } = language;

    public string Text { get; private set; } = text;
}

/// <summary>Пример употребления и его перевод.</summary>
public sealed class LexemeExample(string text, string? translation)
{
    public string Text { get; private set; } = text;

    public string? Translation { get; private set; } = translation;
}

/// <summary>
/// Одно значение многозначного слова: свои переводы, часть речи, короткая подсказка (толкование из Викисловаря,
/// по-английски) и пример именно этого значения. run: «бежать» (He runs every morning) и «управлять» (She runs a shop).
/// </summary>
public sealed class LexemeSense
{
    public const int MaxTranslations = 3;
    public const int MaxHintLength = 120;

    private LexemeSense()
    {
        Translations = [];
    }

    public LexemeSense(IEnumerable<string> translations, PartOfSpeech? partOfSpeech, string? hint, LexemeExample? example)
    {
        Translations = translations.ToList();
        PartOfSpeech = partOfSpeech;
        Hint = hint;
        Example = example;
    }

    public List<string> Translations { get; private set; }

    public PartOfSpeech? PartOfSpeech { get; private set; }

    public string? Hint { get; private set; }

    public LexemeExample? Example { get; private set; }

    internal LexemeSense Without(ISet<string> removed) =>
        new(Translations.Where(t => !removed.Contains(t)), PartOfSpeech, Hint, Example);
}

/// <summary>Единица общей базы лексики: слово, фраза, идиома или фразовый глагол.</summary>
public sealed class Lexeme : Entity<Guid>
{
    public const int MaxTextLength = 128;
    public const int MaxTranscriptionLength = 128;
    public const int MaxTranslationLength = 256;
    public const int MaxExampleLength = 512;
    public const int MaxAudioUrlLength = 512;
    public const int MaxTranslations = 10;
    public const int MaxExamples = 10;
    public const int MaxSenses = 6;
    public const string DefaultLanguage = "ru";

    private Lexeme()
    {
        Text = string.Empty;
        NormalizedText = string.Empty;
        SearchText = string.Empty;
        Translations = [];
        Examples = [];
        CategoryIds = [];
        Senses = [];
    }

    private Lexeme(Guid id, DateTimeOffset now)
        : base(id)
    {
        Text = string.Empty;
        NormalizedText = string.Empty;
        SearchText = string.Empty;
        Translations = [];
        Examples = [];
        CategoryIds = [];
        Senses = [];
        CreatedAt = now;
        UpdatedAt = now;
    }

    public string Text { get; private set; }

    /// <summary>Текст для поиска и проверки дублей: нижний регистр, схлопнутые пробелы.</summary>
    public string NormalizedText { get; private set; }

    /// <summary>Строка для поиска: текст и все переводы в нижнем регистре.</summary>
    public string SearchText { get; private set; }

    public LexemeType Type { get; private set; }

    public PartOfSpeech? PartOfSpeech { get; private set; }

    /// <summary>Транскрипция IPA без косых скобок, например <c>ˈwɔːtə</c>.</summary>
    public string? Transcription { get; private set; }

    public CefrLevel? Level { get; private set; }

    /// <summary>Ссылка на запись произношения. Если пусто, клиент озвучивает текст синтезатором браузера.</summary>
    public string? AudioUrl { get; private set; }

    public List<LexemeTranslation> Translations { get; private set; }

    public List<LexemeExample> Examples { get; private set; }

    /// <summary>
    /// Значения многозначного слова (два и больше), по важности. Пусто — слово однозначное или значения ещё не разобраны:
    /// тогда работает общий список <see cref="Translations"/>. Он остаётся главным: значения его дополняют.
    /// </summary>
    public List<LexemeSense> Senses { get; private set; }

    /// <summary>Значения уже искали во внешнем словаре (нашлись или нет) — второй раз не идём.</summary>
    public bool SensesChecked { get; private set; }

    /// <summary>Категории (тематические наборы). Хранятся массивом uuid[] с GIN-индексом.</summary>
    public List<Guid> CategoryIds { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public LexemeSource Source { get; private set; }

    /// <summary>Добавлено автоматически (из внешнего словаря) и ещё не проверено администратором.</summary>
    public bool NeedsReview { get; private set; }

    /// <summary>
    /// Насколько слово употребительно, по шкале Zipf (7 — the, 5 — house, 3 — редкое; 0 — ещё не посчитано).
    /// Считается при сохранении по тексту слова — нужно для сортировки общей базы «сначала популярные».
    /// </summary>
    public double Frequency { get; private set; }

    public void SetFrequency(double zipf) => Frequency = Math.Max(0.001, Math.Round(zipf, 3)); // 0 значит «не посчитано»

    public static Lexeme Create(LexemeData data, DateTimeOffset now)
    {
        var lexeme = new Lexeme(Guid.CreateVersion7(), now);
        lexeme.Apply(data, now);
        return lexeme;
    }

    /// <summary>Слово из внешнего словаря: попадает в базу сразу, но помечается для проверки.</summary>
    public static Lexeme FromDictionary(LexemeData data, DateTimeOffset now)
    {
        Lexeme lexeme = Create(data, now);
        lexeme.Source = LexemeSource.Dictionary;
        lexeme.NeedsReview = true;
        return lexeme;
    }

    /// <summary>
    /// Правка администратором — это и есть проверка. Переводы, которые администратор убрал, уходят и из значений;
    /// если значимых значений осталось меньше двух, слово считается однозначным.
    /// </summary>
    public void Update(LexemeData data, DateTimeOffset now)
    {
        var before = Translations.Select(t => t.Text).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Apply(data, now);
        before.ExceptWith(Translations.Select(t => t.Text));
        if (before.Count > 0 && Senses.Count > 0)
        {
            SetSenses(Senses.Select(s => s.Without(before)).ToList(), now);
        }

        NeedsReview = false;
    }

    /// <summary>Значения разобрать заново (из словаря при следующем открытии или кнопкой в админке).</summary>
    public void ResetSenses(DateTimeOffset now)
    {
        Senses = [];
        SensesChecked = false;
        UpdatedAt = now;
    }

    /// <summary>
    /// Значения слова: пустые выбрасываются, перевод встречается только в первом значении, где он есть;
    /// меньше двух значений — слово однозначное (значения не храним).
    /// </summary>
    public void SetSenses(IEnumerable<LexemeSense> senses, DateTimeOffset now)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<LexemeSense> clean = [];
        foreach (LexemeSense sense in senses)
        {
            List<string> translations = sense.Translations
                .Select(TextNormalizer.Clean)
                .Where(t => t.Length is > 0 and <= MaxTranslationLength && seen.Add(t))
                .Take(LexemeSense.MaxTranslations)
                .ToList();
            if (translations.Count == 0)
            {
                continue;
            }

            string? hint = TextNormalizer.NullIfEmpty(sense.Hint);
            if (hint is { Length: > LexemeSense.MaxHintLength })
            {
                hint = hint[..(LexemeSense.MaxHintLength - 1)].TrimEnd() + "…";
            }

            LexemeExample? example = sense.Example is { } e && TextNormalizer.Clean(e.Text) is { Length: > 0 and <= MaxExampleLength } text
                ? new LexemeExample(text, TextNormalizer.NullIfEmpty(e.Translation))
                : null;
            clean.Add(new LexemeSense(translations, sense.PartOfSpeech, hint, example));
            if (clean.Count == MaxSenses)
            {
                break;
            }
        }

        Senses = clean.Count >= 2 ? clean : [];
        SensesChecked = true;
        UpdatedAt = now;
    }

    /// <summary>
    /// Дозаполнение из внешнего словаря: только пустые поля (транскрипция, часть речи, примеры), заполненное не трогаем.
    /// Возвращает, изменилось ли что-нибудь.
    /// </summary>
    public bool FillGaps(
        string? transcription,
        PartOfSpeech? partOfSpeech,
        IEnumerable<string> examples,
        DateTimeOffset now,
        CefrLevel? level = null,
        LexemeExample? translatedExample = null)
    {
        bool changed = false;
        if (Level is null && level is not null)
        {
            Level = level;
            changed = true;
        }

        // Пример с переводом — первым: его видит ученик в карточке и в заданиях с пропуском.
        if (translatedExample is { Translation.Length: > 0 } && !Examples.Any(e => e.Translation is not null))
        {
            Examples = [translatedExample, .. Examples.Where(e => e.Text != translatedExample.Text).Take(MaxExamples - 1).Select(e => new LexemeExample(e.Text, e.Translation))];
            changed = true;
        }

        if (Transcription is null && TextNormalizer.CleanTranscription(transcription) is { } ipa)
        {
            Transcription = ipa;
            changed = true;
        }

        if (PartOfSpeech is null && partOfSpeech is not null)
        {
            PartOfSpeech = partOfSpeech;
            changed = true;
        }

        if (Examples.Count == 0)
        {
            List<LexemeExample> added = examples.Select(TextNormalizer.Clean).Where(e => e.Length > 0).Take(MaxExamples)
                .Select(e => new LexemeExample(e, null)).ToList();
            if (added.Count > 0)
            {
                Examples = added;
                changed = true;
            }
        }

        if (changed)
        {
            UpdatedAt = now;
        }

        return changed;
    }

    public void MarkReviewed(DateTimeOffset now)
    {
        NeedsReview = false;
        UpdatedAt = now;
    }

    /// <summary>Перевод на язык пользователя; если его нет — на язык по умолчанию.</summary>
    public IReadOnlyList<string> TranslationsFor(string language)
    {
        List<string> own = Translations.Where(t => t.Language == language).Select(t => t.Text).ToList();
        return own.Count > 0 ? own : Translations.Where(t => t.Language == DefaultLanguage).Select(t => t.Text).ToList();
    }

    private void Apply(LexemeData data, DateTimeOffset now)
    {
        Text = TextNormalizer.Clean(data.Text);
        NormalizedText = TextNormalizer.Normalize(data.Text);
        Type = data.Type;
        PartOfSpeech = data.PartOfSpeech;
        Transcription = TextNormalizer.CleanTranscription(data.Transcription);
        Level = data.Level;
        AudioUrl = TextNormalizer.NullIfEmpty(data.AudioUrl);
        Translations = data.Translations
            .Select(t => new LexemeTranslation(t.Language.Trim().ToLowerInvariant(), TextNormalizer.Clean(t.Text)))
            .Where(t => t.Text.Length > 0)
            .DistinctBy(t => (t.Language, t.Text.ToLowerInvariant()))
            .Take(MaxTranslations)
            .ToList();
        Examples = data.Examples
            .Select(e => new LexemeExample(TextNormalizer.Clean(e.Text), TextNormalizer.NullIfEmpty(e.Translation)))
            .Where(e => e.Text.Length > 0)
            .Take(MaxExamples)
            .ToList();
        CategoryIds = data.CategoryIds.Distinct().ToList();
        SearchText = TextNormalizer.SearchKey(Text, Translations.Select(t => t.Text));
        UpdatedAt = now;
    }

    public void SetLevel(CefrLevel level, DateTimeOffset now)
    {
        Level = level;
        UpdatedAt = now;
    }

    public void AddCategory(Guid categoryId, DateTimeOffset now)
    {
        if (!CategoryIds.Contains(categoryId))
        {
            CategoryIds = [.. CategoryIds, categoryId];
            UpdatedAt = now;
        }
    }

    public void RemoveCategory(Guid categoryId, DateTimeOffset now)
    {
        if (CategoryIds.Remove(categoryId))
        {
            UpdatedAt = now;
        }
    }
}

/// <summary>Поля единицы лексики при создании и правке.</summary>
/// <summary>Данные слова общей базы (создание, правка, импорт).</summary>
public sealed record LexemeData(
    string Text,
    LexemeType Type,
    PartOfSpeech? PartOfSpeech,
    string? Transcription,
    CefrLevel? Level,
    string? AudioUrl,
    IReadOnlyCollection<LexemeTranslation> Translations,
    IReadOnlyCollection<LexemeExample> Examples,
    IReadOnlyCollection<Guid> CategoryIds);
