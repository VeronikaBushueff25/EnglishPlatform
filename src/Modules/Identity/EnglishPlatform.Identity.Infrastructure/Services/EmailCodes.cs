using System.Security.Cryptography;
using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Persistence;
using EnglishPlatform.Identity.Infrastructure.Tokens;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Identity.Infrastructure.Services;

/// <summary>Выдача и проверка шестизначных кодов из писем.</summary>
internal sealed class EmailCodes(IdentityDb db, TimeProvider time)
{
    /// <summary>Новый код (старые того же назначения гаснут). null — прошлый код выдан меньше минуты назад.</summary>
    public async Task<string?> IssueAsync(Guid userId, EmailCodePurpose purpose, CancellationToken cancellationToken, string? newEmail = null)
    {
        DateTimeOffset now = time.GetUtcNow();
        List<EmailCode> open = await db.EmailCodes
            .Where(c => c.UserId == userId && c.Purpose == purpose && c.UsedAt == null)
            .ToListAsync(cancellationToken);
        if (open.Any(c => c.CreatedAt > now - EmailCode.ResendDelay))
        {
            return null;
        }

        foreach (EmailCode old in open)
        {
            old.Cancel(now);
        }

        // Старше суток коды не нужны даже для истории.
        await db.EmailCodes.Where(c => c.UserId == userId && c.CreatedAt < now.AddDays(-1)).ExecuteDeleteAsync(cancellationToken);

        string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.EmailCodes.Add(EmailCode.Issue(userId, purpose, Hash(userId, purpose, code), now, newEmail));
        await db.SaveChangesAsync(cancellationToken);
        return code;
    }

    /// <summary>Проверяет последний выданный код; неверная попытка тоже сохраняется (их число ограничено).</summary>
    public async Task<bool> VerifyAsync(Guid userId, EmailCodePurpose purpose, string code, CancellationToken cancellationToken) =>
        await UseAsync(userId, purpose, code, cancellationToken) is not null;

    /// <summary>Как <see cref="VerifyAsync"/>, но возвращает погашенный код (для смены почты — с новым адресом) или null.</summary>
    public async Task<EmailCode?> UseAsync(Guid userId, EmailCodePurpose purpose, string code, CancellationToken cancellationToken)
    {
        EmailCode? current = await db.EmailCodes
            .Where(c => c.UserId == userId && c.Purpose == purpose && c.UsedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return null;
        }

        bool ok = current.TryUse(Hash(userId, purpose, code.Trim()), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return ok ? current : null;
    }

    private static string Hash(Guid userId, EmailCodePurpose purpose, string code) => TokenIssuer.Hash($"{userId:N}:{purpose}:{code}");
}
