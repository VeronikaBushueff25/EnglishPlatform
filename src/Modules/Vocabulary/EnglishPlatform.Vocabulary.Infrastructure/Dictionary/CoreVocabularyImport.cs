using System.ComponentModel.DataAnnotations;
using EnglishPlatform.Vocabulary.Application;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Topics;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Vocabulary.Domain;
using EnglishPlatform.Vocabulary.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Vocabulary.Infrastructure.Dictionary;

/// <summary>
/// Что пополнять. <c>Type</c>: слова (по умолчанию) — из списков CEFR выбранных уровней (<c>Levels</c>) и части речи;
/// фразовые глаголы, идиомы и фразы — из списков Викисловаря. <c>Topic</c> — слаг темы или свой запрос: тогда слова
/// темы (с теми же фильтрами типа и части речи). <c>Limit</c> — сколько добавить, пусто — все.
/// </summary>
public sealed record StartCoreImportRequest(
    IReadOnlyList<CefrLevel>? Levels,
    [property: Range(1, 20000)] int? Limit,
    LexemeType? Type = null,
    PartOfSpeech? PartOfSpeech = null,
    [property: MaxLength(TopicWords.MaxQueryLength)] string? Topic = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Topic) && Type is null or LexemeType.Word && (Levels is null || Levels.Count == 0))
        {
            yield return new ValidationResult("Выберите хотя бы один уровень", [nameof(Levels)]);
        }
    }
}

/// <summary>
/// Состояние пополнения базы: сколько проверено, сколько добавлено, на каком слове сейчас. <c>Label</c> — что пополняется
/// («Идиомы», «Тема «Еда»»), <c>Note</c> — почему остановилось раньше (словарь не ответил).
/// </summary>
public sealed record CoreImportStatusDto(
    bool Running,
    IReadOnlyList<CefrLevel> Levels,
    int Total,
    int Processed,
    int Added,
    int Missing,
    string? Current,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int BaseSize,
    string? Label = null,
    string? Note = null);

