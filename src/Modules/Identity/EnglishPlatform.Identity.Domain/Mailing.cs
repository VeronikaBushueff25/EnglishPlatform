using EnglishPlatform.BuildingBlocks.Domain;

namespace EnglishPlatform.Identity.Domain;

/// <summary>Кому отправить рассылку.</summary>
public enum MailingAudience
{
    /// <summary>Все, кроме заблокированных.</summary>
    All,

    /// <summary>Выбранные вручную.</summary>
    Selected,

    /// <summary>Отметили, что поддержали проект.</summary>
    Supporters,

    /// <summary>Заблокированные (например, объяснить причину).</summary>
    Blocked,
}

public enum MailingStatus
{
    Sending,
    Done,
    Cancelled,
}

/// <summary>
/// Рассылка администратора: содержимое письма (из конструктора) и кому. Получатели фиксируются при создании —
/// отдельными строками, а фоновая отправка проходит по ним по одному, с паузой: так видно прогресс, а после перезапуска
/// сервера отправка продолжается с того же места.
/// </summary>
public sealed class Mailing : Entity<Guid>
{
    public const int MaxSubjectLength = 150;
    public const int MaxTitleLength = 150;
    public const int MaxBodyLength = 10000;
    public const int MaxButtonTextLength = 60;
    public const int MaxUrlLength = 500;
    public const int MaxNoteLength = 500;

    private Mailing()
    {
        Subject = string.Empty;
        Title = string.Empty;
        Body = string.Empty;
    }

    public string Subject { get; private set; }

    public string Title { get; private set; }

    /// <summary>Текст: абзацы через пустую строку, **жирный**, [ссылка](https://…), строки с «- » — список.</summary>
    public string Body { get; private set; }

    public string? ButtonText { get; private set; }

    public string? ButtonUrl { get; private set; }

    /// <summary>Мелкая приписка внизу письма.</summary>
    public string? Note { get; private set; }

    public MailingAudience Audience { get; private set; }

    /// <summary>Служебное письмо: уходит и тем, кто отписался от рассылок.</summary>
    public bool Important { get; private set; }

    public MailingStatus Status { get; private set; }

    public int Total { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public static Mailing Create(MailContent content, MailingAudience audience, bool important, int total, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        Subject = content.Subject.Trim(),
        Title = content.Title.Trim(),
        Body = content.Body.Replace("\r\n", "\n").Trim(),
        ButtonText = Clean(content.ButtonText),
        ButtonUrl = Clean(content.ButtonUrl),
        Note = Clean(content.Note),
        Audience = audience,
        Important = important,
        Status = total > 0 ? MailingStatus.Sending : MailingStatus.Done,
        Total = total,
        CreatedBy = createdBy,
        CreatedAt = now,
        FinishedAt = total > 0 ? null : now,
    };

    public MailContent Content => new(Subject, Title, Body, ButtonText, ButtonUrl, Note);

    public void Finish(DateTimeOffset now)
    {
        if (Status == MailingStatus.Sending)
        {
            Status = MailingStatus.Done;
            FinishedAt = now;
        }
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status == MailingStatus.Sending)
        {
            Status = MailingStatus.Cancelled;
            FinishedAt = now;
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Содержимое письма из конструктора.</summary>
public sealed record MailContent(string Subject, string Title, string Body, string? ButtonText, string? ButtonUrl, string? Note);

/// <summary>Получатель рассылки: адрес зафиксирован на момент создания; отправлено — <c>SentAt</c>, не вышло — <c>Error</c>.</summary>
public sealed class MailingRecipient : Entity<Guid>
{
    public const int MaxErrorLength = 500;

    private MailingRecipient()
    {
        Email = string.Empty;
    }

    public Guid MailingId { get; private set; }

    public Guid UserId { get; private set; }

    public string Email { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public string? Error { get; private set; }

    public bool Pending => SentAt is null && Error is null;

    public static MailingRecipient Create(Guid mailingId, Guid userId, string email) => new()
    {
        Id = Guid.CreateVersion7(),
        MailingId = mailingId,
        UserId = userId,
        Email = email,
    };

    public void Sent(DateTimeOffset now) => SentAt = now;

    public void Failed(string error) => Error = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
}
