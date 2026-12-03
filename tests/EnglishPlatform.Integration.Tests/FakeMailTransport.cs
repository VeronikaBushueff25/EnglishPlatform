using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using EnglishPlatform.Identity.Infrastructure.Email;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Почта в тестах: письма не уходят, а складываются сюда — код берём из последнего письма адресату.</summary>
public sealed partial class FakeMailTransport : IMailTransport
{
    // Общая на все тестовые серверы: фоновую рассылку может отправить сервер соседнего класса тестов (база общая),
    // а адреса у тестов уникальные, поэтому письма не путаются.
    private static readonly ConcurrentQueue<MailMessage> All = new();

    public ConcurrentQueue<MailMessage> Sent => All;

    public Task SendAsync(MailMessage message, CancellationToken cancellationToken)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public MailMessage[] To(string email) => Sent.Where(m => string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase)).ToArray();

    public string LastCode(string email) => Code().Match(To(email).Last().Subject).Value;

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex Code();
}
