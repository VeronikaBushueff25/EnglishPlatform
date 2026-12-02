using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Identity.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Identity.Infrastructure.Endpoints;

internal static class AdminUserEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        RouteGroupBuilder admin = api.MapGroup("/admin/users")
            .WithTags("Admin: users")
            .RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/", async (string? search, string? filter, int? page, int? pageSize, IAdminUserService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(search, filter, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), ct)))
            .WithName("AdminListUsers")
            .WithSummary("Пользователи; filter: supporters — поддержали проект, blocked — заблокированные");

        admin.MapPut("/{id:guid}/blocked", async (Guid id, SetUserBlockedRequest request, IAdminUserService service, ICurrentUser currentUser, CancellationToken ct) =>
                (await service.SetBlockedAsync(id, request.Blocked, currentUser.UserId, ct)).ToHttpResult())
            .WithName("AdminSetUserBlocked")
            .WithSummary("Заблокировать (сессии закрываются, войти нельзя) или разблокировать")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapPut("/{id:guid}/role", async (Guid id, SetUserRoleRequest request, IAdminUserService service, ICurrentUser currentUser, CancellationToken ct) =>
                (await service.SetRoleAsync(id, request.Role, currentUser.UserId, ct)).ToHttpResult())
            .WithValidation<SetUserRoleRequest>()
            .WithName("AdminSetUserRole")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
