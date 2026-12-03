using EnglishPlatform.LearningSessions.Application;
using EnglishPlatform.SpacedRepetition.Contracts;
using EnglishPlatform.SpacedRepetition.Domain;
using EnglishPlatform.Vocabulary.Application;
using EnglishPlatform.Vocabulary.Domain;
using Shouldly;

namespace EnglishPlatform.Learning.Tests;

/// <summary>Подбор новых слов по частотности, «размытие» интервалов и порядок заданий в занятии.</summary>
public sealed class SmartLearningTests
{
    private sealed class FakeFrequency(Dictionary<string, double> zipf) : IWordFrequency
    {
        public double Word(string word) => zipf.TryGetValue(word, out double z) ? z : WordFrequencies.Unknown;
    }

    private static readonly FakeFrequency Frequency = new(new()
    {
        ["house"] = 5.4, ["kettle"] = 3.5, ["give"] = 6.1, ["up"] = 6.6, ["decide"] = 5.2, ["abandon"] = 4.0,
    });

    private static Lexeme Word(string text, CefrLevel level, params Guid[] categories) =>
        Lexeme.Create(new LexemeData(text, LexemeType.Word, null, null, level, null, [], [], categories), DateTimeOffset.UnixEpoch);

    [Fact]
    public void Phrase_is_not_more_frequent_than_its_rarest_word()
    {
        WordFrequencies.Of(Frequency, "house").ShouldBe(5.4);
        double giveUp = WordFrequencies.Of(Frequency, "give up");
        giveUp.ShouldBeLessThan(5.5);
        giveUp.ShouldBeGreaterThan(4.5);
        WordFrequencies.Of(Frequency, "serendipity").ShouldBe(WordFrequencies.Unknown);
    }

    [Fact]
    public void New_words_go_by_usefulness_not_by_alphabet()
    {
        var starter = new StarterWords(null!, null!, Frequency, TimeProvider.System);
        Guid user = Guid.NewGuid();
        Guid travel = Guid.NewGuid();
        Lexeme abandon = Word("abandon", CefrLevel.B1);
        Lexeme decide = Word("decide", CefrLevel.B1);
        Lexeme kettle = Word("kettle", CefrLevel.B1);
        Lexeme house = Word("house", CefrLevel.B2); // частое слово следующего уровня
        var ordered = new[] { abandon, decide, kettle, house }
            .OrderByDescending(l => starter.Usefulness(l, CefrLevel.B1, new HashSet<Guid>(), user))
            .Select(l => l.Text)
            .ToList();

        // Частое своего уровня — первым; ходовое слово следующего уровня — раньше редких своего.
        // Частоты разнесены больше, чем на разброс ±0.15 у каждого слова, иначе порядок зависел бы от случайного id.
        ordered.ShouldBe(["decide", "house", "abandon", "kettle"]);

        // Тема из целей поднимает слово.
        Lexeme kettleForTravel = Word("kettle", CefrLevel.B1, travel);
        starter.Usefulness(kettleForTravel, CefrLevel.B1, new HashSet<Guid> { travel }, user)
            .ShouldBeGreaterThan(starter.Usefulness(kettle, CefrLevel.B1, new HashSet<Guid> { travel }, user));
    }

    [Fact]
    public void Fuzz_spreads_long_intervals_but_keeps_short_ones()
    {
        DateTimeOffset now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        FsrsScheduler.Fuzz(now, now.AddDays(2), 123).ShouldBe(now.AddDays(2));

        var dues = Enumerable.Range(0, 200).Select(seed => (FsrsScheduler.Fuzz(now, now.AddDays(10), seed * 7919) - now).TotalDays).ToList();
        dues.ShouldAllBe(d => d >= 9 && d <= 11);
        dues.Distinct().Count().ShouldBeGreaterThan(1);
        // Один и тот же ключ — одна и та же дата.
        FsrsScheduler.Fuzz(now, now.AddDays(30), 42).ShouldBe(FsrsScheduler.Fuzz(now, now.AddDays(30), 42));
    }

    [Fact]
    public void Lesson_starts_with_problem_words_and_mixes_new_words_into_reviews()
    {
        QueuedCard Card(string name, bool isNew = false, bool problem = false) =>
            new(Guid.NewGuid(), Guid.NewGuid(), ReviewMode.Recognition, isNew, problem) { };
        var names = new Dictionary<QueuedCard, string>();
        QueuedCard Named(string name, bool isNew = false, bool problem = false)
        {
            QueuedCard c = Card(name, isNew, problem);
            names[c] = name;
            return c;
        }

        QueuedCard[] reviews = [Named("p1", problem: true), Named("r1"), Named("r2"), Named("r3"), Named("r4")];
        QueuedCard[] news = [Named("n1", isNew: true), Named("n2", isNew: true), Named("n3", isNew: true)];

        SessionService.Interleave(reviews, news).Select(c => names[c])
            .ShouldBe(["p1", "r1", "r2", "r3", "n1", "r4", "n2", "n3"]);
    }
}
