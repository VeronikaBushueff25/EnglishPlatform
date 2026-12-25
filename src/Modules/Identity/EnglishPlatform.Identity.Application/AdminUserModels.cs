using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Results;

namespace EnglishPlatform.Identity.Application;

/// <summary>
/// <c>IsLockedOut</c> — временная блокировка после неудачных входов; <c>IsBlocked</c> — заблокирован администратором;
/// <c>IsSupporter</c> — отметил, что поддержал проект; <c>PlusUntil</c> — до какого момента действует Plus (null — нет).
/// </summary>
public sealed record AdminUserDto(
    Guid Id,
    string Email,
    IReadOnlyCollection<string> Roles,
    DateTimeOffset CreatedAt,
    bool IsLockedOut,
    bool IsBlocked = false,
    bool IsSupporter = false,
    bool EmailConfirmed = false,
    DateTimeOffset? PlusUntil = null);

public sealed record SetUserBlockedRequest(bool Blocked);

public sealed record SetUserRoleRequest(
    [property: Required(ErrorMessage = "Укажите роль")]
    string Role);

public interface IAdminUserService
{
    /// <param name="filter">null — все; supporters — поддержали проект; plus — с Plus; blocked — заблокированные.</param>
    Task<PagedResult<AdminUserDto>> ListAsync(string? search, string? filter, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Блокирует (все сессии закрываются, войти нельзя) или разблокирует пользователя.</summary>
    Task<Result> SetBlockedAsync(Guid userId, bool blocked, Guid actingAdminId, CancellationToken cancellationToken);

    /// <summary>Назначает пользователю ровно одну роль из <see cref="BuildingBlocks.Security.Roles"/>.</summary>
    Task<Result> SetRoleAsync(Guid userId, string role, Guid actingAdminId, CancellationToken cancellationToken);
}

public static class AdminUserErrors
{
    public static readonly Error NotFound = Error.NotFound("users.not_found", "Пользователь не найден");

    public static readonly Error UnknownRole = Error.Validation("users.unknown_role", "Неизвестная роль");

    public static readonly Error CannotBlockSelf = Error.Conflict("users.cannot_block_self", "Нельзя заблокировать самого себя");

    public static readonly Error CannotBlockAdmin =
        Error.Conflict("users.cannot_block_admin", "Администратора заблокировать нельзя — сначала смените ему роль");

    public static readonly Error CannotDemoteSelf =
        Error.Conflict("users.cannot_demote_self", "Нельзя снять роль администратора с самого себя");
}
