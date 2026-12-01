using EnglishPlatform.BuildingBlocks.Infrastructure.Modules;
using EnglishPlatform.Grammar.Domain;
using EnglishPlatform.Grammar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Grammar.Infrastructure.Seed;

/// <summary>
/// Заполняет банк «Найди ошибку», пока он пуст. Дальше им управляет администратор: удалённые задания не возвращаются.
/// Предложения, в которых не находится одна ошибка, пропускаются с предупреждением (их ловит и тест).
/// </summary>
internal sealed class FindErrorInitializer(GrammarDb db, TimeProvider time, ILogger<FindErrorInitializer> logger) : IModuleInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (await db.ErrorSentences.AnyAsync(cancellationToken))
        {
            return;
        }

        DateTimeOffset now = time.GetUtcNow();
        var seen = new HashSet<string>();
        foreach (ErrorSentenceData data in FindErrorSeed.All)
        {
            if (ErrorSentence.Problem(data.Wrong, data.Correct) is { } problem)
            {
                logger.LogWarning("Задание «{Wrong}» пропущено: {Problem}", data.Wrong, problem);
                continue;
            }

            if (seen.Add(ErrorSentence.Normalize(data.Wrong)))
            {
                db.ErrorSentences.Add(ErrorSentence.Create(data, now));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
