using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EnglishPlatform.Identity.Infrastructure.Email;

/// <summary>
/// Почта для писем приложения (раздел Email). Пустой <see cref="Host"/> — письма не отправляются, а пишутся в лог
/// (разработка, тесты). Для Mail.ru: smtp.mail.ru, порт 465, логин — полный адрес, пароль — «пароль для внешнего
/// приложения» из настроек безопасности почты (обычный пароль ящика SMTP не примет).
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    public string? Host { get; set; }

    /// <summary>465 — SSL сразу при подключении, 587 — STARTTLS.</summary>
    public int Port { get; set; } = 465;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Адрес отправителя; у Mail.ru должен совпадать с ящиком, от имени которого вход.</summary>
    public string? FromAddress { get; set; }

    public string FromName { get; set; } = "Owlish";

    /// <summary>Пауза между письмами рассылки, мс: почтовые сервисы не любят, когда письма идут сплошным потоком.</summary>
    public int SendDelayMs { get; set; } = 1500;

    public bool Enabled => !string.IsNullOrWhiteSpace(Host);
}

/// <summary>
/// Готовое письмо: тема, HTML и простой текст (для почтовиков без HTML и против спам-фильтров).
/// <c>UnsubscribeUrl</c> — для рассылок: попадает в заголовок List-Unsubscribe, почтовики показывают «Отписаться».
/// </summary>
public sealed record MailMessage(string To, string Subject, string Html, string Text, string? UnsubscribeUrl = null);

public interface IMailTransport
{
    Task SendAsync(MailMessage message, CancellationToken cancellationToken);
}

/// <summary>Отправка через SMTP (MailKit: поддерживает и SSL на 465, и STARTTLS на 587).</summary>
internal sealed class SmtpMailTransport(IOptions<EmailOptions> options, ILogger<SmtpMailTransport> logger) : IMailTransport
{
    public async Task SendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        EmailOptions o = options.Value;
        string host = o.Host ?? throw new InvalidOperationException("Не задан Email:Host");
        string from = o.FromAddress ?? o.UserName ?? throw new InvalidOperationException("Не задан Email:FromAddress");
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.FromName, from));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.Html, TextBody = message.Text }.ToMessageBody();
        if (message.UnsubscribeUrl is not null)
        {
            mime.Headers.Add("List-Unsubscribe", $"<{message.UnsubscribeUrl}>");
        }

        using var client = new SmtpClient { Timeout = 20_000 };
        SecureSocketOptions security = o.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable;
        await client.ConnectAsync(host, o.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(o.UserName))
        {
            await client.AuthenticateAsync(o.UserName, o.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Письмо «{Subject}» отправлено", message.Subject);
    }
}

/// <summary>Без SMTP: письмо целиком в лог — код можно взять оттуда при разработке.</summary>
internal sealed class LoggingMailTransport(ILogger<LoggingMailTransport> logger) : IMailTransport
{
    public Task SendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Письмо (SMTP не настроен) для {To}: {Subject}\n{Text}", message.To, message.Subject, message.Text);
        return Task.CompletedTask;
    }
}
