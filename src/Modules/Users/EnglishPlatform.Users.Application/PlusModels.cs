using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Users.Domain;

namespace EnglishPlatform.Users.Application;

/// <summary>
/// Оплата Plus. Пока без кассы: человек платит по ссылке (Boosty, CloudTips), а администратор включает Plus в админке.
/// Значения — в настройках сервера (раздел Plus), чтобы менять цену и ссылку без пересборки.
/// </summary>
public sealed class PlusOptions
{
    /// <summary>
    /// Plus виден пользователям и бесплатные лимиты действуют. Выключено (по умолчанию) — Plus скрыт:
    /// лимитов нет, страницы и приглашений Plus не видно, а включить Plus вручную и создать промокоды в админке можно.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Куда идти оплачивать (уровень на Boosty, страница CloudTips). Пусто — кнопки «Оплатить» нет.</summary>
    public string? PayUrl { get; set; }

    /// <summary>Цена за месяц в рублях (строкой: пустое значение из переменной окружения — «не показывать»).</summary>
    public string? PriceMonth { get; set; }

    /// <summary>Цена за год в рублях.</summary>
    public string? PriceYear { get; set; }

    /// <summary>Куда написать после оплаты: @telegram, почта или ссылка.</summary>
    public string? Contact { get; set; }
}

/// <summary>
/// Что входит в Plus и как его получить — для страницы /plus (открыта и гостям). <c>SubtitlesPerMonth</c>,
/// <c>TextsPerMonth</c> — бесплатные лимиты без Plus.
/// </summary>
public sealed record PlusOfferDto(string? PayUrl, int? PriceMonth, int? PriceYear, string? Contact, int SubtitlesPerMonth, int TextsPerMonth, bool Enabled = false);

/// <summary>Plus текущего пользователя: <c>Until</c> — до какого момента действует (null — нет).</summary>
public sealed record PlusStatusDto(bool Active, DateTimeOffset? Until);

public sealed record RedeemPromoRequest(
    [property: Required(ErrorMessage = "Введите промокод"), MaxLength(PlusPromoCode.MaxCodeLength + 8, ErrorMessage = "Такого промокода нет")] string Code);

/// <summary>Промокод сработал: на сколько дней продлён Plus и до какого числа он теперь действует.</summary>
public sealed record RedeemPromoResult(int Days, DateTimeOffset Until);

public sealed record PlusGrantDto(Guid Id, PlusSource Source, int Months, int Days, DateTimeOffset? Until, string? Note, string? PromoCode, DateTimeOffset CreatedAt);

/// <summary>Plus пользователя в админке: сейчас и вся история.</summary>
public sealed record AdminPlusDto(bool Active, DateTimeOffset? Until, IReadOnlyList<PlusGrantDto> History);

public sealed record GrantPlusRequest(
    [property: Range(0, 36, ErrorMessage = "От 0 до 36 месяцев")] int Months,
    [property: Range(0, 366, ErrorMessage = "От 0 до 366 дней")] int Days = 0,
    [property: MaxLength(PlusGrant.MaxNoteLength, ErrorMessage = "Пометка не длиннее 200 символов")] string? Note = null);

public sealed record CancelPlusRequest(
    [property: MaxLength(PlusGrant.MaxNoteLength, ErrorMessage = "Пометка не длиннее 200 символов")] string? Note = null);

/// <summary><c>Code</c> пустой — придумаем сами (8 символов без похожих букв).</summary>
public sealed record CreatePromoCodeRequest(
    [property: MaxLength(PlusPromoCode.MaxCodeLength, ErrorMessage = "Код не длиннее 32 символов")] string? Code,
    [property: Range(1, PlusPromoCode.MaxDays, ErrorMessage = "От 1 до 366 дней")] int Days,
    [property: Range(1, PlusPromoCode.MaxUsesLimit, ErrorMessage = "От 1 до 100 000 использований")] int MaxUses,
    DateTimeOffset? ExpiresAt = null,
    [property: MaxLength(PlusGrant.MaxNoteLength, ErrorMessage = "Пометка не длиннее 200 символов")] string? Note = null);

public sealed record SetPromoActiveRequest(bool Active);

public sealed record PromoCodeDto(Guid Id, string Code, int Days, int MaxUses, int Uses, DateTimeOffset? ExpiresAt, string? Note, bool IsActive, DateTimeOffset CreatedAt);

public static class PlusErrors
{
    public static readonly Error PromoNotFound = Error.Validation("plus.promo_not_found", "Такого промокода нет — проверьте, нет ли опечатки");

    public static readonly Error PromoUsedUp = Error.Conflict("plus.promo_used_up", "Срок промокода закончился или его уже использовали все, кому он предназначался");

    public static readonly Error PromoAlreadyRedeemed = Error.Conflict("plus.promo_already_redeemed", "Вы уже вводили этот промокод");

    public static readonly Error PromoBusy = Error.Conflict("plus.promo_busy", "Не получилось применить промокод — попробуйте ещё раз");

    public static readonly Error PromoCodeTaken = Error.Conflict("plus.promo_code_taken", "Такой промокод уже есть — придумайте другой");

    public static readonly Error PromoCodeInvalid =
        Error.Validation("plus.promo_code_invalid", "Код — латинские буквы и цифры, от 4 до 32 символов");

    public static readonly Error PromoNotFoundAdmin = Error.NotFound("plus.promo_missing", "Промокод не найден");

    public static readonly Error EmptyGrant = Error.Validation("plus.empty_grant", "Укажите, на сколько месяцев или дней включить Plus");
}
