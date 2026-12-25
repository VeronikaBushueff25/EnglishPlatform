using System.ComponentModel.DataAnnotations;
using EnglishPlatform.SpacedRepetition.Domain;
using EnglishPlatform.Vocabulary.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.SpacedRepetition.Application;

/// <summary>Сменить этап у выбранных слов: New (ещё не начато), Learning (учу), Passive (узнаю), Active (использую).</summary>
public sealed record SetWordStageRequest(
    [property: Required, MinLength(1), MaxLength(WordStages.MaxWords)] IReadOnlyList<Guid> Ids,
    [property: Required, RegularExpression("^(New|Learning|Passive|Active)$", ErrorMessage = "Этап: New, Learning, Passive или Active")] string Stage);

public sealed record SetWordStageResult(int Updated);

/// <summary>
/// Ручная смена этапа слова. Этап считается по карточкам (см. ReviewStats.Stage), поэтому здесь карточки ставятся
/// в такое состояние, чтобы слово оказалось на нужном этапе и дальше повторялось по расписанию:
/// «учу» — заучивание с сегодняшнего дня; «узнаю» — узнавание выучено, вспоминание впереди;
/// «использую» — выучены и узнавание, и вспоминание с запасом; «ещё не начато» — как новое слово.
/// </summary>
public sealed class WordStages(ISpacedRepetitionDb db, IUserWordsReader words, TimeProvider time)
{
    public const int MaxWords = 500;

    /// <summary>Узнавание, отмеченное «узнаю», вернётся на повторение через столько дней (если интервал не был больше).</summary>
    public const double PassiveStabilityDays = 4;

    /// <summary>Начальная стабильность заучивания (как после первого ответа «забыл» в FSRS).</summary>
    public const double LearningStability = 0.4;

    public async Task<SetWordStageResult> SetAsync(Guid userId, SetWordStageRequest request, double activeStabilityDays, CancellationToken cancellationToken)
    {
        HashSet<Guid> mine = (await words.ListIdsAsync(userId, cancellationToken)).ToHashSet();
        List<Guid> ids = request.Ids.Distinct().Where(mine.Contains).ToList();
        if (ids.Count == 0)
        {
            return new SetWordStageResult(0);
        }

        DateTimeOffset now = time.GetUtcNow();
        List<ReviewCard> cards = await db.Cards.Where(c => c.UserId == userId && ids.Contains(c.UserWordId)).ToListAsync(cancellationToken);
        foreach (Guid wordId in ids)
        {
            ReviewCard? recognition = cards.FirstOrDefault(c => c.UserWordId == wordId && c.Mode == CardMode.Recognition);
            ReviewCard? recall = cards.FirstOrDefault(c => c.UserWordId == wordId && c.Mode == CardMode.Recall);
            if (recognition is null)
            {
                recognition = ReviewCard.Create(userId, wordId, CardMode.Recognition, now);
                db.Cards.Add(recognition);
            }

            switch (request.Stage)
            {
                case "New":
                    recognition.Place(CardState.New, 0, now);
                    Remove(recall);
                    break;
                case "Learning":
                    recognition.Place(CardState.Learning, LearningStability, now);
                    Remove(recall);
                    break;
                case "Passive":
                    recognition.Place(CardState.Review, Math.Max(Known(recognition), PassiveStabilityDays), now);
                    // Вспоминание — следующий шаг: открыто, но ещё не выучено.
                    if (recall is null)
                    {
                        db.Cards.Add(ReviewCard.Create(userId, wordId, CardMode.Recall, now));
                    }
                    else if (recall.State != CardState.New)
                    {
                        recall.Place(CardState.Learning, LearningStability, now);
                    }

                    break;
                case "Active":
                    recognition.Place(CardState.Review, Math.Max(Known(recognition), activeStabilityDays), now);
                    if (recall is null)
                    {
                        recall = ReviewCard.Create(userId, wordId, CardMode.Recall, now);
                        db.Cards.Add(recall);
                    }

                    recall.Place(CardState.Review, Math.Max(Known(recall), activeStabilityDays), now);
                    break;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SetWordStageResult(ids.Count);

        void Remove(ReviewCard? card)
        {
            if (card is not null)
            {
                db.Cards.Remove(card);
            }
        }
    }

    /// <summary>Уже накопленная стабильность, если карточка выучена: не сбрасываем то, что человек знал лучше.</summary>
    private static double Known(ReviewCard card) => card.State == CardState.Review ? card.Stability : 0;
}

/// <summary>«Уже знаю»: то же, что ручная смена этапа на «использую».</summary>
public sealed class KnownWords(WordStages stages, double activeStabilityDays) : EnglishPlatform.SpacedRepetition.Contracts.IKnownWords
{
    public Task MarkKnownAsync(Guid userId, Guid userWordId, CancellationToken cancellationToken) =>
        stages.SetAsync(userId, new SetWordStageRequest([userWordId], "Active"), activeStabilityDays, cancellationToken);
}
