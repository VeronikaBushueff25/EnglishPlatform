using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Topics;
using EnglishPlatform.Vocabulary.Domain;
using Shouldly;

namespace EnglishPlatform.Vocabulary.Tests;

public sealed class TopicTests
{
    [Fact]
    public void Catalog_has_unique_slugs_and_keeps_starter_categories()
    {
        TopicCatalog.All.Select(t => t.Slug).ShouldBeUnique();
        TopicCatalog.All.Count.ShouldBeGreaterThan(100);
        TopicCatalog.Find("food").ShouldNotBeNull();
        TopicCatalog.All.ShouldAllBe(t => t.Slug.Length <= 64 && !t.Slug.StartsWith(TopicWords.QueryPrefix));
    }

    [Theory]
    [InlineData("живо", "Животные", 0)]
    [InlineData("ногт", "Маникюр и ногти", 1)]
    [InlineData("тела", "Части тела", 1)]
    [InlineData("кошк", "Еда", -1)]
    [InlineData("", "Еда", 2)]
    public void Ranks_topics_by_name_and_aliases(string key, string name, int expected) =>
        TopicWords.Rank(key, name, TopicCatalog.All.First(t => t.Name == name).Aliases).ShouldBe(expected);

    [Theory]
    [InlineData("otter", true)]
    [InlineData("nail polish", true)]
    [InlineData("mani-pedi", true)]
    [InlineData("Lassie", false)]
    [InlineData("an animal with long name", false)]
    [InlineData("C-section", false)]
    [InlineData("x", false)]
    public void Keeps_common_words_and_short_phrases(string text, bool expected) =>
        TopicWords.IsCommonForm(text).ShouldBe(expected);

    [Fact]
    public void Keeps_words_whose_main_meaning_is_about_the_topic()
    {
        DictionaryEntry Entry(string? glosses) => new("w", LexemeType.Word, PartOfSpeech.Noun, null, ["перевод"], [], null, glosses);
        HashSet<string> keys = ["fabric", "cloth", "textile", "yarn"];

        TopicWords.IsOnTopic([Entry("A strong cotton fabric used for clothes")], keys).ShouldBeTrue();
        TopicWords.IsOnTopic([Entry("Fabrics woven from wool")], keys).ShouldBeTrue();
        TopicWords.IsOnTopic([Entry("To pronounce words aloud")], keys).ShouldBeFalse();
        TopicWords.IsOnTopic([Entry(null)], keys).ShouldBeFalse();
        TopicWords.Stem("dishes").ShouldBe("dish");
        TopicWords.Stem("textiles").ShouldBe("textile");
        TopicWords.Stem("berries").ShouldBe("berry");
    }
}
