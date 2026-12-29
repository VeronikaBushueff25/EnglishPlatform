namespace EnglishPlatform.Exercises.Contracts;

public enum ExerciseMode
{
    Recognition,
    Recall,
}

/// <summary>Формат задания.</summary>
public enum ExerciseKind
{
    /// <summary>Знакомство с новым словом: без проверки.</summary>
    Introduce,

    /// <summary>Английское слово → выбрать перевод из вариантов.</summary>
    ChooseTranslation,

    /// <summary>Слово звучит → выбрать перевод.</summary>
    ListenChoose,

    /// <summary>Перевод → написать английское слово.</summary>
    TypeWord,

    /// <summary>Предложение из примера с пропуском → вписать слово.</summary>
    FillGap,

    /// <summary>Перевод → выбрать английское слово из вариантов. Лёгкая «разминка» перед вводом для проблемных слов.</summary>
    ChooseWord,

    /// <summary>
    /// Значение в контексте: предложение с многозначным словом → выбрать, что слово значит именно здесь.
    /// Неправильные варианты — другие значения того же слова (run: «управлять» против «бежать»).
    /// </summary>
    ChooseSense,
}

public enum AnswerVerdict
{
    Correct,

    /// <summary>Засчитано, но с ошибкой: опечатка, артикль, форма слова.</summary>
    Almost,

    Wrong,
}

/// <summary>Тип ошибки. На этапе 5 по этим тегам считаются слабые места.</summary>
public enum ErrorTag
{
    None,
    Typo,
    Article,
    WordForm,
    WrongWord,
    Empty,

    /// <summary>Не тот предлог во фразе: depend of вместо depend on.</summary>
    Preposition,
}

/// <summary>
/// Как часто давать тот или иной формат. Собирается из слабых мест пользователя: частые ошибки в формах слова —
/// больше пропусков в предложениях, частые опечатки — больше чистого ввода, плохо на слух — больше заданий на слух.
/// </summary>
/// <param name="SenseShare">Доля заданий «значение в контексте» при узнавании многозначного слова.</param>
public sealed record ExercisePreferences(double ListenShare, double GapShare, double SenseShare = 0.5)
{
    public static readonly ExercisePreferences Default = new(0.3, 0.6);
}

/// <summary>Слово глазами задания.</summary>
public sealed record ExerciseWord(
    Guid UserWordId,
    string Text,
    string Type,
    string? PartOfSpeech,
    string? Level,
    string? Transcription,
    IReadOnlyList<string> Translations,
    string? Example,
    string? ExampleTranslation,
    string? AudioUrl,
    Guid? LexemeId = null,
    int? Sense = null,
    IReadOnlyList<ExerciseSense>? OtherSenses = null);

/// <summary>Другое значение того же слова базы (для «значения в контексте» и знакомства со словом).</summary>
public sealed record ExerciseSense(int Index, string Meaning, bool InDictionary);

/// <summary>
/// Задание целиком, вместе с правильными ответами. Хранится на сервере (снимок попадает в журнал попыток),
/// клиенту уходит без ответов. <c>Synonyms</c> — слова из словаря пользователя с тем же переводом: при вводе слова
/// они тоже засчитываются («справиться» — handle или cope with).
/// </summary>
public sealed record ExerciseTask(
    Guid TaskId,
    ExerciseKind Kind,
    ExerciseWord Word,
    string Prompt,
    string? PromptNote,
    IReadOnlyList<string> Options,
    int? CorrectOption,
    IReadOnlyList<string> AcceptedAnswers,
    string? Sentence,
    string? SentenceTranslation,
    string? Hint,
    IReadOnlyList<string>? Synonyms = null,
    string? Highlight = null);

/// <param name="IsSynonym">Ответ — другое слово из словаря пользователя с тем же переводом: засчитан, но не как «легко».</param>
public sealed record CheckResult(AnswerVerdict Verdict, ErrorTag ErrorTag, string CorrectAnswer, string Explanation, bool IsSynonym = false);

/// <summary>Попытка ответа. <c>AttemptId</c> присылает клиент: повторная отправка того же ответа не учитывается дважды.</summary>
public sealed record AttemptRecord(
    Guid AttemptId,
    Guid UserId,
    Guid SessionId,
    Guid CardId,
    ExerciseTask Task,
    string Answer,
    bool UsedHint,
    int ElapsedMs,
    CheckResult Result,
    int Rating,
    DateTimeOffset AnsweredAt);

public interface IExerciseEngine
{
    /// <summary>Задание для слова. Для узнавания — выбор (иногда на слух), для вспоминания — ввод или пропуск в предложении.</summary>
    ExerciseTask Build(ExerciseWord word, ExerciseMode mode, IReadOnlyList<string> distractors, ExercisePreferences preferences);

    /// <summary>Разминка для проблемного слова: выбрать английское слово по переводу из вариантов.</summary>
    ExerciseTask BuildChooseWord(ExerciseWord word, IReadOnlyList<string> englishDistractors);

    ExerciseTask BuildIntroduction(ExerciseWord word);

    CheckResult Check(ExerciseTask task, string? answer);

    Task<AttemptRecord?> FindAttemptAsync(Guid userId, Guid attemptId, CancellationToken cancellationToken);

    Task RecordAsync(AttemptRecord attempt, CancellationToken cancellationToken);
}
