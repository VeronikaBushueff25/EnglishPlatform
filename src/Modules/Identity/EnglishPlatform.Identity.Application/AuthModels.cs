using System.ComponentModel.DataAnnotations;

namespace EnglishPlatform.Identity.Application;

public sealed record RegisterRequest(
    [property: Required(ErrorMessage = "Укажите email")]
    [property: EmailAddress(ErrorMessage = "Некорректный email")]
    [property: MaxLength(256)]
    string Email,
    [property: Required(ErrorMessage = "Укажите пароль")]
    [property: MinLength(8, ErrorMessage = "Пароль не короче 8 символов")]
    [property: MaxLength(128)]
    string Password);

/// <summary><c>RememberMe</c> — оставаться в аккаунте после закрытия браузера (по умолчанию да).</summary>
public sealed record LoginRequest(
    [property: Required(ErrorMessage = "Укажите email")]
    [property: MaxLength(256)]
    string Email,
    [property: Required(ErrorMessage = "Укажите пароль")]
    [property: MaxLength(128)]
    string Password,
    bool RememberMe = true);

public sealed record ForgotPasswordRequest(
    [property: Required(ErrorMessage = "Укажите email")]
    [property: EmailAddress(ErrorMessage = "Некорректный email")]
    [property: MaxLength(256)]
    string Email);

/// <summary>Новый пароль по коду из письма «Восстановление пароля».</summary>
public sealed record ResetPasswordRequest(
    [property: Required(ErrorMessage = "Укажите email")]
    [property: EmailAddress(ErrorMessage = "Некорректный email")]
    [property: MaxLength(256)]
    string Email,
    [property: Required(ErrorMessage = "Введите код из письма")]
    [property: RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Код — 6 цифр из письма")]
    string Code,
    [property: Required(ErrorMessage = "Укажите новый пароль")]
    [property: MinLength(8, ErrorMessage = "Пароль не короче 8 символов")]
    [property: MaxLength(128)]
    string NewPassword);

/// <summary>Код подтверждения почты из письма после регистрации.</summary>
public sealed record ConfirmEmailRequest(
    [property: Required(ErrorMessage = "Введите код из письма")]
    [property: RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Код — 6 цифр из письма")]
    string Code);

/// <summary>Смена пароля, когда старый известен.</summary>
public sealed record ChangePasswordRequest(
    [property: Required(ErrorMessage = "Укажите текущий пароль")]
    [property: MaxLength(128)]
    string CurrentPassword,
    [property: Required(ErrorMessage = "Укажите новый пароль")]
    [property: MinLength(8, ErrorMessage = "Пароль не короче 8 символов")]
    [property: MaxLength(128)]
    string NewPassword);

/// <summary>Смена почты, шаг 1: новый адрес и текущий пароль (чтобы не сменили с чужого открытого устройства).</summary>
public sealed record ChangeEmailRequest(
    [property: Required(ErrorMessage = "Укажите новую почту")]
    [property: EmailAddress(ErrorMessage = "Некорректный email")]
    [property: MaxLength(256)]
    string NewEmail,
    [property: Required(ErrorMessage = "Укажите текущий пароль")]
    [property: MaxLength(128)]
    string CurrentPassword);

/// <summary>Смена почты, шаг 2: код из письма, пришедшего на новый адрес.</summary>
public sealed record ConfirmChangeEmailRequest(
    [property: Required(ErrorMessage = "Введите код из письма")]
    [property: RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Код — 6 цифр из письма")]
    string Code);

/// <summary>Ответ входа и обновления. Refresh-токен сюда не попадает: он уходит в httpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, AuthUser User);

/// <summary><c>EmailConfirmed</c> — адрес подтверждён кодом из письма.</summary>
public sealed record AuthUser(Guid Id, string Email, IReadOnlyCollection<string> Roles, bool EmailConfirmed);

/// <summary>Результат входа для эндпоинта: ответ клиенту и refresh-токен для cookie.</summary>
/// <summary><c>Persistent</c> — cookie с датой окончания («запомнить меня»); иначе сеансовая, до закрытия браузера.</summary>
public sealed record AuthSession(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt, bool Persistent = true);
