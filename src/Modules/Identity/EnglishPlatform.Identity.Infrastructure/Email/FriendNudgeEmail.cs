using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Persistence;
using EnglishPlatform.Identity.Infrastructure.Services;
using EnglishPlatform.Social.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Identity.Infrastructure.Email;

/// <summary>
/// Друг нажал «Напомнить» — короткое письмо. Не уходит тем, кто отписался от писем или заблокирован;
/// ошибка почты не мешает самому напоминанию (оно уже есть в уведомлениях).
/// </summary>
internal sealed class FriendNudgeEmail(IdentityDb db, IMailTransport transport, UnsubscribeLinks links, ILogger<FriendNudgeEmail> logger)
    : IIntegrationEventHandler<FriendNudged>
{
    public async Task HandleAsync(FriendNudged e, CancellationToken cancellationToken)
    {
        AppUser? user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == e.UserId, cancellationToken);
        if (user?.Email is null || user.UnsubscribedAt is not null || user.BlockedAt is not null)
        {
            return;
        }

        string pet = string.IsNullOrWhiteSpace(e.PetName) ? "Ваш питомец" : e.PetName;
        var content = new MailContent(
            $"{e.FromName} напоминает: {pet} ждёт занятия",
            $"{pet} скучает!",
            $"""
             Ваш друг **{e.FromName}** заметил, что сегодня вы ещё не занимались, и нажал «Напомнить».

             Даже пять минут сохранят серию дней — а {pet} обрадуется угощению.
             """,
            "Позаниматься",
            $"{links.SiteUrl}/learn",
            "Письмо пришло, потому что друг в Owlish нажал «Напомнить». Не больше одного такого письма в день.");
        string unsubscribe = links.Url(user.Id);
        (string html, string text) = MailTemplate.Render(content, links.SiteUrl, unsubscribe);
        try
        {
            await transport.SendAsync(new MailMessage(user.Email, content.Subject, html, text, unsubscribe), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Письмо-напоминание от друга не отправлено");
        }
    }
}
