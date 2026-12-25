using System.Security.Cryptography;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Users.Contracts;
using EnglishPlatform.Users.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EnglishPlatform.Users.Application;

/// <summary>
/// Подписка Plus: промокоды для пользователя, включение и отмена в админке, журнал. Оплаты внутри приложения пока нет —
/// человек платит по ссылке из настроек, администратор находит его по почте и включает Plus.
/// </summary>
public sealed class PlusService(IUsersDb db, ICurrentUser currentUser, IOptions<PlusOptions> options, TimeProvider time)
{
    /// <summary>Без похожих символов (0/O, 1/I/L), чтобы код легко продиктовать и переписать.</summary>
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public PlusOfferDto Offer()
    {
        PlusOptions o = options.Value;
        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        static int? Number(string? value) => int.TryParse(value, out int n) && n > 0 ? n : null;
        return new PlusOfferDto(Text(o.PayUrl), Number(o.PriceMonth), Number(o.PriceYear), Text(o.Contact), PlusLimits.SubtitlesPerMonth, PlusLimits.TextsPerMonth, o.Enabled);
    }

    /// <summary>Ввести промокод: Plus продлевается на дни из кода. Один код — один раз на пользователя.</summary>
    public async Task<Result<RedeemPromoResult>> RedeemAsync(RedeemPromoRequest request, CancellationToken cancellationToken)
    {
        string code = PlusPromoCode.Normalize(request.Code);
        PlusPromoCode? promo = code.Length == 0 ? null : await db.PromoCodes.SingleOrDefaultAsync(c => c.Code == code, cancellationToken);
        if (promo is null)
        {
            return PlusErrors.PromoNotFound;
        }

        Guid userId = currentUser.UserId;
        if (await db.PromoRedemptions.AnyAsync(r => r.PromoCodeId == promo.Id && r.UserId == userId, cancellationToken))
        {
            return PlusErrors.PromoAlreadyRedeemed;
        }

        DateTimeOffset now = time.GetUtcNow();
        if (!promo.CanBeUsed(now))
        {
            return PlusErrors.PromoUsedUp;
        }

        UserProfile profile = await ProfileAsync(userId, cancellationToken);
        profile.ExtendPlus(0, promo.Days, now);
        promo.Use();
        db.PromoRedemptions.Add(new PlusPromoRedemption(promo.Id, userId, now));
        db.Grants.Add(new PlusGrant(userId, PlusSource.Promo, 0, promo.Days, profile.PlusUntil, null, null, promo.Id, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Код в ту же секунду ввёл кто-то ещё — счётчик использований изменился.
            return PlusErrors.PromoBusy;
        }
        catch (DbUpdateException)
        {
            // Двойное нажатие: второй запрос упёрся в уникальность «код + пользователь».
            return PlusErrors.PromoAlreadyRedeemed;
        }

        return new RedeemPromoResult(promo.Days, profile.PlusUntil!.Value);
    }

    public async Task<AdminPlusDto> GetForAdminAsync(Guid userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset? until = await db.Profiles.AsNoTracking().Where(p => p.Id == userId).Select(p => p.PlusUntil).SingleOrDefaultAsync(cancellationToken);
        List<PlusGrantDto> history = await db.Grants.AsNoTracking()
            .Where(g => g.UserId == userId)
            .OrderByDescending(g => g.CreatedAt)
            .Select(g => new PlusGrantDto(
                g.Id,
                g.Source,
                g.Months,
                g.Days,
                g.Until,
                g.Note,
                db.PromoCodes.Where(c => c.Id == g.PromoCodeId).Select(c => c.Code).FirstOrDefault(),
                g.CreatedAt))
            .Take(50)
            .ToListAsync(cancellationToken);
        return new AdminPlusDto(until > now, until > now ? until : null, history);
    }

    /// <summary>Администратор включает или продлевает Plus — например, после оплаты по ссылке.</summary>
    public async Task<Result<AdminPlusDto>> GrantAsync(Guid userId, GrantPlusRequest request, CancellationToken cancellationToken)
    {
        if (request.Months <= 0 && request.Days <= 0)
        {
            return PlusErrors.EmptyGrant;
        }

        DateTimeOffset now = time.GetUtcNow();
        UserProfile profile = await ProfileAsync(userId, cancellationToken);
        profile.ExtendPlus(request.Months, request.Days, now);
        db.Grants.Add(new PlusGrant(userId, PlusSource.Admin, request.Months, request.Days, profile.PlusUntil, request.Note, currentUser.UserId, null, now));
        await db.SaveChangesAsync(cancellationToken);
        return await GetForAdminAsync(userId, cancellationToken);
    }

    public async Task<AdminPlusDto> CancelAsync(Guid userId, CancelPlusRequest request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        UserProfile profile = await ProfileAsync(userId, cancellationToken);
        if (profile.PlusUntil is not null)
        {
            profile.CancelPlus(now);
            db.Grants.Add(new PlusGrant(userId, PlusSource.Cancel, 0, 0, null, request.Note, currentUser.UserId, null, now));
            await db.SaveChangesAsync(cancellationToken);
        }

        return await GetForAdminAsync(userId, cancellationToken);
    }

    public async Task<IReadOnlyList<PromoCodeDto>> ListPromoCodesAsync(CancellationToken cancellationToken) =>
        await db.PromoCodes.AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new PromoCodeDto(c.Id, c.Code, c.Days, c.MaxUses, c.Uses, c.ExpiresAt, c.Note, c.IsActive, c.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<Result<PromoCodeDto>> CreatePromoCodeAsync(CreatePromoCodeRequest request, CancellationToken cancellationToken)
    {
        string code = string.IsNullOrWhiteSpace(request.Code) ? NewCode() : PlusPromoCode.Normalize(request.Code);
        if (code.Length is < PlusPromoCode.MinCodeLength or > PlusPromoCode.MaxCodeLength || !code.All(char.IsAsciiLetterOrDigit))
        {
            return PlusErrors.PromoCodeInvalid;
        }

        if (await db.PromoCodes.AnyAsync(c => c.Code == code, cancellationToken))
        {
            return PlusErrors.PromoCodeTaken;
        }

        var promo = new PlusPromoCode(code, request.Days, request.MaxUses, request.ExpiresAt, request.Note, time.GetUtcNow());
        db.PromoCodes.Add(promo);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(promo);
    }

    public async Task<Result<PromoCodeDto>> SetPromoActiveAsync(Guid id, bool active, CancellationToken cancellationToken)
    {
        PlusPromoCode? promo = await db.PromoCodes.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (promo is null)
        {
            return PlusErrors.PromoNotFoundAdmin;
        }

        promo.SetActive(active);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(promo);
    }

    private static PromoCodeDto ToDto(PlusPromoCode c) => new(c.Id, c.Code, c.Days, c.MaxUses, c.Uses, c.ExpiresAt, c.Note, c.IsActive, c.CreatedAt);

    private static string NewCode() => RandomNumberGenerator.GetString(CodeAlphabet, 8);

    private async Task<UserProfile> ProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        UserProfile? profile = await db.Profiles.SingleOrDefaultAsync(p => p.Id == userId, cancellationToken);
        if (profile is null)
        {
            profile = UserProfile.CreateDefault(userId, time.GetUtcNow());
            db.Profiles.Add(profile);
        }

        return profile;
    }
}

public sealed class PlusAccessQuery(IUsersDb db, TimeProvider time, IOptions<PlusOptions> options) : IPlusAccess
{
    public bool Enabled => options.Value.Enabled;

    public async Task<bool> HasPlusAsync(Guid userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        return await db.Profiles.AsNoTracking().AnyAsync(p => p.Id == userId && p.PlusUntil > now, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ActiveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        return await db.Profiles.AsNoTracking()
            .Where(p => userIds.Contains(p.Id) && p.PlusUntil > now)
            .ToDictionaryAsync(p => p.Id, p => p.PlusUntil!.Value, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> AllActiveAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        return await db.Profiles.AsNoTracking().Where(p => p.PlusUntil > now).Select(p => p.Id).ToListAsync(cancellationToken);
    }
}
