using System.Net;
using EnglishPlatform.Identity.Application;
using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Tokens;
using Microsoft.Extensions.Options;

namespace EnglishPlatform.Identity.Infrastructure.Email;

/// <summary>Письма модуля Identity: код подтверждения почты, код сброса пароля, «пароль изменён».</summary>
internal sealed class AuthEmailSender(IMailTransport transport, IOptions<IdentityModuleOptions> options) : IAuthEmailSender
{
    private static readonly int Minutes = (int)EmailCode.Lifetime.TotalMinutes;

    private string SiteUrl => options.Value.PublicUrl.TrimEnd('/');

    public Task SendConfirmationCodeAsync(string email, string code, CancellationToken cancellationToken) =>
        transport.SendAsync(
            CodeLetter(
                email,
                subject: $"{code} — код подтверждения Owlish",
                title: "Подтвердите почту",
                intro: "Вы зарегистрировались в Owlish. Введите этот код на сайте, чтобы подтвердить адрес:",
                code,
                outro: "Если вы не регистрировались, просто проигнорируйте письмо."),
            cancellationToken);

    public Task SendPasswordResetCodeAsync(string email, string code, CancellationToken cancellationToken) =>
        transport.SendAsync(
            CodeLetter(
                email,
                subject: $"{code} — код для нового пароля Owlish",
                title: "Восстановление пароля",
                intro: "Кто-то (надеемся, вы) запросил смену пароля в Owlish. Код для нового пароля:",
                code,
                outro: "Если это были не вы, ничего не делайте — пароль останется прежним."),
            cancellationToken);

    public Task SendPasswordChangedAsync(string email, CancellationToken cancellationToken) =>
        transport.SendAsync(
            Letter(
                email,
                subject: "Пароль Owlish изменён",
                title: "Пароль изменён",
                paragraphs:
                [
                    "Пароль вашего аккаунта Owlish только что изменён, остальные устройства вышли из аккаунта.",
                    $"Если это были не вы, восстановите пароль: {SiteUrl}/forgot-password",
                ]),
            cancellationToken);

    private MailMessage CodeLetter(string to, string subject, string title, string intro, string code, string outro)
    {
        string text = $"{title}\n\n{intro}\n\n{code}\n\nКод действует {Minutes} минут.\n{outro}\n\n— Owlish, {SiteUrl}";
        string html = Layout(
            title,
            $"""
            <p style="margin:0 0 16px;font-size:16px;line-height:1.6">{Encode(intro)}</p>
            <p style="margin:0 0 16px;font-size:34px;font-weight:700;letter-spacing:8px;color:#4f46e5">{Encode(code)}</p>
            <p style="margin:0 0 8px;color:#6b7280">Код действует {Minutes} минут.</p>
            <p style="margin:0;color:#6b7280">{Encode(outro)}</p>
            """);
        return new MailMessage(to, subject, html, text);
    }

    private MailMessage Letter(string to, string subject, string title, string[] paragraphs)
    {
        string text = $"{title}\n\n{string.Join("\n\n", paragraphs)}\n\n— Owlish, {SiteUrl}";
        string html = Layout(title, string.Concat(paragraphs.Select(p => $"""<p style="margin:0 0 12px;font-size:16px;line-height:1.6">{Encode(p)}</p>""")));
        return new MailMessage(to, subject, html, text);
    }

    private string Layout(string title, string body) => MailTemplate.Wrap(title, body, SiteUrl);

    private static string Encode(string s) => WebUtility.HtmlEncode(s);
}
