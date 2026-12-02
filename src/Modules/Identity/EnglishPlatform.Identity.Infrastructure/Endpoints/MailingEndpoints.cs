using System.Net;
using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Identity.Application;
using EnglishPlatform.Identity.Infrastructure.Email;
using EnglishPlatform.Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Identity.Infrastructure.Endpoints;

internal static class MailingEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        RouteGroupBuilder admin = api.MapGroup("/admin/mailings").WithTags("Admin: mailings").RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/", async (IMailingService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)))
            .WithName("AdminListMailings");

        admin.MapGet("/audiences", async (IMailingService service, CancellationToken ct) => TypedResults.Ok(await service.AudiencesAsync(ct)))
            .WithName("AdminMailingAudiences")
            .WithSummary("Сколько получателей в каждой группе");

        admin.MapPost("/preview", (MailContentDto content, IMailingService service) => TypedResults.Ok(service.Preview(content)))
            .WithValidation<MailContentDto>()
            .WithName("AdminPreviewMailing")
            .WithSummary("Письмо так, как его увидят получатели (HTML и текст)");

        admin.MapPost("/test", async (MailContentDto content, IMailingService service, CancellationToken ct) =>
                (await service.SendTestAsync(content, ct)).ToHttpResult())
            .WithValidation<MailContentDto>()
            .WithName("AdminSendTestMailing")
            .WithSummary("Отправить письмо себе — проверить, как оно выглядит в почте")
            .Produces(StatusCodes.Status204NoContent);

        admin.MapPost("/", async (CreateMailingRequest request, IMailingService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttpResult())
            .WithValidation<CreateMailingRequest>()
            .WithName("AdminCreateMailing")
            .WithSummary("Запустить рассылку: письма уходят в фоне по одному")
            .Produces<MailingDto>();

        admin.MapGet("/{id:guid}", async (Guid id, IMailingService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttpResult())
            .WithName("AdminGetMailing")
            .Produces<MailingDetailsDto>();

        admin.MapPost("/{id:guid}/cancel", async (Guid id, IMailingService service, CancellationToken ct) =>
                (await service.CancelAsync(id, ct)).ToHttpResult())
            .WithName("AdminCancelMailing")
            .Produces<MailingDto>();

        // Ссылка «Отписаться» из письма: без входа, простая страница с ответом.
        api.MapGet("/mail/unsubscribe", async (Guid u, string t, IMailingService service, UnsubscribeLinks links, CancellationToken ct) =>
            {
                bool done = await service.UnsubscribeAsync(u, t, ct);
                string title = done ? "Вы отписались от рассылок" : "Ссылка не сработала";
                string text = done
                    ? "Больше не будем присылать новости и рассылки. Письма с кодами и важные сообщения об аккаунте будут приходить как раньше."
                    : "Возможно, ссылка скопирована не целиком. Откройте её из письма ещё раз.";
                string html = MailTemplate.Wrap(title, $"<p style=\"margin:0;font-size:16px;line-height:1.6\">{WebUtility.HtmlEncode(text)}</p>", links.SiteUrl);
                return Results.Content(html, "text/html; charset=utf-8", statusCode: done ? 200 : 400);
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }
}
