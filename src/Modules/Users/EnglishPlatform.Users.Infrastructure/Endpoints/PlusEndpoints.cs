using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Users.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Users.Infrastructure.Endpoints;

internal static class PlusEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        // Что входит в Plus и как оплатить — открыто и гостям (страница /plus).
        api.MapGet("/plus", (PlusService service) => TypedResults.Ok(service.Offer()))
            .WithTags("Plus")
            .AllowAnonymous()
            .WithName("GetPlusOffer");

        api.MapPost("/me/plus/promo", async (RedeemPromoRequest request, PlusService service, CancellationToken ct) =>
                (await service.RedeemAsync(request, ct)).ToHttpResult())
            .WithTags("Plus")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<RedeemPromoRequest>()
            .WithName("RedeemPlusPromo")
            .WithSummary("Ввести промокод на Plus")
            .Produces<RedeemPromoResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        RouteGroupBuilder admin = api.MapGroup("/admin/plus").WithTags("Admin: plus").RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/users/{userId:guid}", async (Guid userId, PlusService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetForAdminAsync(userId, ct)))
            .WithName("AdminGetUserPlus");

        admin.MapPost("/users/{userId:guid}/grant", async (Guid userId, GrantPlusRequest request, PlusService service, CancellationToken ct) =>
                (await service.GrantAsync(userId, request, ct)).ToHttpResult())
            .WithValidation<GrantPlusRequest>()
            .WithName("AdminGrantPlus")
            .WithSummary("Включить или продлить Plus (например, после оплаты по ссылке)")
            .Produces<AdminPlusDto>();

        admin.MapPost("/users/{userId:guid}/cancel", async (Guid userId, CancelPlusRequest request, PlusService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CancelAsync(userId, request, ct)))
            .WithValidation<CancelPlusRequest>()
            .WithName("AdminCancelPlus");

        admin.MapGet("/promo-codes", async (PlusService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListPromoCodesAsync(ct)))
            .WithName("AdminListPromoCodes");

        admin.MapPost("/promo-codes", async (CreatePromoCodeRequest request, PlusService service, CancellationToken ct) =>
                (await service.CreatePromoCodeAsync(request, ct)).ToHttpResult())
            .WithValidation<CreatePromoCodeRequest>()
            .WithName("AdminCreatePromoCode")
            .Produces<PromoCodeDto>();

        admin.MapPut("/promo-codes/{id:guid}/active", async (Guid id, SetPromoActiveRequest request, PlusService service, CancellationToken ct) =>
                (await service.SetPromoActiveAsync(id, request.Active, ct)).ToHttpResult())
            .WithName("AdminSetPromoActive")
            .Produces<PromoCodeDto>();
    }
}
