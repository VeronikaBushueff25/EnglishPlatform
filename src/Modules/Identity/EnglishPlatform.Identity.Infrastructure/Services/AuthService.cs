using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Identity.Application;
using EnglishPlatform.Identity.Contracts;
using EnglishPlatform.Identity.Domain;
using EnglishPlatform.Identity.Infrastructure.Persistence;
using EnglishPlatform.Identity.Infrastructure.Tokens;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnglishPlatform.Identity.Infrastructure.Services;

internal sealed class AuthService(
    UserManager<AppUser> userManager,
    IdentityDb db,
    TokenIssuer tokenIssuer,
    IEventBus eventBus,
    IAuthEmailSender emailSender,
    EmailCodes codes,
    ICurrentUser currentUser,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    private TimeSpan RefreshLifetime => TimeSpan.FromDays(jwtOptions.Value.RefreshTokenDays);

    /// <summary>Без «запомнить меня» сеанс живёт до закрытия браузера, но и при открытом — не дольше суток без входа.</summary>
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(1);

    private TimeSpan LifetimeFor(bool persistent) => persistent ? RefreshLifetime : SessionLifetime;

    public async Task<Result<AuthSession>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        string email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return AuthErrors.EmailTaken;
        }

        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            UserName = email,
            CreatedAt = timeProvider.GetUtcNow(),
        };

        IdentityResult created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? AuthErrors.EmailTaken
                : AuthErrors.WeakPassword(ToDetails(created, "password"));
        }

        await userManager.AddToRoleAsync(user, Roles.User);
        logger.LogInformation("Зарегистрирован пользователь {UserId}", user.Id);

        await eventBus.PublishAsync(new UserRegistered(user.Id, email, user.CreatedAt), cancellationToken);

        // Письмо с кодом — не повод сорвать регистрацию: если почта не ушла, код можно запросить ещё раз.
        await SendConfirmationAsync(user, cancellationToken);
        return await CreateSessionAsync(user, cancellationToken);
    }

    public async Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return AuthErrors.InvalidCredentials;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return AuthErrors.LockedOut;
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            return await userManager.IsLockedOutAsync(user) ? AuthErrors.LockedOut : AuthErrors.InvalidCredentials;
        }

        // О блокировке говорим только после верного пароля: иначе по ответу можно узнать, что такой аккаунт есть.
        if (user.BlockedAt is not null)
        {
            return AuthErrors.Blocked;
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return await CreateSessionAsync(user, cancellationToken, request.RememberMe);
    }

    public async Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthErrors.InvalidRefreshToken;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string hash = TokenIssuer.Hash(refreshToken);
        RefreshToken? stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        if (stored.WasReplaced)
        {
            // Повторное использование заменённого токена: считаем, что его украли, закрываем все сессии.
            logger.LogWarning("Повторно использован refresh-токен пользователя {UserId}, все сессии отозваны", stored.UserId);
            await RevokeAllAsync(stored.UserId, now, cancellationToken);
            return AuthErrors.InvalidRefreshToken;
        }

        if (!stored.IsActive(now))
        {
            return AuthErrors.InvalidRefreshToken;
        }

        AppUser? user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || user.BlockedAt is not null || await userManager.IsLockedOutAsync(user))
        {
            return AuthErrors.InvalidRefreshToken;
        }

        // Новый токен наследует выбор «запомнить меня».
        string newToken = TokenIssuer.CreateRefreshToken();
        var next = RefreshToken.Issue(user.Id, TokenIssuer.Hash(newToken), now, LifetimeFor(stored.Persistent), stored.Persistent);
        stored.ReplaceWith(next, now);
        db.RefreshTokens.Add(next);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildSessionAsync(user, newToken, next.ExpiresAt, next.Persistent);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        string hash = TokenIssuer.Hash(refreshToken);
        RefreshToken? stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (stored is not null)
        {
            stored.Revoke(timeProvider.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user?.Email is null)
        {
            return;
        }

        // Код уже ушёл меньше минуты назад — второе письмо не шлём, ответ тот же.
        string? code = await codes.IssueAsync(user.Id, EmailCodePurpose.ResetPassword, cancellationToken);
        if (code is not null)
        {
            await TrySendAsync(() => emailSender.SendPasswordResetCodeAsync(user.Email, code, cancellationToken), user.Id);
        }
    }

    public async Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user?.Email is null)
        {
            return AuthErrors.InvalidCode;
        }

        // Сначала правила пароля: иначе слабый пароль «сжёг» бы код.
        if (await ValidatePasswordAsync(user, request.NewPassword) is { } weak)
        {
            return weak;
        }

        if (!await codes.VerifyAsync(user.Id, EmailCodePurpose.ResetPassword, request.Code, cancellationToken))
        {
            return AuthErrors.InvalidCode;
        }

        string token = await userManager.GeneratePasswordResetTokenAsync(user);
        IdentityResult result = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            return AuthErrors.WeakPassword(ToDetails(result, "newPassword"));
        }

        // Код пришёл на эту почту — значит, она настоящая.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
        }

        // После смены пароля все старые сессии закрываются.
        await RevokeAllAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        await userManager.ResetAccessFailedCountAsync(user);
        await TrySendAsync(() => emailSender.SendPasswordChangedAsync(user.Email, cancellationToken), user.Id);
        return Result.Success();
    }

    public async Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        if (user.EmailConfirmed)
        {
            return Result.Success();
        }

        if (!await codes.VerifyAsync(user.Id, EmailCodePurpose.ConfirmEmail, request.Code, cancellationToken))
        {
            return AuthErrors.InvalidCode;
        }

        user.EmailConfirmed = true;
        await userManager.UpdateAsync(user);
        logger.LogInformation("Почта пользователя {UserId} подтверждена", user.Id);
        return Result.Success();
    }

    public async Task<Result> ResendConfirmationAsync(CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        if (user.EmailConfirmed)
        {
            return AuthErrors.AlreadyConfirmed;
        }

        return await SendConfirmationAsync(user, cancellationToken);
    }

    public async Task<Result<AuthSession>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user?.Email is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        IdentityResult result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "PasswordMismatch")
                ? AuthErrors.WrongCurrentPassword
                : AuthErrors.WeakPassword(ToDetails(result, "newPassword"));
        }

        // Остальные устройства выходят; этому выдаём новую сессию, чтобы не выкинуть со страницы.
        await RevokeAllAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        await TrySendAsync(() => emailSender.SendPasswordChangedAsync(user.Email, cancellationToken), user.Id);
        logger.LogInformation("Пользователь {UserId} сменил пароль", user.Id);
        return await CreateSessionAsync(user, cancellationToken);
    }

    public async Task<Result> RequestEmailChangeAsync(ChangeEmailRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user?.Email is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        if (!await userManager.CheckPasswordAsync(user, request.CurrentPassword))
        {
            return AuthErrors.WrongCurrentPassword;
        }

        string newEmail = request.NewEmail.Trim();
        if (string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            return AuthErrors.SameEmail;
        }

        if (await userManager.FindByEmailAsync(newEmail) is not null)
        {
            return AuthErrors.EmailTaken;
        }

        string? code = await codes.IssueAsync(user.Id, EmailCodePurpose.ChangeEmail, cancellationToken, newEmail);
        if (code is null)
        {
            return AuthErrors.ResendTooSoon;
        }

        return await TrySendAsync(() => emailSender.SendChangeEmailCodeAsync(newEmail, code, cancellationToken), user.Id)
            ? Result.Success()
            : AuthErrors.MailFailed;
    }

    public async Task<Result<AuthSession>> ConfirmEmailChangeAsync(ConfirmChangeEmailRequest request, CancellationToken cancellationToken)
    {
        AppUser? user = await userManager.FindByIdAsync(currentUser.UserId.ToString());
        if (user?.Email is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        EmailCode? used = await codes.UseAsync(user.Id, EmailCodePurpose.ChangeEmail, request.Code, cancellationToken);
        if (used?.NewEmail is not { } newEmail)
        {
            return AuthErrors.InvalidCode;
        }

        // Пока шло письмо, адрес мог занять кто-то другой.
        if (await userManager.FindByEmailAsync(newEmail) is { } other && other.Id != user.Id)
        {
            return AuthErrors.EmailTaken;
        }

        string oldEmail = user.Email;
        user.Email = newEmail;
        user.UserName = newEmail;
        // Код пришёл на новый адрес — он настоящий.
        user.EmailConfirmed = true;
        IdentityResult updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return updated.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? AuthErrors.EmailTaken
                : Error.Validation("auth.invalid_email", "Эта почта не подходит", ToDetails(updated, "newEmail"));
        }

        await RevokeAllAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        await TrySendAsync(() => emailSender.SendEmailChangedAsync(oldEmail, newEmail, cancellationToken), user.Id);
        logger.LogInformation("Пользователь {UserId} сменил почту", user.Id);
        return await CreateSessionAsync(user, cancellationToken);
    }

    private async Task<Result> SendConfirmationAsync(AppUser user, CancellationToken cancellationToken)
    {
        string? code = await codes.IssueAsync(user.Id, EmailCodePurpose.ConfirmEmail, cancellationToken);
        if (code is null)
        {
            return AuthErrors.ResendTooSoon;
        }

        return await TrySendAsync(() => emailSender.SendConfirmationCodeAsync(user.Email!, code, cancellationToken), user.Id)
            ? Result.Success()
            : AuthErrors.MailFailed;
    }

    /// <summary>Почта могла не ответить: пишем в лог и не роняем запрос.</summary>
    private async Task<bool> TrySendAsync(Func<Task> send, Guid userId)
    {
        try
        {
            await send();
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Не удалось отправить письмо пользователю {UserId}", userId);
            return false;
        }
    }

    private async Task<Error?> ValidatePasswordAsync(AppUser user, string password)
    {
        List<IdentityError> errors = [];
        foreach (IPasswordValidator<AppUser> validator in userManager.PasswordValidators)
        {
            IdentityResult check = await validator.ValidateAsync(userManager, user, password);
            errors.AddRange(check.Errors);
        }

        return errors.Count == 0 ? null : AuthErrors.WeakPassword(ToDetails(IdentityResult.Failed([.. errors]), "newPassword"));
    }

    private async Task<AuthSession> CreateSessionAsync(AppUser user, CancellationToken cancellationToken, bool persistent = true)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        string refreshToken = TokenIssuer.CreateRefreshToken();
        var stored = RefreshToken.Issue(user.Id, TokenIssuer.Hash(refreshToken), now, LifetimeFor(persistent), persistent);
        db.RefreshTokens.Add(stored);
        await db.SaveChangesAsync(cancellationToken);

        return await BuildSessionAsync(user, refreshToken, stored.ExpiresAt, persistent);
    }

    private async Task<AuthSession> BuildSessionAsync(AppUser user, string refreshToken, DateTimeOffset refreshExpiresAt, bool persistent = true)
    {
        IList<string> roles = await userManager.GetRolesAsync(user);
        (string accessToken, DateTimeOffset expiresAt) = tokenIssuer.CreateAccessToken(user.Id, user.Email!, roles);

        return new AuthSession(
            new AuthResponse(accessToken, expiresAt, new AuthUser(user.Id, user.Email!, roles.ToArray(), user.EmailConfirmed)),
            refreshToken,
            refreshExpiresAt,
            persistent);
    }

    private Task RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), cancellationToken);

    private static Dictionary<string, string[]> ToDetails(IdentityResult result, string field) =>
        new() { [field] = result.Errors.Select(e => e.Description).ToArray() };
}
