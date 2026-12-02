using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Identity.Domain;

namespace EnglishPlatform.Identity.Application;

/// <summary>Содержимое письма из конструктора.</summary>
public sealed record MailContentDto(
    [property: Required(ErrorMessage = "Укажите тему письма"), MaxLength(Mailing.MaxSubjectLength)] string Subject,
    [property: Required(ErrorMessage = "Укажите заголовок"), MaxLength(Mailing.MaxTitleLength)] string Title,
    [property: Required(ErrorMessage = "Напишите текст письма"), MaxLength(Mailing.MaxBodyLength)] string Body,
    [property: MaxLength(Mailing.MaxButtonTextLength)] string? ButtonText,
    [property: MaxLength(Mailing.MaxUrlLength)] string? ButtonUrl,
    [property: MaxLength(Mailing.MaxNoteLength)] string? Note) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        bool hasText = !string.IsNullOrWhiteSpace(ButtonText);
        bool hasUrl = !string.IsNullOrWhiteSpace(ButtonUrl);
        if (hasText != hasUrl)
        {
            yield return new ValidationResult("У кнопки нужны и текст, и адрес — или уберите оба", [nameof(ButtonUrl)]);
        }
        else if (hasUrl && !(Uri.TryCreate(ButtonUrl!.Trim(), UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https"))
        {
            yield return new ValidationResult("Адрес кнопки должен начинаться с https://", [nameof(ButtonUrl)]);
        }
    }

    public MailContent ToContent() => new(Subject, Title, Body, ButtonText, ButtonUrl, Note);
}

/// <summary>Новая рассылка: письмо, кому (для Selected — список id), отправлять ли отписавшимся и только подтверждённым.</summary>
public sealed record CreateMailingRequest(
    [property: Required] MailContentDto Content,
    MailingAudience Audience,
    [property: MaxLength(MailingLimits.MaxSelected)] IReadOnlyList<Guid>? UserIds,
    bool Important = false,
    bool OnlyConfirmed = false) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var results = new List<ValidationResult>();
        if (Content is not null)
        {
            Validator.TryValidateObject(Content, new ValidationContext(Content), results, validateAllProperties: true);
            results.AddRange(Content.Validate(new ValidationContext(Content)));
        }

        foreach (ValidationResult result in results)
        {
            yield return result;
        }

        if (Audience == MailingAudience.Selected && (UserIds is null || UserIds.Count == 0))
        {
            yield return new ValidationResult("Выберите хотя бы одного получателя", [nameof(UserIds)]);
        }
    }
}

public sealed record MailPreviewDto(string Html, string Text);

/// <summary>Сколько людей в каждой группе (без учёта отписавшихся — их число отдельно).</summary>
public sealed record MailingAudiencesDto(int All, int Supporters, int Blocked, int Unsubscribed, int Unconfirmed);

public sealed record MailingDto(
    Guid Id,
    string Subject,
    MailingAudience Audience,
    bool Important,
    MailingStatus Status,
    int Total,
    int Sent,
    int Failed,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt);

public sealed record MailingDetailsDto(MailingDto Mailing, MailContentDto Content, IReadOnlyList<MailingFailureDto> Failures);

public sealed record MailingFailureDto(string Email, string Error);

public static class MailingLimits
{
    public const int MaxSelected = 1000;
}

public static class MailingErrors
{
    public static readonly Error NotFound = Error.NotFound("mailing.not_found", "Рассылка не найдена");

    public static readonly Error NoRecipients = Error.Validation("mailing.no_recipients", "Получателей нет: проверьте группу и галочки");

    public static readonly Error MailFailed = Error.Conflict("mailing.mail_failed", "Не удалось отправить тестовое письмо — проверьте настройки почты (SMTP)");
}

public interface IMailingService
{
    Task<MailingAudiencesDto> AudiencesAsync(CancellationToken cancellationToken);

    MailPreviewDto Preview(MailContentDto content);

    /// <summary>Тестовое письмо на адрес администратора, который его отправляет.</summary>
    Task<Result> SendTestAsync(MailContentDto content, CancellationToken cancellationToken);

    Task<Result<MailingDto>> CreateAsync(CreateMailingRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<MailingDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<MailingDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<MailingDto>> CancelAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Отписка по ссылке из письма. false — ссылка неверная.</summary>
    Task<bool> UnsubscribeAsync(Guid userId, string token, CancellationToken cancellationToken);
}
