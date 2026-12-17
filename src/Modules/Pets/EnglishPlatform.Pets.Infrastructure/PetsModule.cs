using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Infrastructure.Modules;
using EnglishPlatform.BuildingBlocks.Infrastructure.Persistence;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.LearningSessions.Contracts;
using EnglishPlatform.Pets.Application;
using EnglishPlatform.Pets.Contracts;
using EnglishPlatform.Pets.Domain;
using EnglishPlatform.Vocabulary.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishPlatform.Pets.Infrastructure;

/// <summary>Модуль Pets. Питомец пользователя: кормится занятиями, растёт, грустит без них.</summary>
public sealed class PetsModule : IModule
{
    public string Name => "Pets";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<PetsDb>(configuration, PetsDb.SchemaName);
        services.AddScoped<IPetsDb>(sp => sp.GetRequiredService<PetsDb>());
        services.AddScoped<PetDays>();
        services.AddScoped<PetService>();
        services.AddScoped<IPetDirectory, PetDirectory>();
        services.AddSingleton<PetCatalogCache>();
        services.AddScoped<PetCatalogs>();
        services.AddScoped<PetStats>();
        services.AddScoped<IIntegrationEventHandler<SessionFinished>, FeedPetOnSessionFinished>();
        services.AddScoped<IIntegrationEventHandler<UserWordAdded>, CountWordForPet>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        RouteGroupBuilder pet = api.MapGroup("/pet").WithTags("Pet").RequireAuthorization();

        pet.MapGet("/", async (PetService service, CancellationToken ct) =>
                TypedResults.Ok(new MyPetResponse(await service.GetAsync(ct))))
            .WithName("GetMyPet")
            .WithSummary("Питомец текущего пользователя (pet = null, если ещё не заведён)");

        pet.MapPost("/", async (AdoptPetRequest request, PetService service, CancellationToken ct) =>
                (await service.AdoptAsync(request, ct)).ToHttpResult())
            .WithValidation<AdoptPetRequest>()
            .WithName("AdoptPet")
            .Produces<PetDto>();

        pet.MapPut("/", async (UpdatePetRequest request, PetService service, CancellationToken ct) =>
                (await service.UpdateAsync(request, ct)).ToHttpResult())
            .WithValidation<UpdatePetRequest>()
            .WithName("UpdatePet")
            .Produces<PetDto>();

        pet.MapPut("/species", async (ChangePetSpeciesRequest request, PetService service, CancellationToken ct) =>
                (await service.ChangeSpeciesAsync(request, ct)).ToHttpResult())
            .WithValidation<ChangePetSpeciesRequest>()
            .WithName("ChangePetSpecies")
            .WithSummary("Сменить зверька: уровень, угощения, достижения и комната остаются")
            .Produces<PetDto>();

        pet.MapGet("/catalog", async (PetCatalogs catalogs, CancellationToken ct) => TypedResults.Ok(await catalogs.GetDtoAsync(ct)))
            .WithName("GetPetCatalog")
            .WithSummary("Окрасы, аксессуары и вещи комнаты с правками администратора");

        pet.MapPost("/feed", async (PetService service, CancellationToken ct) => (await service.FeedAsync(ct)).ToHttpResult())
            .WithName("FeedPet")
            .Produces<PetDto>();

        pet.MapPost("/pat", async (PetService service, CancellationToken ct) => (await service.PatAsync(ct)).ToHttpResult())
            .WithName("PatPet")
            .Produces<PetDto>();

        pet.MapPost("/activity", async (PetActivityRequest request, PetService service, CancellationToken ct) => (await service.RecordAsync(request, ct)).ToHttpResult())
            .WithName("RecordPetActivity")
            .WithSummary("Сыграл в игру или дочитал текст — засчитать в просьбы питомца и достижения")
            .Produces<PetProgressDto>();

        pet.MapPost("/quiz", async (PetQuizAnswerRequest request, PetService service, CancellationToken ct) => (await service.AnswerQuizAsync(request, ct)).ToHttpResult())
            .WithName("AnswerPetQuiz")
            .WithSummary("Ответ на вопрос питомца о слове")
            .Produces<PetProgressDto>();

        pet.MapPost("/events/{key}/seen", async (string key, SeePetEventRequest request, PetService service, CancellationToken ct) =>
                (await service.SeeEventAsync(key, request, ct)).ToHttpResult())
            .WithName("SeePetEvent")
            .WithSummary("Поздравление с праздничным событием показано; wear — сразу надеть подарок")
            .Produces<PetDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        RouteGroupBuilder admin = api.MapGroup("/admin/pets").WithTags("Admin: pets").RequireAuthorization(AppPolicies.Admin);

        admin.MapGet("/catalog", async (PetCatalogs catalogs, CancellationToken ct) => TypedResults.Ok(await catalogs.GetDtoAsync(ct)))
            .WithName("AdminGetPetCatalog");

