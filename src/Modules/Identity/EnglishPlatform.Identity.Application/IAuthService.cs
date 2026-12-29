using EnglishPlatform.BuildingBlocks.Results;

namespace EnglishPlatform.Identity.Application;

public interface IAuthService
{
    Task<Result<AuthSession>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<Result<AuthSession>> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Отправляет код сброса. Всегда успешен, чтобы по ответу нельзя было узнать, зарегистрирован ли email.</summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Новый пароль по коду из письма. Заодно подтверждает почту: код пришёл на неё.</summary>
    Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Подтверждение почты текущего пользователя кодом из письма.</summary>
    Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    /// <summary>Ещё одно письмо с кодом подтверждения (не чаще раза в минуту).</summary>
    Task<Result> ResendConfirmationAsync(CancellationToken cancellationToken);

    /// <summary>Смена пароля: остальные сессии закрываются, текущая получает новый refresh-токен.</summary>
    Task<Result<AuthSession>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Смена почты, шаг 1: проверка пароля и свободного адреса, код уходит на новую почту.</summary>
    Task<Result> RequestEmailChangeAsync(ChangeEmailRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Смена почты, шаг 2: по коду адрес меняется (и сразу подтверждён), на старый уходит уведомление,
    /// остальные устройства выходят, это получает новую сессию с новым адресом.
    /// </summary>
    Task<Result<AuthSession>> ConfirmEmailChangeAsync(ConfirmChangeEmailRequest request, CancellationToken cancellationToken);
}

/// <summary>Письма модуля: коды и уведомления. Шаблоны — здесь, доставка (SMTP или лог) — отдельно.</summary>
public interface IAuthEmailSender
{
    Task SendConfirmationCodeAsync(string email, string code, CancellationToken cancellationToken);

    Task SendPasswordResetCodeAsync(string email, string code, CancellationToken cancellationToken);

    Task SendPasswordChangedAsync(string email, CancellationToken cancellationToken);

    Task SendChangeEmailCodeAsync(string newEmail, string code, CancellationToken cancellationToken);

    /// <summary>На старый адрес: почта аккаунта сменилась.</summary>
    Task SendEmailChangedAsync(string oldEmail, string newEmail, CancellationToken cancellationToken);
}

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "Неверный email или пароль");

    public static readonly Error LockedOut =
        Error.Unauthorized("auth.locked_out", "Слишком много неудачных попыток. Попробуйте через несколько минут");

    public static readonly Error EmailTaken =
        Error.Conflict("auth.email_taken", "Пользователь с таким email уже зарегистрирован");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("auth.invalid_refresh_token", "Сессия истекла, войдите заново");

    public static readonly Error InvalidCode =
        Error.Validation("auth.invalid_code", "Неверный или устаревший код. Запросите новый");

    public static readonly Error ResendTooSoon =
        Error.Conflict("auth.resend_too_soon", "Письмо уже отправлено. Новый код можно запросить через минуту");

    public static readonly Error SameEmail =
        Error.Validation("auth.same_email", "Это и так ваша почта");

    public static readonly Error AlreadyConfirmed =
        Error.Conflict("auth.already_confirmed", "Почта уже подтверждена");

    public static readonly Error Blocked =
        Error.Forbidden("auth.blocked", "Аккаунт заблокирован. Если это ошибка, напишите нам — разберёмся");

    public static readonly Error MailFailed =
        Error.Conflict("auth.mail_failed", "Не удалось отправить письмо. Попробуйте ещё раз через пару минут");

    /// <summary>Не 401: иначе клиент решит, что сессия истекла, и разлогинит.</summary>
    public static readonly Error WrongCurrentPassword =
        Error.Validation("auth.wrong_current_password", "Текущий пароль неверен");

    public static Error WeakPassword(IReadOnlyDictionary<string, string[]> details) =>
        Error.Validation("auth.weak_password", "Пароль не подходит", details);
}
