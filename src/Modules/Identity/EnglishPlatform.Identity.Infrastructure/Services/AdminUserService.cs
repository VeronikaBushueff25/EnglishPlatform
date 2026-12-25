using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Identity.Application;
using EnglishPlatform.Identity.Infrastructure.Persistence;
using EnglishPlatform.Users.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Identity.Infrastructure.Services;

internal sealed class AdminUserService(IdentityDb db, UserManager<AppUser> userManager, ISupporters supporters, IPlusAccess plus, TimeProvider timeProvider) : IAdminUserService
{
    public async Task<PagedResult<AdminUserDto>> ListAsync(string? search, string? filter, PageRequest page, CancellationToken cancellationToken)
    {
        IQueryable<AppUser> users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string normalized = search.Trim().ToUpperInvariant();
            users = users.Where(u => u.NormalizedEmail!.Contains(normalized));
        }

        if (filter == "blocked")
        {
            users = users.Where(u => u.BlockedAt != null);
        }
        else if (filter == "supporters")
        {
            List<Guid> ids = (await supporters.AllAsync(cancellationToken)).ToList();
            users = users.Where(u => ids.Contains(u.Id));
        }
        else if (filter == "plus")
        {
            List<Guid> ids = (await plus.AllActiveAsync(cancellationToken)).ToList();
            users = users.Where(u => ids.Contains(u.Id));
        }

        long total = await users.LongCountAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        var rows = await users
            .OrderBy(u => u.Email)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.CreatedAt,
                u.LockoutEnd,
                u.BlockedAt,
                u.EmailConfirmed,
                Roles = db.UserRoles.Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        List<Guid> rowIds = rows.Select(r => r.Id).ToList();
        IReadOnlySet<Guid> supporting = await supporters.WhichAsync(rowIds, cancellationToken);
        IReadOnlyDictionary<Guid, DateTimeOffset> plusUntil = await plus.ActiveAsync(rowIds, cancellationToken);
        AdminUserDto[] items = rows
            .Select(r => new AdminUserDto(
                r.Id, r.Email!, r.Roles, r.CreatedAt, r.LockoutEnd > now, r.BlockedAt != null, supporting.Contains(r.Id), r.EmailConfirmed,
                plusUntil.TryGetValue(r.Id, out DateTimeOffset until) ? until : null))
            .ToArray();

        return new PagedResult<AdminUserDto>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<Result> SetBlockedAsync(Guid userId, bool blocked, Guid actingAdminId, CancellationToken cancellationToken)
    {
        if (userId == actingAdminId && blocked)
        {
            return AdminUserErrors.CannotBlockSelf;
        }

        AppUser? user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return AdminUserErrors.NotFound;
        }

        if (blocked && await userManager.IsInRoleAsync(user, Roles.Admin))
        {
            return AdminUserErrors.CannotBlockAdmin;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        user.BlockedAt = blocked ? user.BlockedAt ?? now : null;
        await userManager.UpdateAsync(user);
        if (blocked)
        {
            // Закрываем все сессии: обновить токен больше не выйдет, текущий доступ истечёт за несколько минут.
            await db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), cancellationToken);
        }

        return Result.Success();
    }

    public async Task<Result> SetRoleAsync(Guid userId, string role, Guid actingAdminId, CancellationToken cancellationToken)
    {
        if (!Roles.All.Contains(role))
        {
            return AdminUserErrors.UnknownRole;
        }

        if (userId == actingAdminId && role != Roles.Admin)
        {
            return AdminUserErrors.CannotDemoteSelf;
        }

        AppUser? user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return AdminUserErrors.NotFound;
        }

        IList<string> current = await userManager.GetRolesAsync(user);
        await userManager.RemoveFromRolesAsync(user, current.Where(r => r != role));
        if (!current.Contains(role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        // Новая роль попадёт в токен при следующем обновлении access-токена (не позже 15 минут).
        return Result.Success();
    }
}