        admin.MapPut("/catalog", async (PetCatalogDto request, PetCatalogs catalogs, CancellationToken ct) =>
                (await catalogs.SaveAsync(request, ct)).ToHttpResult())
            .WithName("AdminSavePetCatalog")
            .WithSummary("Сохранить окрасы, аксессуары и пороги достижений")
            .Produces<PetCatalogDto>();

        admin.MapDelete("/catalog", async (PetCatalogs catalogs, CancellationToken ct) => TypedResults.Ok(await catalogs.ResetAsync(ct)))
            .WithName("AdminResetPetCatalog")
            .WithSummary("Вернуть каталог по умолчанию");

        admin.MapGet("/stats", async (PetStats stats, CancellationToken ct) => TypedResults.Ok(await stats.GetAsync(ct)))
            .WithName("AdminGetPetStats");
    }
}

public sealed record MyPetResponse(PetDto? Pet);

public sealed class PetsDb(DbContextOptions<PetsDb> options, IEventBus? eventBus = null) : ModuleDbContext(options), IPetsDb
{
    public const string SchemaName = "pets";

    private static readonly int[] StreakMilestones = [7, 14, 30, 50, 100, 150, 200, 365, 500, 1000];
    private static readonly int[] WordMilestones = [50, 100, 250, 500, 1000, 2000, 3000, 5000, 10000];

    public override string Schema => SchemaName;

    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<PetCatalogRecord> Catalog => Set<PetCatalogRecord>();

    /// <summary>
    /// После сохранения сообщаем о достижениях питомца (новый уровень, серия, слова) — для ленты друзей.
    /// Сравниваем то, что было в базе, с тем, что сохраняем, поэтому неважно, какое дело привело к достижению.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        List<PetMilestone> milestones = eventBus is null ? [] : Milestones();
        int saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        foreach (PetMilestone milestone in milestones)
        {
            await eventBus!.PublishAsync(milestone, cancellationToken);
        }

        return saved;
    }

    private List<PetMilestone> Milestones()
    {
        var list = new List<PetMilestone>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<Pet>().Where(e => e.State == EntityState.Modified))
        {
            Pet pet = entry.Entity;
            string species = pet.Species.ToString().ToLowerInvariant();
            int levelBefore = Pet.LevelAt(entry.Property(p => p.Xp).OriginalValue);
            if (pet.Level > levelBefore)
            {
                list.Add(new PetMilestone(pet.Id, "Level", pet.Level, pet.Name, species, now));
            }

            int streakBefore = entry.Property(p => p.StudyStreak).OriginalValue;
            if (pet.StudyStreak != streakBefore && StreakMilestones.Contains(pet.StudyStreak))
            {
                list.Add(new PetMilestone(pet.Id, "Streak", pet.StudyStreak, pet.Name, species, now));
            }

            int wordsBefore = entry.Property(p => p.WordsAdded).OriginalValue;
            int? words = WordMilestones.Where(m => wordsBefore < m && pet.WordsAdded >= m).Select(m => (int?)m).LastOrDefault();
            if (words is { } reached)
            {
                list.Add(new PetMilestone(pet.Id, "Words", reached, pet.Name, species, now));
            }
        }

        return list;
    }
}

internal sealed class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> pet)
    {
        pet.ToTable("pets");
        pet.HasKey(p => p.Id);
        pet.Property(p => p.Id).HasColumnName("user_id").ValueGeneratedNever();
        pet.Property(p => p.Species).HasConversion<string>().HasMaxLength(16);
        pet.Property(p => p.Palette).HasMaxLength(Pet.MaxPaletteLength);
        pet.Property(p => p.Name).HasMaxLength(Pet.MaxNameLength);
        pet.Property(p => p.Accessory).HasMaxLength(16);
        pet.Property(p => p.SeenEvent).HasMaxLength(PetEvents.MaxKeyLength);
        pet.OwnsMany(p => p.Quests, q =>
        {
            q.ToJson();
            q.Property(x => x.Kind).HasConversion<string>();
        });
        pet.Navigation(p => p.Quests).HasField("_quests").UsePropertyAccessMode(PropertyAccessMode.Field);
        pet.Ignore(p => p.Level);
        pet.Ignore(p => p.Stage);
        pet.Ignore(p => p.UnlockedAccessories);
    }
}

internal sealed class PetCatalogConfiguration : IEntityTypeConfiguration<PetCatalogRecord>
{
    public void Configure(EntityTypeBuilder<PetCatalogRecord> catalog)
    {
        catalog.ToTable("catalog");
        catalog.HasKey(c => c.Id);
        catalog.Property(c => c.Id).ValueGeneratedNever();
        catalog.Property(c => c.Json).HasColumnType("jsonb");
    }
}
