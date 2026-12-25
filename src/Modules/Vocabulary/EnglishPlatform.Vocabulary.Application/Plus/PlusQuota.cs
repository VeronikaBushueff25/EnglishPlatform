using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Users.Contracts;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Vocabulary.Application.Plus;

/// <summary>Сколько использовано из бесплатного лимита в этом месяце.</summary>
public sealed record QuotaDto(int Used, int Limit);

/// <summary>Лимиты текущего пользователя: с Plus ограничений нет (<c>Plus</c> = true).</summary>
public sealed record PlusLimitsDto(bool Plus, QuotaDto Subtitles, QuotaDto Texts);

/// <summary>Бесплатные лимиты в месяц: с Plus — без ограничений, без Plus — <see cref="PlusLimits"/>.</summary>
public sealed class PlusQuota(IVocabularyDb db, IPlusAccess plus, ICurrentUser currentUser, TimeProvider time)
{
    public static int LimitOf(PlusFeature feature) => feature switch
    {
        PlusFeature.Subtitles => PlusLimits.SubtitlesPerMonth,
        PlusFeature.OwnText => PlusLimits.TextsPerMonth,
        _ => 0,
    };

    public static Error Exhausted(PlusFeature feature) => Error.Forbidden(PlusRequired.Code, feature switch
    {
        PlusFeature.Subtitles => $"Бесплатно — {PlusLimits.SubtitlesPerMonth} разбора субтитров в месяц. С Plus — без ограничений.",
        PlusFeature.OwnText => $"Бесплатно можно сохранить {PlusLimits.TextsPerMonth} своих текста в месяц. С Plus — без ограничений.",
        _ => "Это доступно с Plus.",
    });

    public static Error Required(string message) => Error.Forbidden(PlusRequired.Code, message);

    public Task<bool> HasPlusAsync(CancellationToken cancellationToken) => plus.HasPlusAsync(currentUser.UserId, cancellationToken);

    public async Task<PlusLimitsDto> LimitsAsync(CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        DateTimeOffset from = PlusLimits.MonthStart(time.GetUtcNow());
        Dictionary<PlusFeature, int> used = await db.PlusUsages.AsNoTracking()
            .Where(u => u.UserId == userId && u.UsedAt >= from)
            .GroupBy(u => u.Feature)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        QuotaDto Of(PlusFeature f) => new(used.GetValueOrDefault(f), LimitOf(f));
        return new PlusLimitsDto(await plus.HasPlusAsync(userId, cancellationToken), Of(PlusFeature.Subtitles), Of(PlusFeature.OwnText));
    }

    /// <summary>
    /// Засчитать использование: пока Plus скрыт (Plus:Enabled = false), с Plus и для уже засчитанного ключа — бесплатно; без Plus сверх лимита — ошибка
    /// <see cref="PlusRequired.Code"/>. Запись добавляется в контекст, сохраняет её вызывающий вместе со своими изменениями.
    /// </summary>
    public async Task<Result> UseAsync(PlusFeature feature, string key, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        if (!plus.Enabled || await plus.HasPlusAsync(userId, cancellationToken))
        {
            return Result.Success();
        }

        if (await db.PlusUsages.AnyAsync(u => u.UserId == userId && u.Feature == feature && u.Key == key, cancellationToken))
        {
            return Result.Success();
        }

        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset from = PlusLimits.MonthStart(now);
        int used = await db.PlusUsages.CountAsync(u => u.UserId == userId && u.Feature == feature && u.UsedAt >= from, cancellationToken);
        if (used >= LimitOf(feature))
        {
            return Exhausted(feature);
        }

        db.PlusUsages.Add(new PlusUsage(userId, feature, key, now));
        return Result.Success();
    }
}
