using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using EnglishPlatform.Identity.Infrastructure.Email;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Почта в тестах: письма не уходят, а складываются сюда — код берём из последнего письма адресату.</summary>
public sealed partial class FakeMailTransport : IMailTransport
{
    public ConcurrentQueue<MailMessage> Sent { get; } = new();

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
