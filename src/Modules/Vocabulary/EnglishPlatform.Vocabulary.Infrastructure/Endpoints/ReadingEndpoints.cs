using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Paging;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Vocabulary.Application.Plus;
using EnglishPlatform.Vocabulary.Application.Reading;
using EnglishPlatform.Vocabulary.Application.Subtitles;
using EnglishPlatform.Vocabulary.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnglishPlatform.Vocabulary.Infrastructure.Endpoints;

internal static class ReadingEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        RouteGroupBuilder reading = api.MapGroup("/reading").WithTags("Reading").RequireAuthorization();

        reading.MapGet("/texts", async (CefrLevel? level, int? page, int? pageSize, ReadingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(level, all: false, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), ct)))
            .WithName("ListReadingTexts");

        reading.MapGet("/texts/{id:guid}", async (Guid id, ReadingService service, CancellationToken ct) =>
                (await service.GetAsync(id, allowHidden: false, ct)).ToHttpResult())
            .WithName("GetReadingText")
            .Produces<ReadingTextDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        reading.MapPost("/texts/{id:guid}/read", async (Guid id, ReadingService service, CancellationToken ct) =>
                (await service.MarkReadAsync(id, ct)).ToHttpResult())
            .WithName("MarkReadingTextRead")
            .WithSummary("Отметить текст прочитанным (сохраняется; повторная отметка не меняет время)")
            .Produces<ReadingTextReadDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        RouteGroupBuilder own = api.MapGroup("/reading/my-texts").WithTags("Reading").RequireAuthorization();

        own.MapGet("/", async (ReadingService service, CancellationToken ct) => TypedResults.Ok(await service.ListOwnAsync(ct)))
            .WithName("ListOwnTexts")
            .WithSummary("Свои тексты пользователя (видны только ему)");

        own.MapPost("/", async (SaveOwnTextRequest request, ReadingService service, CancellationToken ct) =>
                (await service.CreateOwnAsync(request, ct)).ToHttpResult())
            .WithValidation<SaveOwnTextRequest>()
            .WithName("CreateOwnText")
            .WithSummary("Сохранить свой текст (без Plus — несколько в месяц; уровень оценивается сам)")
            .Produces<ReadingTextDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        own.MapPut("/{id:guid}", async (Guid id, SaveOwnTextRequest request, ReadingService service, CancellationToken ct) =>
                (await service.UpdateOwnAsync(id, request, ct)).ToHttpResult())
            .WithValidation<SaveOwnTextRequest>()
            .WithName("UpdateOwnText")
            .Produces<ReadingTextDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        own.MapDelete("/{id:guid}", async (Guid id, ReadingService service, CancellationToken ct) =>
                (await service.DeleteOwnAsync(id, ct)).ToHttpResult())
            .WithName("DeleteOwnText")
            .ProducesProblem(StatusCodes.Status404NotFound);

        reading.MapPost("/gloss", async (GlossRequest request, PhraseGloss service, CancellationToken ct) =>
                (await service.GlossAsync(request, ct)).ToHttpResult())
            .WithValidation<GlossRequest>()
            .WithName("GlossPhrase")
            .WithSummary("Plus: перевод выделенных слов, предложения или абзаца по словам из общей базы")
            .Produces<GlossDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        api.MapGet("/plus/limits", async (PlusQuota quota, CancellationToken ct) => TypedResults.Ok(await quota.LimitsAsync(ct)))
            .WithTags("Plus")
            .RequireAuthorization()
            .WithName("GetPlusLimits")
            .WithSummary("Бесплатные лимиты текущего пользователя в этом месяце (с Plus — без ограничений)");

        api.MapGet("/my-words/texts", async (ReadingService service, CancellationToken ct) => TypedResults.Ok(await service.MyWordTextsAsync(ct)))
            .WithTags("My words")
            .RequireAuthorization()
            .WithName("ListMyWordTexts")
            .WithSummary("Тексты слов личного словаря — подчеркнуть знакомые при чтении");

        api.MapGet("/practice/words", async (int? count, ReadingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.PracticeWordsAsync(count ?? 20, ct)))
            .WithTags("Practice")
            .RequireAuthorization()
            .WithName("GetPracticeWords")
            .WithSummary("Случайные слова личного словаря для игр (расписание повторений не меняется)");

        api.MapGet("/practice/senses", async (int? count, EnglishPlatform.Vocabulary.Application.Senses.SenseService service, CancellationToken ct) =>
                (await service.RoundsAsync(count ?? 10, ct)).ToHttpResult())
            .WithTags("Practice")
            .RequireAuthorization()
            .WithName("GetSensePractice")
            .WithSummary("Многозначные слова: раунды «что значит слово здесь» и «в каком предложении это значение»")
            .Produces<IReadOnlyList<EnglishPlatform.Vocabulary.Application.Senses.SenseRoundDto>>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        RouteGroupBuilder subtitles = api.MapGroup("/practice/subtitles").WithTags("Practice").RequireAuthorization();

        subtitles.MapPost("/analyze", async (AnalyzeSubtitlesRequest request, SubtitleService service, CancellationToken ct) =>
                (await service.AnalyzeAsync(request, ct)).ToHttpResult())
            .WithValidation<AnalyzeSubtitlesRequest>()
            .WithName("AnalyzeSubtitles")
            .WithSummary("Разобрать субтитры: доля знакомых слов и какие слова выучить, чтобы понимать 90–95%")
            .Produces<SubtitleAnalysisDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        subtitles.MapPost("/words", async (AddSubtitleWordsRequest request, SubtitleService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AddAsync(request, ct)))
            .WithValidation<AddSubtitleWordsRequest>()
            .WithName("AddSubtitleWords")
            .WithSummary("Добавить слова из субтитров в личный словарь (до 20 за раз; реплика — в заметке)");

        RouteGroupBuilder admin = api.MapGroup("/admin/reading-texts").WithTags("Admin: reading").RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/", async (CefrLevel? level, int? page, int? pageSize, ReadingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(level, all: true, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), ct)))
            .WithName("AdminListReadingTexts");

        admin.MapGet("/{id:guid}", async (Guid id, ReadingService service, CancellationToken ct) =>
                (await service.GetAsync(id, allowHidden: true, ct)).ToHttpResult())
            .WithName("AdminGetReadingText")
            .Produces<ReadingTextDto>();

        admin.MapPost("/", async (SaveReadingTextRequest request, ReadingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CreateAsync(request, ct)))
            .WithValidation<SaveReadingTextRequest>()
            .WithName("AdminCreateReadingText");

        admin.MapPut("/{id:guid}", async (Guid id, SaveReadingTextRequest request, ReadingService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttpResult())
            .WithValidation<SaveReadingTextRequest>()
            .WithName("AdminUpdateReadingText")
            .Produces<ReadingTextDto>();

        admin.MapDelete("/{id:guid}", async (Guid id, ReadingService service, CancellationToken ct) =>
                (await service.DeleteAsync(id, ct)).ToHttpResult())
            .WithName("AdminDeleteReadingText");
    }
}
