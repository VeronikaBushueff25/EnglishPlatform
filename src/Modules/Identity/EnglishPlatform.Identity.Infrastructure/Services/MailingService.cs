using System.Security.Cryptography;
using System.Text;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Identity.Application;
using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Email;
using EnglishPlatform.Identity.Infrastructure.Persistence;
using EnglishPlatform.Identity.Infrastructure.Tokens;
using EnglishPlatform.Users.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnglishPlatform.Identity.Infrastructure.Services;

/// <summary>Ссылка «Отписаться»: id пользователя и HMAC от него, чтобы чужой адрес не отписать подбором.</summary>
public sealed class UnsubscribeLinks(IOptions<JwtOptions> jwt, IOptions<IdentityModuleOptions> identity)
{
    public string Token(Guid userId)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("unsubscribe:" + jwt.Value.SigningKey));
        return WebEncoders.Base64UrlEncode(hmac.ComputeHash(userId.ToByteArray()))[..22];
    }

    public bool IsValid(Guid userId, string? token) =>
        token is not null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Token(userId)), Encoding.ASCII.GetBytes(token));

    public string Url(Guid userId) => $"{SiteUrl}/api/v1/mail/unsubscribe?u={userId}&t={Token(userId)}";

    public string SiteUrl => identity.Value.PublicUrl.TrimEnd('/');
}

internal sealed class MailingService(
    IdentityDb db,
    ISupporters supporters,
    IMailTransport transport,
    UnsubscribeLinks links,
    ICurrentUser currentUser,
    TimeProvider time,
    ILogger<MailingService> logger) : IMailingService
{
    public async Task<MailingAudiencesDto> AudiencesAsync(CancellationToken cancellationToken)
    {
        IQueryable<AppUser> users = db.Users.AsNoTracking().Where(u => u.Email != null);
        IQueryable<AppUser> subscribed = users.Where(u => u.UnsubscribedAt == null);
        List<Guid> supporterIds = (await supporters.AllAsync(cancellationToken)).ToList();
        return new MailingAudiencesDto(
            await subscribed.CountAsync(u => u.BlockedAt == null, cancellationToken),
            await subscribed.CountAsync(u => u.BlockedAt == null && supporterIds.Contains(u.Id), cancellationToken),
            await subscribed.CountAsync(u => u.BlockedAt != null, cancellationToken),
            await users.CountAsync(u => u.UnsubscribedAt != null, cancellationToken),
            await users.CountAsync(u => !u.EmailConfirmed, cancellationToken));
    }

    public MailPreviewDto Preview(MailContentDto content)
    {
        // В предпросмотре ссылка отписки — заглушка: настоящая своя у каждого получателя.
        (string html, string text) = MailTemplate.Render(content.ToContent(), links.SiteUrl, $"{links.SiteUrl}/#unsubscribe");
        return new MailPreviewDto(html, text);
    }

    public async Task<Result> SendTestAsync(MailContentDto content, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        string? email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        if (email is null)
        {
            return MailingErrors.NoRecipients;
        }

        (string html, string text) = MailTemplate.Render(content.ToContent(), links.SiteUrl, links.Url(userId));
        try
        {
            await transport.SendAsync(new MailMessage(email, "[Тест] " + content.Subject.Trim(), html, text, links.Url(userId)), cancellationToken);
            return Result.Success();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Тестовое письмо рассылки не отправлено");
            return MailingErrors.MailFailed;
        }
    }

    public async Task<Result<MailingDto>> CreateAsync(CreateMailingRequest request, CancellationToken cancellationToken)
    {
        IQueryable<AppUser> users = db.Users.AsNoTracking().Where(u => u.Email != null);
        users = request.Audience switch
        {
            MailingAudience.Blocked => users.Where(u => u.BlockedAt != null),
            MailingAudience.Selected => users,
            _ => users.Where(u => u.BlockedAt == null),
        };

        if (request.Audience == MailingAudience.Selected)
        {
            List<Guid> ids = (request.UserIds ?? []).Distinct().ToList();
            users = users.Where(u => ids.Contains(u.Id));
        }
        else if (request.Audience == MailingAudience.Supporters)
        {
            List<Guid> ids = (await supporters.AllAsync(cancellationToken)).ToList();
            users = users.Where(u => ids.Contains(u.Id));
        }

        if (!request.Important)
        {
            users = users.Where(u => u.UnsubscribedAt == null);
        }

        if (request.OnlyConfirmed)
        {
            users = users.Where(u => u.EmailConfirmed);
        }

        var recipients = await users.OrderBy(u => u.Email).Select(u => new { u.Id, u.Email }).ToListAsync(cancellationToken);
        if (recipients.Count == 0)
        {
            return MailingErrors.NoRecipients;
        }

        var mailing = Mailing.Create(request.Content.ToContent(), request.Audience, request.Important, recipients.Count, currentUser.UserId, time.GetUtcNow());
        db.Mailings.Add(mailing);
        db.MailingRecipients.AddRange(recipients.Select(r => MailingRecipient.Create(mailing.Id, r.Id, r.Email!)));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Рассылка {MailingId} создана: {Count} получателей", mailing.Id, recipients.Count);
        return ToDto(mailing, 0, 0);
    }

    public async Task<IReadOnlyList<MailingDto>> ListAsync(CancellationToken cancellationToken)
    {
        List<Mailing> mailings = await db.Mailings.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(50).ToListAsync(cancellationToken);
        List<Guid> ids = mailings.Select(m => m.Id).ToList();
        var counts = await db.MailingRecipients.AsNoTracking()
            .Where(r => ids.Contains(r.MailingId))
            .GroupBy(r => r.MailingId)
            .Select(g => new { Id = g.Key, Sent = g.Count(r => r.SentAt != null), Failed = g.Count(r => r.Error != null) })
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        return mailings.Select(m => counts.TryGetValue(m.Id, out var c) ? ToDto(m, c.Sent, c.Failed) : ToDto(m, 0, 0)).ToList();
    }

    public async Task<Result<MailingDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        Mailing? mailing = await db.Mailings.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (mailing is null)
        {
            return MailingErrors.NotFound;
        }

        IQueryable<MailingRecipient> recipients = db.MailingRecipients.AsNoTracking().Where(r => r.MailingId == id);
        int sent = await recipients.CountAsync(r => r.SentAt != null, cancellationToken);
        List<MailingFailureDto> failures = await recipients.Where(r => r.Error != null).OrderBy(r => r.Email).Take(100)
            .Select(r => new MailingFailureDto(r.Email, r.Error!)).ToListAsync(cancellationToken);
        int failed = await recipients.CountAsync(r => r.Error != null, cancellationToken);
        MailContent c = mailing.Content;
        return new MailingDetailsDto(ToDto(mailing, sent, failed), new MailContentDto(c.Subject, c.Title, c.Body, c.ButtonText, c.ButtonUrl, c.Note), failures);
    }

    public async Task<Result<MailingDto>> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        Mailing? mailing = await db.Mailings.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (mailing is null)
        {
            return MailingErrors.NotFound;
        }

        mailing.Cancel(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return (await GetAsync(id, cancellationToken)).Value.Mailing;
    }

    public async Task<bool> UnsubscribeAsync(Guid userId, string token, CancellationToken cancellationToken)
    {
        if (!links.IsValid(userId, token))
        {
            return false;
        }

        AppUser? user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return false;
        }

        user.UnsubscribedAt ??= time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static MailingDto ToDto(Mailing m, int sent, int failed) =>
        new(m.Id, m.Subject, m.Audience, m.Important, m.Status, m.Total, sent, failed, m.CreatedAt, m.FinishedAt);
}

