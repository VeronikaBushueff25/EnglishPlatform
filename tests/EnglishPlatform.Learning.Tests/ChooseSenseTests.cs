using EnglishPlatform.Exercises.Application;
using EnglishPlatform.Exercises.Contracts;
using Shouldly;

namespace EnglishPlatform.Learning.Tests;

/// <summary>«Значение в контексте»: многозначное слово в предложении, варианты — другие значения того же слова.</summary>
public sealed class ChooseSenseTests
{
    private static ExerciseWord Run(string? example = "My aunt runs a small bakery.", params ExerciseSense[] others) => new(
        Guid.NewGuid(), "run", "Word", "Verb", "A1", null, ["управлять", "руководить"], example, null, null,
        Guid.NewGuid(), 2, others.Length > 0 ? others : [new(0, "бегать, бежать", false), new(1, "течь", false)]);

    [Fact]
    public void Options_are_other_senses_and_the_word_is_highlighted()
    {
        ExerciseTask task = new ExerciseFactory(new Random(3)).ChooseSense(Run(), ["яблоко", "окно", "стол"])!;

        task.Kind.ShouldBe(ExerciseKind.ChooseSense);
        task.Sentence.ShouldBe("My aunt runs a small bakery.");
        task.Highlight.ShouldBe("runs");
        task.SentenceTranslation.ShouldBeNull();
        task.Options.Count.ShouldBe(4);
        task.Options.ShouldContain("бегать, бежать");
        task.Options.ShouldContain("течь");
        task.Options[task.CorrectOption!.Value].ShouldBe("управлять, руководить");
    }

    [Fact]
    public void Without_the_word_in_the_example_there_is_no_task()
    {
        new ExerciseFactory(new Random(1)).ChooseSense(Run("She is the boss."), ["яблоко"]).ShouldBeNull();
        new ExerciseFactory(new Random(1)).ChooseSense(Run(null), ["яблоко"]).ShouldBeNull();
    }

    [Fact]
    public void Recognition_of_a_polysemous_word_uses_the_context_task_by_share()
    {
        var factory = new ExerciseFactory(new Random(5));
        var always = new ExercisePreferences(0, 0.6, SenseShare: 1);
        var never = ExercisePreferences.Default with { SenseShare = 0, ListenShare = 0 };

        factory.Build(Run(), ExerciseMode.Recognition, ["яблоко", "окно", "стол"], always).Kind.ShouldBe(ExerciseKind.ChooseSense);
        factory.Build(Run(), ExerciseMode.Recognition, ["яблоко", "окно", "стол"], never).Kind.ShouldBe(ExerciseKind.ChooseTranslation);
    }

    [Fact]
    public void Wrong_other_sense_is_explained()
    {
        ExerciseTask task = new ExerciseFactory(new Random(3)).ChooseSense(Run(), ["яблоко", "окно", "стол"])!;
        int wrong = task.Options.ToList().IndexOf("бегать, бежать");

        CheckResult result = AnswerChecker.Check(task, wrong.ToString());

        result.Verdict.ShouldBe(AnswerVerdict.Wrong);
        result.Explanation.ShouldContain("тоже значение этого слова");
        AnswerChecker.Check(task, task.CorrectOption.ToString()).Verdict.ShouldBe(AnswerVerdict.Correct);
    }
}
