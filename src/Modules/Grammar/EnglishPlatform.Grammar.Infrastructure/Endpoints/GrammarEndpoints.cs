using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Grammar.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Grammar.Infrastructure.Endpoints;

internal static class GrammarEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        RouteGroupBuilder grammar = api.MapGroup("/grammar").WithTags("Grammar").RequireAuthorization();

        grammar.MapGet("/topics", async (GrammarService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListTopicsAsync(ct)))
            .WithName("ListGrammarTopics");

        grammar.MapGet("/topics/{slug}", async (string slug, GrammarService service, CancellationToken ct) =>
                (await service.GetTopicAsync(slug, ct)).ToHttpResult())
            .WithName("GetGrammarTopic")
            .Produces<GrammarTopicDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grammar.MapGet("/error-tags", async (GrammarService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListTagsAsync(ct)))
            .WithName("ListErrorTags");

        grammar.MapGet("/find-error", async (int? count, string? level, FindErrorService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RoundAsync(count ?? 10, level, ct)))
            .WithName("GetFindErrorRound")
            .WithSummary("Раунд «Найди ошибку»: задания под уровень пользователя (или выбранный level)");

        grammar.MapGet("/overview", async (GrammarPractice practice, CancellationToken ct) =>
                TypedResults.Ok(await practice.OverviewAsync(ct)))
            .WithName("GetGrammarOverview")
            .WithSummary("Темы с прогрессом пользователя и рекомендации, что потренировать");

        grammar.MapGet("/topics/{slug}/progress", async (string slug, GrammarPractice practice, CancellationToken ct) =>
                (await practice.TopicProgressAsync(slug, ct)).ToHttpResult())
            .WithName("GetGrammarTopicProgress")
            .Produces<GrammarTopicProgressDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grammar.MapGet("/topics/{slug}/practice", async (string slug, int? count, GrammarPractice practice, CancellationToken ct) =>
                (await practice.TopicAsync(slug, count, ct)).ToHttpResult())
            .WithName("GetGrammarTopicPractice")
            .Produces<GrammarPracticeDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grammar.MapGet("/practice/mix", async (int? count, GrammarPractice practice, CancellationToken ct) =>
                TypedResults.Ok(await practice.MixAsync(count, ct)))
            .WithName("GetGrammarMix")
            .WithSummary("Смешанная тренировка: темы на повторение, незакреплённые и рекомендованные вперемешку");

        grammar.MapPost("/practice/results", async (SubmitGrammarPracticeRequest request, GrammarPractice practice, CancellationToken ct) =>
                (await practice.SubmitAsync(request, ct)).ToHttpResult())
            .WithValidation<SubmitGrammarPracticeRequest>()
            .WithName("SubmitGrammarPractice")
            .Produces<IReadOnlyList<GrammarTopicProgressDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        RouteGroupBuilder admin = api.MapGroup("/admin").WithTags("Admin: grammar").RequireAuthorization(AppPolicies.Admin);

        admin.MapPost("/grammar-topics", async (SaveGrammarTopicRequest request, GrammarService service, CancellationToken ct) =>
                (await service.CreateTopicAsync(request, ct)).ToHttpResult())
            .WithValidation<SaveGrammarTopicRequest>()
            .WithName("AdminCreateGrammarTopic")
            .Produces<GrammarTopicDto>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapPut("/grammar-topics/{id:guid}", async (Guid id, SaveGrammarTopicRequest request, GrammarService service, CancellationToken ct) =>
                (await service.UpdateTopicAsync(id, request, ct)).ToHttpResult())
            .WithValidation<SaveGrammarTopicRequest>()
            .WithName("AdminUpdateGrammarTopic")
            .Produces<GrammarTopicDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapDelete("/grammar-topics/{id:guid}", async (Guid id, GrammarService service, CancellationToken ct) =>
                (await service.DeleteTopicAsync(id, ct)).ToHttpResult())
            .WithName("AdminDeleteGrammarTopic")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        admin.MapGet("/error-sentences", async (string? level, string? search, int? page, int? pageSize, FindErrorService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(level, search, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), ct)))
            .WithName("AdminListErrorSentences");

        admin.MapGet("/error-sentences/levels", async (FindErrorService service, CancellationToken ct) =>
                TypedResults.Ok(await service.LevelCountsAsync(ct)))
            .WithName("AdminErrorSentenceLevels");

        admin.MapGet("/error-sentences/categories", async (FindErrorService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CategoriesAsync(ct)))
            .WithName("AdminErrorSentenceCategories");

        admin.MapGet("/error-sentences/{id:guid}", async (Guid id, FindErrorService service, CancellationToken ct) =>
                (await service.GetAsync(id, ct)).ToHttpResult())
            .WithName("AdminGetErrorSentence")
            .Produces<ErrorSentenceDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        admin.MapPost("/error-sentences", async (SaveErrorSentenceRequest request, FindErrorService service, CancellationToken ct) =>
                (await service.CreateAsync(request, ct)).ToHttpResult())
            .WithValidation<SaveErrorSentenceRequest>()
            .WithName("AdminCreateErrorSentence")
            .Produces<ErrorSentenceDto>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapPut("/error-sentences/{id:guid}", async (Guid id, SaveErrorSentenceRequest request, FindErrorService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttpResult())
            .WithValidation<SaveErrorSentenceRequest>()
            .WithName("AdminUpdateErrorSentence")
            .Produces<ErrorSentenceDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapDelete("/error-sentences/{id:guid}", async (Guid id, FindErrorService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttpResult())
            .WithName("AdminDeleteErrorSentence")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        admin.MapPut("/error-tags/{code}", async (string code, UpdateErrorTagRequest request, GrammarService service, CancellationToken ct) =>
                (await service.UpdateTagAsync(code, request, ct)).ToHttpResult())
            .WithValidation<UpdateErrorTagRequest>()
            .WithName("AdminUpdateErrorTag")
            .Produces<ErrorTagDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