/// <summary>
/// Фоновая отправка рассылок: по одному письму с паузой (<c>Email:SendDelayMs</c>, по умолчанию 1,5 с), чтобы почтовый
/// сервис не принял рассылку за спам. Состояние — в базе, поэтому после перезапуска отправка продолжается.
/// </summary>
internal sealed class MailingSender(IServiceScopeFactory scopes, IOptions<EmailOptions> options, TimeProvider time, ILogger<MailingSender> logger)
    : BackgroundService
{
    /// <summary>Как часто проверять, не появилась ли новая рассылка.</summary>
    public static TimeSpan IdlePause { get; set; } = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool sent;
            try
            {
                sent = await SendNextAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Нет базы при старте и т. п. — подождём и попробуем снова.
                logger.LogWarning(exception, "Отправка рассылки: ошибка, повторим позже");
                sent = false;
            }

            TimeSpan pause = sent ? TimeSpan.FromMilliseconds(Math.Max(0, options.Value.SendDelayMs)) : IdlePause;
            if (pause > TimeSpan.Zero)
            {
                await Task.Delay(pause, time, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }

    /// <summary>Отправляет одно письмо. false — отправлять нечего.</summary>
    internal async Task<bool> SendNextAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = scopes.CreateScope();
        IdentityDb db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        IMailTransport transport = scope.ServiceProvider.GetRequiredService<IMailTransport>();
        UnsubscribeLinks links = scope.ServiceProvider.GetRequiredService<UnsubscribeLinks>();

        Mailing? mailing = await db.Mailings.Where(m => m.Status == MailingStatus.Sending).OrderBy(m => m.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (mailing is null)
        {
            return false;
        }

        MailingRecipient? recipient = await db.MailingRecipients
            .Where(r => r.MailingId == mailing.Id && r.SentAt == null && r.Error == null)
            .OrderBy(r => r.Email)
            .FirstOrDefaultAsync(cancellationToken);
        if (recipient is null)
        {
            mailing.Finish(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Рассылка {MailingId} закончена", mailing.Id);
            return false;
        }

        string unsubscribe = links.Url(recipient.UserId);
        (string html, string text) = MailTemplate.Render(mailing.Content, links.SiteUrl, unsubscribe);
        try
        {
            await transport.SendAsync(new MailMessage(recipient.Email, mailing.Subject, html, text, unsubscribe), cancellationToken);
            recipient.Sent(time.GetUtcNow());
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            recipient.Failed(exception.Message);
            logger.LogWarning(exception, "Письмо рассылки {MailingId} не отправлено", mailing.Id);
        }

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