/// <summary>
/// Пополнение общей базы ядром лексики: слова списков CEFR нужных уровней, которых ещё нет в базе, берутся из
/// внешнего словаря по одному с паузой (бережно к источнику). Сначала самые употребительные (по частотности wordfreq),
/// а не по алфавиту — если остановить на полпути или задать лимит, в базе окажутся нужные слова. Идёт в фоне;
/// повторный запуск пропускает уже добавленное.
/// Один экземпляр на процесс — для MVP с одним API этого достаточно.
/// </summary>
public sealed class CoreVocabularyImport(
    IServiceScopeFactory scopes,
    ICefrLevels levels,
    IWordFrequency frequency,
    TimeProvider time,
    ILogger<CoreVocabularyImport> logger)
    : BackgroundService
{
    /// <summary>Пауза между запросами к внешнему словарю.</summary>
    public static TimeSpan Pause { get; set; } = TimeSpan.FromMilliseconds(400);

    private readonly Lock _lock = new();
    private CancellationTokenSource? _current;
    private TaskCompletionSource<StartCoreImportRequest> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Списки Викисловаря для выражений: фразовые глаголы, идиомы, устойчивые фразы.</summary>
    public static readonly IReadOnlyDictionary<LexemeType, string> PhraseCategories = new Dictionary<LexemeType, string>
    {
        [LexemeType.PhrasalVerb] = "English phrasal verbs",
        [LexemeType.Idiom] = "English idioms",
        [LexemeType.Phrase] = "English set phrases",
    };

    /// <summary>Выражения длиннее этого не берём: ученику они мало что дают.</summary>
    private const int MaxWordsInExpression = 5;

    /// <summary>Сколько слов темы добавлять за один шаг; пауза — между шагами.</summary>
    private const int TopicStep = 20;
    private CoreImportStatusDto _status = new(false, [], 0, 0, 0, 0, null, null, null, 0);

    public CoreImportStatusDto Status
    {
        get
        {
            lock (_lock)
            {
                return _status;
            }
        }
    }

    /// <summary>false — пополнение уже идёт.</summary>
    public bool Start(IReadOnlyList<CefrLevel> levelsToImport, int? limit) => Start(new StartCoreImportRequest(levelsToImport, limit));

    /// <summary>false — пополнение уже идёт.</summary>
    public bool Start(StartCoreImportRequest request)
    {
        lock (_lock)
        {
            if (_status.Running)
            {
                return false;
            }

            _status = _status with
            {
                Running = true, Levels = request.Levels ?? [], Processed = 0, Added = 0, Missing = 0, Total = 0,
                StartedAt = time.GetUtcNow(), FinishedAt = null, Label = LabelOf(request), Note = null,
            };
            _request.TrySetResult(request);
            return true;
        }
    }

    private static string LabelOf(StartCoreImportRequest request)
    {
        string type = request.Type switch
        {
            LexemeType.PhrasalVerb => "фразовые глаголы",
            LexemeType.Idiom => "идиомы",
            LexemeType.Phrase => "фразы",
            _ => "слова",
        };
        return string.IsNullOrWhiteSpace(request.Topic)
            ? request.Type is null or LexemeType.Word ? $"Слова уровней {string.Join(", ", request.Levels ?? [])}" : char.ToUpperInvariant(type[0]) + type[1..]
            : $"Тема «{request.Topic.Trim()}»: {type}";
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _current?.Cancel();
        }
    }

    public async Task<int> BaseSizeAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VocabularyDb>().Lexemes.CountAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            StartCoreImportRequest request = await _request.Task.WaitAsync(stoppingToken);
            using var run = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            lock (_lock)
            {
                _current = run;
                _request = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(request.Topic))
                {
                    await RunTopicAsync(request, run.Token);
                }
                else if (request.Type is { } type && PhraseCategories.TryGetValue(type, out string? category))
                {
                    await RunExpressionsAsync(category, type, request.Limit, run.Token);
                }
                else
                {
                    await RunAsync(request.Levels ?? [], request.PartOfSpeech, request.Limit, run.Token);
                }
            }
            catch (OperationCanceledException)
            {
                logger.LogInformation("Пополнение базы остановлено");
            }
            catch (Exception e)
            {
                logger.LogError(e, "Пополнение базы прервано ошибкой");
            }
            finally
            {
                int size = await BaseSizeAsync(CancellationToken.None);
                lock (_lock)
                {
                    _status = _status with { Running = false, Current = null, FinishedAt = time.GetUtcNow(), BaseSize = size };
                    _current = null;
                }
            }
        }
    }

    private async Task<HashSet<string>> ExistingAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<VocabularyDb>().Lexemes.Select(l => l.NormalizedText).ToListAsync(cancellationToken))
            .ToHashSet();
    }

    private async Task RunAsync(IReadOnlyList<CefrLevel> wanted, PartOfSpeech? partOfSpeech, int? limit, CancellationToken cancellationToken)
    {
        HashSet<string> existing = await ExistingAsync(cancellationToken);
        List<string> words = levels.Words
            .Where(w => wanted.Contains(w.Level) && (partOfSpeech is null || w.PartOfSpeech == partOfSpeech))
            .Select(w => TextNormalizer.Normalize(w.Text))
            .Where(w => w.Length > 1 && !existing.Contains(w))
            .Distinct()
            .OrderByDescending(w => WordFrequencies.Of(frequency, w))
            .ThenBy(w => w, StringComparer.Ordinal)
            .Take(limit ?? int.MaxValue)
            .ToList();
        await ImportWordsAsync(words, null, cancellationToken);
    }

    /// <summary>
    /// Фразовые глаголы, идиомы или фразы из списка Викисловаря: самые употребительные первыми. Остаются только те,
    /// что словарь сам относит к этому типу.
    /// </summary>
    private async Task RunExpressionsAsync(string category, LexemeType type, int? limit, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> members;
        await using (AsyncServiceScope scope = scopes.CreateAsyncScope())
        {
            try
            {
                members = await scope.ServiceProvider.GetRequiredService<ITopicWordSource>().CategoryMembersAsync(category, cancellationToken);
            }
            catch (DictionaryUnavailableException)
            {
                Update(s => s with { Note = "Викисловарь не ответил — попробуйте позже." });
                return;
            }
        }

        HashSet<string> existing = await ExistingAsync(cancellationToken);
        List<string> expressions = members
            .Where(m => m.Contains(' ') && TopicWords.IsCommonForm(m, MaxWordsInExpression))
            .Select(TextNormalizer.Normalize)
            .Where(m => !existing.Contains(m))
            .Distinct()
            .OrderByDescending(m => WordFrequencies.Of(frequency, m))
            .ThenBy(m => m, StringComparer.Ordinal)
            .ToList();
        await ImportWordsAsync(expressions, type, cancellationToken, limit);
    }

    /// <summary>Слова темы — порциями через подгрузку темы, пока не наберётся нужное число или кандидаты не кончатся.</summary>
    private async Task RunTopicAsync(StartCoreImportRequest request, CancellationToken cancellationToken)
    {
        string topic = request.Topic!.Trim();
        bool bySlug = TopicCatalog.Find(topic) is not null || topic.StartsWith(TopicWords.QueryPrefix, StringComparison.Ordinal);
        string? slug = bySlug ? topic : null;
        int target = request.Limit ?? int.MaxValue;
        int idle = 0;
        Update(s => s with { Total = request.Limit ?? 0 });

        while (!cancellationToken.IsCancellationRequested)
        {
            Result<TopicLoadResultDto> result;
            await using (AsyncServiceScope scope = scopes.CreateAsyncScope())
            {
                TopicWords topics = scope.ServiceProvider.GetRequiredService<TopicWords>();
                int step = Math.Min(TopicStep, target - _status.Added);
                result = await topics.LoadAsync(
                    new LoadTopicRequest(slug, slug is null ? topic : null, request.Type, request.PartOfSpeech),
                    cancellationToken,
                    step,
                    TimeSpan.FromSeconds(60));
            }

            if (!result.IsSuccess)
            {
                Update(s => s with { Note = result.Error.Message });
                return;
            }

            TopicLoadResultDto loaded = result.Value;
            slug = loaded.Slug;
            Update(s => s with
            {
                Label = $"Тема «{loaded.Name}»" + (s.Label is { } label && label.Contains(':') ? label[label.IndexOf(':')..] : ""),
                Added = s.Added + loaded.Added,
                Processed = s.Processed + loaded.Added,
                Current = loaded.Name,
            });

            if (loaded.DictionaryUnavailable)
            {
                Update(s => s with { Note = "Словарь не ответил — попробуйте продолжить позже." });
                return;
            }

            // Три шага подряд без новых слов — подходящих кандидатов больше нет.
            idle = loaded.Added == 0 ? idle + 1 : 0;
            if (!loaded.HasMore || _status.Added >= target || idle >= 3)
            {
                return;
            }

            await Task.Delay(Pause, cancellationToken);
        }
    }

    /// <summary>Берёт слова из словаря по одному с паузой. <c>type</c> — засчитывать только выражения этого типа.</summary>
    private async Task ImportWordsAsync(List<string> words, LexemeType? type, CancellationToken cancellationToken, int? limit = null)
    {
        // Total — сколько кандидатов проверить; лимит (для выражений) останавливает раньше, когда добавлено столько.
        Update(s => s with { Total = words.Count });

        foreach (string word in words)
        {
            if (limit is { } max && _status.Added >= max)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            Update(s => s with { Current = word });
            await using (AsyncServiceScope scope = scopes.CreateAsyncScope())
            {
                DictionaryLookup lookup = scope.ServiceProvider.GetRequiredService<DictionaryLookup>();
                (List<Lexeme> found, string? _) = await lookup.FindOrImportAsync(word, cancellationToken);
                bool added = found.Any(l => l.NeedsReview && l.CreatedAt >= _status.StartedAt && (type is null || l.Type == type));
                Update(s => s with { Processed = s.Processed + 1, Added = s.Added + (added ? 1 : 0), Missing = s.Missing + (found.Count == 0 ? 1 : 0) });
            }

            await Task.Delay(Pause, cancellationToken);
        }
    }

    private void Update(Func<CoreImportStatusDto, CoreImportStatusDto> change)
    {
        lock (_lock)
        {
            _status = change(_status);
        }
    }
}
