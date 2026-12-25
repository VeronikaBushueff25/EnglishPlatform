using EnglishPlatform.Vocabulary.Application;
using EnglishPlatform.Vocabulary.Application.Subtitles;
using EnglishPlatform.Vocabulary.Domain;
using Shouldly;

namespace EnglishPlatform.Vocabulary.Tests;

public sealed class SubtitleTests
{
    private sealed class Frequency(Dictionary<string, double> zipf) : IWordFrequency
    {
        public double Word(string word) => zipf.TryGetValue(word, out double z) ? z : WordFrequencies.Unknown;
    }

    private static readonly Frequency Zipf = new(new()
    {
        ["i"] = 7, ["you"] = 7, ["the"] = 7.7, ["a"] = 7.4, ["to"] = 7.4, ["is"] = 7, ["it"] = 7, ["don't"] = 6.2, ["know"] = 6.3,
        ["we"] = 6.8, ["have"] = 6.8, ["go"] = 6.3, ["need"] = 6, ["help"] = 5.8, ["please"] = 5.6, ["what"] = 6.8, ["are"] = 6.9,
        ["doing"] = 5.9, ["here"] = 6.2, ["warrant"] = 3.6, ["suspect"] = 4.2, ["suspects"] = 3.6, ["mom"] = 5.4, ["it's"] = 6.5, ["two"] = 6.3,
    });

    private static SubtitleKnowledge Knowledge(CefrLevel level = CefrLevel.B1, params string[] mine) =>
        new(level, mine.ToHashSet(), Zipf, text => text switch { "suspect" => CefrLevel.B2, "warrant" => CefrLevel.C1, _ => null });

    [Fact]
    public void Srt_is_cleaned_of_numbers_timecodes_tags_and_sounds()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:03,000\r\n<i>Ross, what are you doing here?</i>\r\n\r\n" +
                           "2\r\n00:00:04,000 --> 00:00:06,000\r\n[DOOR SLAMS]\r\n\r\n" +
                           "3\r\n00:00:07,000 --> 00:00:09,000\r\nMONICA: We need a warrant.\r\n- Please!\r\n";

        SubtitleText.Cues(srt).ShouldBe(["Ross, what are you doing here?", "We need a warrant. Please!"]);
    }

    [Fact]
    public void Vtt_and_ass_are_supported()
    {
        const string vtt = "WEBVTT\n\nNOTE made by hand\n\n00:01.000 --> 00:02.000 align:start\nI don't know.\n";
        SubtitleText.Cues(vtt).ShouldBe(["I don't know."]);

        const string ass = "[Script Info]\nTitle: x\n\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n" +
                           "Dialogue: 0,0:00:01.00,0:00:02.00,Default,,0,0,0,,{\\i1}We need help,{\\i0}\\Nplease.\n";
        SubtitleText.Cues(ass).ShouldBe(["We need help, please."]);
    }

    [Fact]
    public void Names_and_fillers_are_not_counted_and_rare_words_are_ranked_by_count()
    {
        string[] cues =
        [
            "Ross, what are you doing here?",
            "Uh, we need a warrant.",
            "The suspect is here. I know the suspect.",
            "Two suspects, Ross. We need a warrant to go.",
        ];

        SubtitleAnalysisResult result = SubtitleAnalyzer.Analyze(cues, Knowledge());

        result.Names.ShouldBe(2); // Ross ×2
        result.ToLearn.Select(w => w.Text).ShouldBe(["suspect", "warrant"]); // suspects → suspect; B2 и C1 выше B1
        result.ToLearn[0].Count.ShouldBe(3);
        result.ToLearn[0].Forms.ShouldBe(["suspect", "suspects"]);
        result.ToLearn[1].Example.ShouldBe("Uh, we need a warrant.");
        result.Total.ShouldBe(result.Known + 5);
    }

    [Fact]
    public void Own_words_and_higher_level_make_words_known()
    {
        string[] cues = ["We need a warrant.", "The suspect is here."];

        SubtitleAnalysisResult mine = SubtitleAnalyzer.Analyze(cues, Knowledge(CefrLevel.B1, "warrant"));
        mine.ToLearn.Select(w => w.Text).ShouldBe(["suspect"]);
        mine.MyWords.Select(w => w.Text).ShouldBe(["warrant"]);
        mine.Mine.ShouldBe(1);

        SubtitleAnalysisResult advanced = SubtitleAnalyzer.Analyze(cues, Knowledge(CefrLevel.C1));
        advanced.ToLearn.ShouldBeEmpty();
        advanced.Known.ShouldBe(advanced.Total);
    }

    [Fact]
    public void Needed_counts_words_until_target_coverage()
    {
        SubtitleWord W(int count) => new("w" + count, count, [], "", 3);
        SubtitleWord[] toLearn = [W(5), W(3), W(2)];

        SubtitleAnalyzer.Needed(toLearn, total: 100, known: 85, target: 0.90).ShouldBe(1);
        SubtitleAnalyzer.Needed(toLearn, total: 100, known: 85, target: 0.95).ShouldBe(3);
        SubtitleAnalyzer.Needed(toLearn, total: 100, known: 95, target: 0.95).ShouldBe(0);
        SubtitleAnalyzer.Needed(toLearn, total: 100, known: 80, target: 0.95).ShouldBe(-1);
    }

    [Fact]
    public void Possessive_of_a_name_is_still_a_name()
    {
        SubtitleAnalysisResult result = SubtitleAnalyzer.Analyze(["It's Rachel's mom."], Knowledge());
        result.Names.ShouldBe(1);
        result.ToLearn.ShouldBeEmpty();
    }
}
