using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Topics;
using EnglishPlatform.Vocabulary.Infrastructure.Dictionary;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Vocabulary.Infrastructure.Endpoints;

internal static class DictionaryEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/dictionary/lookup", async (string text, DictionaryLookup lookup, CancellationToken ct) =>
                await lookup.LookupAsync(text, ct) is { } result ? Results.Ok(result) : Results.NotFound())
            .WithTags("Dictionary")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Dictionary)
            .WithName("LookupWord")
            .WithSummary("Слово по тексту: из общей базы, а если его там нет — из внешнего словаря (и в базу)")
            .Produces<LookupResultDto>()
            .Produces(StatusCodes.Status404NotFound);

        RouteGroupBuilder topics = api.MapGroup("/topics").WithTags("Vocabulary").RequireAuthorization();

        topics.MapGet("/", async (string? search, TopicWords service, CancellationToken ct) =>
                TypedResults.Ok(await service.SuggestAsync(search, ct)))
            .WithName("SuggestTopics")
            .WithSummary("Темы для подсказки: каталог тем и уже созданные, с числом слов в общей базе");

        topics.MapPost("/load", async (LoadTopicRequest request, TopicWords service, CancellationToken ct) =>
                (await service.LoadAsync(request, ct)).ToHttpResult())
            .WithValidation<LoadTopicRequest>()
            .RequireRateLimiting(RateLimitPolicies.Dictionary)
            .WithName("LoadTopicWords")
            .WithSummary("Подгрузить порцию слов темы из словаря в общую базу (тема создаётся при первой подгрузке)")
            .Produces<TopicLoadResultDto>();

        RouteGroupBuilder suggestions = api.MapGroup("/my-words/suggestions").WithTags("My words").RequireAuthorization();

        suggestions.MapGet("/", async (int? offset, int? limit, WordSuggestions service, CancellationToken ct) =>
                TypedResults.Ok(await service.SuggestAsync(offset ?? 0, limit ?? 15, ct)))
            .RequireRateLimiting(RateLimitPolicies.Dictionary)
            .WithName("SuggestMyWords")
            .WithSummary("Что улучшить в личном словаре: уровень, транскрипция, тип, начальная форма (порциями)");

        suggestions.MapPost("/apply", async (ApplySuggestionsRequest request, WordSuggestions service, CancellationToken ct) =>
                TypedResults.Ok(await service.ApplyAsync(request, ct)))
            .WithValidation<ApplySuggestionsRequest>()
            .WithName("ApplyMyWordSuggestions");

        RouteGroupBuilder admin = api.MapGroup("/admin/dictionary").WithTags("Admin: vocabulary").RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/import", async (CoreVocabularyImport import, CancellationToken ct) =>
                TypedResults.Ok(import.Status with { BaseSize = await import.BaseSizeAsync(ct) }))
            .WithName("GetCoreImport");

        admin.MapPost("/import", (StartCoreImportRequest request, CoreVocabularyImport import) =>
                import.Start(request) ? Results.Accepted() : Results.Conflict())
            .WithValidation<StartCoreImportRequest>()
            .WithName("StartCoreImport")
            .WithSummary("Пополнить общую базу в фоне: слова CEFR, фразовые глаголы, идиомы, фразы или слова темы")
            .Produces(StatusCodes.Status202Accepted)
            .Produces(StatusCodes.Status409Conflict);

        admin.MapDelete("/import", (CoreVocabularyImport import) =>
            {
                import.Cancel();
                return Results.NoContent();
            })
            .WithName("CancelCoreImport");
    }
}
