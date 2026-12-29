using System.Collections.Concurrent;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Domain;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Внешний словарь для тестов: несколько статей и счётчик обращений (проверить, что второй раз идём в базу).</summary>
public sealed class FakeDictionarySource : IDictionarySource
{
    private static readonly Dictionary<string, DictionaryEntry[]> Entries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["serendipity"] = [new("serendipity", LexemeType.Word, PartOfSpeech.Noun, "ˌserənˈdɪpəti", ["счастливая случайность"], ["It was pure serendipity."], null)],
        ["oversleep"] = [new("oversleep", LexemeType.Word, PartOfSpeech.Verb, "ˌəʊvəˈsliːp", ["проспать"], ["I overslept and missed the bus."], null)],
        ["overslept"] = [new("overslept", LexemeType.Word, PartOfSpeech.Verb, null, [], [], "oversleep")],
        ["get over"] = [new("get over", LexemeType.PhrasalVerb, PartOfSpeech.Verb, "ˌɡet ˈəʊvə", ["пережить", "оправиться"], [], null)],
        // Слова тем (FakeTopicWordSource).
        ["otter"] = [new("otter", LexemeType.Word, PartOfSpeech.Noun, "ˈɒtə", ["выдра"], [], null, "An aquatic carnivorous mammal")],
        ["walrus"] = [new("walrus", LexemeType.Word, PartOfSpeech.Noun, "ˈwɔːlrəs", ["морж"], [], null, "A large Arctic marine mammal")],
        ["badger"] = [new("badger", LexemeType.Word, PartOfSpeech.Noun, "ˈbædʒə", ["барсук"], [], null, "A burrowing mammal")],
        ["puppy"] = [new("puppy", LexemeType.Word, PartOfSpeech.Noun, "ˈpʌpi", ["щенок"], [], null)],
        ["sea otter"] = [new("sea otter", LexemeType.Phrase, PartOfSpeech.Noun, null, ["калан"], [], null, "A marine mammal of the Pacific coast")],
        ["break the ice"] = [new("break the ice", LexemeType.Idiom, PartOfSpeech.Verb, null, ["растопить лёд"], [], null, "To start a conversation")],
        // В категории «Животные», но толкуется не о животных — в тему не попадёт.
        ["drop"] = [new("drop", LexemeType.Word, PartOfSpeech.Noun, "drɒp", ["капля"], [], null, "A small mass of liquid")],
        // Многозначное (выдуманное, чтобы не встретиться с общей базой): «вести» машину и «руководить» делом.
        ["flarnish"] = [new("flarnish", LexemeType.Word, PartOfSpeech.Verb, "ˈflɑːnɪʃ", ["водить", "руководить"], [], null, null,
            [new DictionarySense("to drive a vehicle", ["водить", "вести"]), new DictionarySense("to manage", ["руководить", "управлять"])])],
        ["glimmerwick"] = [new("glimmerwick", LexemeType.Word, PartOfSpeech.Verb, null, ["мерцать", "обманывать"], [], null, null,
            [new DictionarySense("to glow faintly", ["мерцать", "светиться"]), new DictionarySense("to cheat", ["обманывать"])])],
        ["quixotic"] = [
            new("quixotic", LexemeType.Word, PartOfSpeech.Adjective, "kwɪkˈsɒtɪk", ["донкихотский", "мечтательный"], [], null),
            new("quixotic", LexemeType.Word, PartOfSpeech.Noun, "kwɪkˈsɒtɪk", ["мечтатель"], [], null),
        ],
    };

    public ConcurrentDictionary<string, int> Calls { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyList<DictionaryEntry>> LookupAsync(string text, CancellationToken cancellationToken)
    {
        Calls.AddOrUpdate(text, 1, (_, n) => n + 1);
        return Task.FromResult<IReadOnlyList<DictionaryEntry>>(Entries.TryGetValue(text, out DictionaryEntry[]? entries) ? entries : []);
    }
}

/// <summary>Примеры с переводом для тестов (вместо Tatoeba).</summary>
public sealed class FakeExampleSource : IExampleSource
{
    public Task<TranslatedExample?> FindAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult(text.ToLowerInvariant() switch
        {
            "serendipity" => new TranslatedExample("Meeting her was pure serendipity.", "Встреча с ней была счастливой случайностью."),
            "oversleep" => new TranslatedExample("I overslept again.", "Я опять проспал."),
            _ => (TranslatedExample?)null,
        });

    public async Task<IReadOnlyList<TranslatedExample>> FindManyAsync(string text, CancellationToken cancellationToken) =>
        text.ToLowerInvariant() switch
        {
            "flarnish" => [new("She flarnishes a big company.", "Она руководит большой компанией."), new("He flarnishes a truck.", "Он водит грузовик.")],
            "glimmerwick" => [new("The old lamp glimmerwicks in the dark.", "Старая лампа мерцает в темноте."), new("He glimmerwicked his partner.", "Он обманул своего партнёра.")],
            _ => await FindAsync(text, cancellationToken) is { } one ? [one] : [],
        };
}

/// <summary>Источник слов тем для тестов: без сети.</summary>
public sealed class FakeTopicWordSource : EnglishPlatform.Vocabulary.Application.Topics.ITopicWordSource
{
    public Task<IReadOnlyList<string>> CategoryMembersAsync(string category, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(category switch
        {
            // Имя собственное, длинное выражение и редкое слово в тему не попадут.
            "Animals" => ["walrus", "Lassie", "otter", "an animal with very long name", "xqzwv", "badger", "drop", "sea otter"],
            "English idioms" => ["break the ice", "Ice Age", "ice"],
            _ => [],
        });

    public Task<IReadOnlyList<string>> RelatedWordsAsync(string seed, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(seed switch
        {
            "puppy" => ["otter", "Rex"],
            "animals" => ["mammal", "beast", "wildlife"],
            _ => [],
        });
}
