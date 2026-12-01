using EnglishPlatform.Grammar.Domain;
using EnglishPlatform.Grammar.Infrastructure.Seed;
using Shouldly;

namespace EnglishPlatform.Learning.Tests;

public sealed class FindErrorTests
{
    [Fact]
    public void Error_is_the_differing_words_between_wrong_and_correct()
    {
        ErrorSentence.Locate("She don't like coffee.", "She doesn't like coffee.").ShouldBe(new ErrorSpan(1, 1, "doesn't"));
        // Слово лишнее — исправление пустое.
        ErrorSentence.Locate("I am agree with you.", "I agree with you.").ShouldBe(new ErrorSpan(1, 1, ""));
        // Порядок слов: ошибка — оба переставленных слова.
        ErrorSentence.Locate("What time it is?", "What time is it?").ShouldBe(new ErrorSpan(2, 2, "is it?"));
        ErrorSentence.Locate("Look! It rain.", "Look! It is raining.").ShouldBe(new ErrorSpan(2, 1, "is raining."));
    }

    [Fact]
    public void Pairs_without_a_clickable_error_are_rejected()
    {
        ErrorSentence.Problem("I like tea.", "I like tea.").ShouldNotBeNull();
        // В исправлении слово только добавлено — нажать не на что.
        ErrorSentence.Problem("She going home.", "She is going home.").ShouldNotBeNull();
        ErrorSentence.Problem("I like tea very much.", "We all really enjoy coffee.").ShouldNotBeNull();
        ErrorSentence.Problem("He play tennis.", "He plays tennis.").ShouldBeNull();
    }

    [Fact]
    public void Every_seed_sentence_has_exactly_one_clickable_error_and_levels_are_covered()
    {
        foreach (ErrorSentenceData s in FindErrorSeed.All)
        {
            ErrorSentence.Problem(s.Wrong, s.Correct).ShouldBeNull($"«{s.Wrong}»");
            s.Explanation.ShouldNotBeNullOrWhiteSpace();
            ErrorSentence.Levels.ShouldContain(s.Level);
        }

        FindErrorSeed.All.Select(s => ErrorSentence.Normalize(s.Wrong)).ShouldBeUnique();
        foreach (string level in ErrorSentence.Levels)
        {
            FindErrorSeed.All.Count(s => s.Level == level).ShouldBeGreaterThanOrEqualTo(level == "C2" ? 8 : 20, level);
        }
    }
}
