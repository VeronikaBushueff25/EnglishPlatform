using EnglishPlatform.BuildingBlocks.Infrastructure.Modules;
using EnglishPlatform.Vocabulary.Application;
using EnglishPlatform.Vocabulary.Domain;
using EnglishPlatform.Vocabulary.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Vocabulary.Infrastructure.Seed;

/// <summary>
/// Досчитывает частотность словам, добавленным до появления поля (у них 0). Новые слова получают её при сохранении.
/// Идёт пачками; на уже посчитанной базе — один пустой запрос.
/// </summary>
internal sealed class LexemeFrequencyBackfill(VocabularyDb db, IWordFrequency frequency, ILogger<LexemeFrequencyBackfill> logger) : IModuleInitializer
{
    private const int Batch = 2000;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        int total = 0;
        while (true)
        {
            List<Lexeme> batch = await db.Lexemes.Where(l => l.Frequency == 0).OrderBy(l => l.Id).Take(Batch).ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (Lexeme lexeme in batch)
            {
                lexeme.SetFrequency(WordFrequencies.Of(frequency, lexeme.NormalizedText));
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            total += batch.Count;
        }

        if (total > 0)
        {
            logger.LogInformation("Посчитана частотность для {Count} слов общей базы", total);
        }
    }
}
