using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Domain;
using Shouldly;

namespace EnglishPlatform.Learning.Tests;

/// <summary>Значения многозначных слов: из групп переводов Викисловаря, с примером к каждому значению.</summary>
public sealed class SenseBuilderTests
{
    private static IReadOnlyList<DictionaryEntry> Load(string word) =>
        WiktionaryParser.Parse(word, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "wiktionary", word + ".jsonl")));

    private static DictionaryEntry Run(params DictionarySense[] senses) =>
        new("run", LexemeType.Word, PartOfSpeech.Verb, null, senses.SelectMany(s => s.Translations).ToList(), [], null, null, senses);

    [Fact]
    public void Wiktionary_translation_groups_become_senses()
    {
        DictionaryEntry entry = Load("work out")[0];

        entry.Senses.ShouldNotBeNull();
        entry.Senses.Count.ShouldBeGreaterThanOrEqualTo(4);
        entry.Senses[0].Translations.ShouldContain("рассчитывать");
        entry.Senses.ShouldContain(s => s.Translations.Contains("получаться"));
        entry.Senses.ShouldAllBe(s => s.Translations.Count <= LexemeSense.MaxTranslations);
    }

    [Fact]
    public void Each_sense_gets_an_example_with_its_translation()
    {
        DictionaryEntry run = Run(
            new DictionarySense("to move swiftly", ["бежать", "бегать"]),
            new DictionarySense("to manage", ["управлять", "руководить"]));
        LexemeExample shop = new("She runs a small shop.", "Она управляет небольшим магазином.");
        LexemeExample park = new("He runs in the park every morning.", "Он бегает в парке каждое утро.");

        List<LexemeSense> senses = SenseBuilder.Build([run], null, [shop, park]);

        senses.Count.ShouldBe(2);
        senses[0].Translations.ShouldBe(["бежать", "бегать"]);
        senses[0].Example.ShouldBe(park);
        senses[1].Hint.ShouldBe("to manage");
        senses[1].Example.ShouldBe(shop);
    }

    [Fact]
    public void Example_matching_two_senses_is_not_assigned()
    {
        DictionaryEntry run = Run(new DictionarySense(null, ["бежать"]), new DictionarySense(null, ["управлять"]));

        List<LexemeSense> senses = SenseBuilder.Build([run], null, [new LexemeExample("Run!", "Он бежит и управляет.")]);

        senses.ShouldAllBe(s => s.Example == null);
    }

    [Fact]
    public void Existing_word_keeps_its_translations_first_and_loses_none()
    {
        DictionaryEntry run = Run(
            new DictionarySense("to move swiftly", ["бежать", "бегать"]),
            new DictionarySense("to manage", ["управлять"]),
            new DictionarySense("of colours", ["линять"]));

        // В базе администратор оставил «управлять, бежать, работать»: «линять» — не значение этого слова у нас.
        List<LexemeSense> senses = SenseBuilder.Build([run], ["управлять", "бежать", "работать"], []);

        senses.Select(s => s.Translations[0]).ShouldBe(["управлять", "бежать", "работать"]);
        senses.ShouldNotContain(s => s.Translations.Contains("линять"));
    }

    [Fact]
    public void Stems_match_russian_word_forms()
    {
        SenseBuilder.Matches("Он управляет заводом.", SenseBuilder.StemsOf("управлять").ToList()).ShouldBeTrue();
        SenseBuilder.Matches("Она бежит домой.", SenseBuilder.StemsOf("бежать").ToList()).ShouldBeTrue();
        SenseBuilder.Matches("Ёлка стоит.", SenseBuilder.StemsOf("елка").ToList()).ShouldBeTrue();
        SenseBuilder.Matches("Он спит.", SenseBuilder.StemsOf("бежать").ToList()).ShouldBeFalse();
    }

    [Fact]
    public void Lexeme_keeps_senses_only_for_two_or_more_and_without_repeats()
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        Lexeme lexeme = Lexeme.Create(new LexemeData("run", LexemeType.Word, PartOfSpeech.Verb, null, null, null,
            [new LexemeTranslation("ru", "бежать"), new LexemeTranslation("ru", "управлять")], [], []), now);

        lexeme.SetSenses([new LexemeSense(["бежать"], null, null, null)], now);
        lexeme.Senses.ShouldBeEmpty();
        lexeme.SensesChecked.ShouldBeTrue();

        lexeme.SetSenses([new LexemeSense(["бежать", "бегать"], null, null, null), new LexemeSense(["бегать", "управлять"], null, null, null)], now);
        lexeme.Senses.Count.ShouldBe(2);
        lexeme.Senses[1].Translations.ShouldBe(["управлять"]);

        // Администратор убрал «управлять» — остаётся одно значение, слово однозначное.
        lexeme.Update(new LexemeData("run", LexemeType.Word, PartOfSpeech.Verb, null, null, null,
            [new LexemeTranslation("ru", "бежать")], [], []), now);
        lexeme.Senses.ShouldBeEmpty();
    }
}
