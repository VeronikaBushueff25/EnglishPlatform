using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.LearningSessions.Contracts;
using EnglishPlatform.Pets.Contracts;
using EnglishPlatform.Pets.Domain;
using EnglishPlatform.Social.Contracts;
using EnglishPlatform.Users.Contracts;
using EnglishPlatform.Vocabulary.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Pets.Application;

public interface IPetsDb
{
    DbSet<Pet> Pets { get; }

    DbSet<PetCatalogRecord> Catalog { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed record PetQuestDto(string Kind, int Target, int Progress, int Treats, int Xp, bool Done);

public sealed record PetDecorDto(string Key, string Counter, int Target, int Progress, bool Unlocked, string Label = "");

public sealed record PetDto(
    string Species,
    string Palette,
    string Name,
    string? Accessory,
    string Mood,
    string Stage,
    int Satiety,
    int Affection,
    int Treats,
    int Level,
    int Xp,
    int LevelXp,
    int NextLevelXp,
    double DaysSinceStudy,
    bool StudiedToday,
    int Streak,
    int BestStreak,
    int PatsLeft,
    int LessonsCompleted,
    int TreatsEaten,
    int WordsAdded,
    int TextsRead,
    int QuizCorrect,
    int GamesPlayed,
    int QuestsCompleted,
    IReadOnlyList<PetQuestDto> Quests,
    IReadOnlyList<PetDecorDto> Decor,
    IReadOnlyList<string> Accessories,
    DateTimeOffset CreatedAt,
    PetEventDto? Event = null);

/// <summary>
/// Идущее праздничное событие, поздравление с которым хозяин ещё не видел: показать один раз и предложить надеть подарок.
/// Gifted — подарок есть у этого питомца.
/// </summary>
public sealed record PetEventDto(string Key, string Title, string Accessory, string AccessoryLabel, DateTimeOffset End, bool Gifted);

/// <summary>Поздравление с событием показано; Wear — сразу надеть подарок.</summary>
public sealed record SeePetEventRequest(bool Wear);

/// <summary>Ответ на учебное дело: питомец и просьбы, которые только что выполнены (для поздравления).</summary>
public sealed record PetProgressDto(PetDto Pet, IReadOnlyList<PetQuestDto> Completed);

public sealed record AdoptPetRequest(
    PetSpecies Species,
    [property: Required(ErrorMessage = "Выберите окрас")]
    [property: MaxLength(Pet.MaxPaletteLength)]
    string Palette,
    [property: Required(ErrorMessage = "Придумайте имя")]
    [property: MaxLength(Pet.MaxNameLength, ErrorMessage = "Имя не длиннее 24 символов")]
    string Name);

public sealed record UpdatePetRequest(
    [property: Required(ErrorMessage = "Выберите окрас")]
    [property: MaxLength(Pet.MaxPaletteLength)]
    string Palette,
    [property: Required(ErrorMessage = "Придумайте имя")]
    [property: MaxLength(Pet.MaxNameLength, ErrorMessage = "Имя не длиннее 24 символов")]
    string Name,
    [property: MaxLength(16)]
    string? Accessory);

/// <summary>Сменить зверька: уровень, угощения, достижения и комната остаются.</summary>
public sealed record ChangePetSpeciesRequest(
    PetSpecies Species,
    [property: Required(ErrorMessage = "Выберите окрас")]
    [property: MaxLength(Pet.MaxPaletteLength)]
    string Palette);

/// <summary>Сделанное в приложении дело, о котором сообщает клиент: игра, прочитанный текст.</summary>
public sealed record PetActivityRequest(PetActivity Activity);

public sealed record PetQuizAnswerRequest(bool Correct);

public static class PetErrors
{
    public static readonly Error NotFound = Error.NotFound("pet.not_found", "Питомца ещё нет");
    public static readonly Error AlreadyAdopted = Error.Conflict("pet.already_adopted", "Питомец уже есть");
    public static readonly Error UnknownPalette = Error.Validation("pet.unknown_palette", "Такого окраса нет");
    public static readonly Error EmptyName = Error.Validation("pet.empty_name", "Придумайте имя");
    public static readonly Error PlusPalette = Error.Forbidden("plus.required", "Этот окрас — для подписчиков Plus");

    public static readonly Error LockedAccessory = Error.Validation("pet.locked_accessory", "Этот аксессуар откроется на следующих уровнях");
    public static readonly Error NoTreats = Error.Conflict("pet.no_treats", "Угощения закончились — пройдите занятие, чтобы заработать ещё");
    public static readonly Error Full = Error.Conflict("pet.full", "Питомец сыт — покормите попозже");
    public static readonly Error Away = Error.Conflict("pet.away", "Питомец ушёл гулять — вернётся, когда вы позанимаетесь");
    public static readonly Error NoEvent = Error.NotFound("pet.no_event", "Этот праздник уже закончился");
    public static readonly Error ServerActivity = Error.Validation("pet.server_activity", "Это дело засчитывается само");
}

/// <summary>День пользователя по его часовому поясу: от него зависят просьбы и серия занятий.</summary>
public sealed class PetDays(IUserLearningSettings settings, IInviteRewards invites, TimeProvider time)
{
    public async Task<DateOnly> TodayAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        (await UserDayAsync(userId, now, cancellationToken)).Today;

    /// <summary>День пользователя и особые аксессуары: сердечко за поддержку, медальон за приглашение друга.</summary>
    public async Task<(DateOnly Today, PetPerks Perks)> UserDayAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        UserLearningSettings s = await settings.GetAsync(userId, cancellationToken);
        TimeZoneInfo zone = TimeZoneInfo.TryFindSystemTimeZoneById(s.TimeZone, out TimeZoneInfo? found) ? found : TimeZoneInfo.Utc;
        PetPerks perks = (s.Supporter ? PetPerks.Supporter : PetPerks.None)
            | (s.Plus ? PetPerks.Plus : PetPerks.None)
            | (await invites.HasRewardAsync(userId, cancellationToken) ? PetPerks.Friend : PetPerks.None);
        return (DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime), perks);
    }

    public DateTimeOffset Now => time.GetUtcNow();
}

/// <summary>Питомец текущего пользователя: завести, покормить, погладить, ответить на его вопросы, отчитаться о деле.</summary>
public sealed class PetService(IPetsDb db, ICurrentUser currentUser, IEventBus eventBus, PetDays days, PetCatalogs catalogs)
{
    public async Task<PetDto?> GetAsync(CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return null;
        }

        DateTimeOffset now = days.Now;
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(pet.Id, now, cancellationToken);
        DateOnly before = pet.QuestDay;
        pet.EnsureQuests(today);
        if (pet.QuestDay != before)
        {
            await db.SaveChangesAsync(cancellationToken); // новые просьбы на новый день
        }

        return ToDto(pet, now, today, await catalogs.GetAsync(cancellationToken), supporter);
    }

    public async Task<Result<PetDto>> AdoptAsync(AdoptPetRequest request, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        if (await db.Pets.AnyAsync(p => p.Id == userId, cancellationToken))
        {
            return PetErrors.AlreadyAdopted;
        }

        PetCatalog catalog = await catalogs.GetAsync(cancellationToken);
        if (!catalog.IsKnownPalette(request.Species, request.Palette))
        {
            return PetErrors.UnknownPalette;
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return PetErrors.EmptyName;
        }

        DateTimeOffset now = days.Now;
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(userId, now, cancellationToken);
        if (!Pet.CanUsePalette(request.Species, request.Palette, catalog, supporter))
        {
            return PetErrors.PlusPalette;
        }

        Pet pet = Pet.Adopt(userId, request.Species, request.Palette, request.Name, now);
        pet.EnsureQuests(today);
        db.Pets.Add(pet);
        await db.SaveChangesAsync(cancellationToken);
        await eventBus.PublishAsync(new PetAdopted(userId, request.Species.ToString(), now), cancellationToken);
        return ToDto(pet, now, today, catalog, supporter);
    }

    public async Task<Result<PetDto>> UpdateAsync(UpdatePetRequest request, CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return PetErrors.EmptyName;
        }

        PetCatalog catalog = await catalogs.GetAsync(cancellationToken);
        DateTimeOffset now = days.Now;
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(pet.Id, now, cancellationToken);
        if (!pet.Restyle(request.Palette, catalog, supporter))
        {
            return Pet.CanUsePalette(pet.Species, request.Palette, catalog, supporter) ? PetErrors.UnknownPalette : PetErrors.PlusPalette;
        }

        if (!pet.Wear(string.IsNullOrWhiteSpace(request.Accessory) ? null : request.Accessory, supporter, catalog, now))
        {
            return PetErrors.LockedAccessory;
        }

        pet.Rename(request.Name);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(pet, now, today, catalog, supporter);
    }

    public async Task<Result<PetDto>> ChangeSpeciesAsync(ChangePetSpeciesRequest request, CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        PetCatalog catalog = await catalogs.GetAsync(cancellationToken);
        (_, PetPerks perks) = await days.UserDayAsync(pet.Id, days.Now, cancellationToken);
        if (!pet.ChangeSpecies(request.Species, request.Palette, catalog, perks))
        {
            return Pet.CanUsePalette(request.Species, request.Palette, catalog, perks) ? PetErrors.UnknownPalette : PetErrors.PlusPalette;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await DtoAsync(pet, days.Now, cancellationToken);
    }

    public async Task<Result<PetDto>> FeedAsync(CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        DateTimeOffset now = days.Now;
        PetActionResult result = pet.Feed(now);
        await db.SaveChangesAsync(cancellationToken);
        return result switch
        {
            PetActionResult.NoTreats => PetErrors.NoTreats,
            PetActionResult.Full => PetErrors.Full,
            PetActionResult.Away => PetErrors.Away,
            _ => await DtoAsync(pet, now, cancellationToken),
        };
    }

    /// <summary>Погладить: если на сегодня ласка уже набрана, питомец всё равно рад — просто без прибавки.</summary>
    public async Task<Result<PetDto>> PatAsync(CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        DateTimeOffset now = days.Now;
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(pet.Id, now, cancellationToken);
        PetActionResult result = pet.Pat(today, now);
        await db.SaveChangesAsync(cancellationToken);
        return result == PetActionResult.Away ? PetErrors.Away : ToDto(pet, now, today, await catalogs.GetAsync(cancellationToken), supporter);
    }

    /// <summary>Клиент сообщает о сделанном: сыграл в игру, дочитал текст. Занятия и новые слова засчитываются сами.</summary>
    public async Task<Result<PetProgressDto>> RecordAsync(PetActivityRequest request, CancellationToken cancellationToken)
    {
        if (request.Activity is not (PetActivity.Match or PetActivity.Blitz or PetActivity.Scramble or PetActivity.Listen or PetActivity.Spell or PetActivity.FindError or PetActivity.Senses or PetActivity.Reading or PetActivity.Grammar))
        {
            return PetErrors.ServerActivity;
        }

        return await ProgressAsync((pet, today, now) => pet.Record(request.Activity, 1, today, now), cancellationToken);
    }

    public Task<Result<PetProgressDto>> AnswerQuizAsync(PetQuizAnswerRequest request, CancellationToken cancellationToken) =>
        ProgressAsync((pet, today, now) => pet.AnswerQuiz(request.Correct, today, now), cancellationToken);

    private async Task<Result<PetProgressDto>> ProgressAsync(Func<Pet, DateOnly, DateTimeOffset, IReadOnlyList<PetQuest>> action, CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        DateTimeOffset now = days.Now;
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(pet.Id, now, cancellationToken);
        IReadOnlyList<PetQuest> completed = action(pet, today, now);
        await db.SaveChangesAsync(cancellationToken);
        return new PetProgressDto(ToDto(pet, now, today, await catalogs.GetAsync(cancellationToken), supporter), completed.Select(ToDto).ToList());
    }

    /// <summary>Хозяин увидел поздравление с праздничным событием (и, может быть, сразу надел подарок).</summary>
    public async Task<Result<PetDto>> SeeEventAsync(string key, SeePetEventRequest request, CancellationToken cancellationToken)
    {
        Pet? pet = await FindAsync(cancellationToken);
        if (pet is null)
        {
            return PetErrors.NotFound;
        }

        DateTimeOffset now = days.Now;
        if (!pet.SeeEvent(key, request.Wear, now))
        {
            return PetErrors.NoEvent;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await DtoAsync(pet, now, cancellationToken);
    }

    private async Task<PetDto> DtoAsync(Pet pet, DateTimeOffset now, CancellationToken cancellationToken)
    {
        (DateOnly today, PetPerks supporter) = await days.UserDayAsync(pet.Id, now, cancellationToken);
        return ToDto(pet, now, today, await catalogs.GetAsync(cancellationToken), supporter);
    }

    private Task<Pet?> FindAsync(CancellationToken cancellationToken) =>
        db.Pets.SingleOrDefaultAsync(p => p.Id == currentUser.UserId, cancellationToken);

    public static PetQuestDto ToDto(PetQuest q) => new(q.Kind.ToString(), q.Target, q.Progress, q.Treats, q.Xp, q.Done);

    public static PetDto ToDto(Pet pet, DateTimeOffset now, DateOnly today, PetCatalog catalog, PetPerks supporter = PetPerks.None)
    {
        int level = pet.Level;
        return new PetDto(
            pet.Species.ToString(),
            pet.PaletteFor(supporter, catalog),
            pet.Name,
            // Вещь Plus после окончания подписки не видна, но остаётся «надетой» — продлил Plus, и она снова на питомце.
            pet.Accessory is { } worn && Pet.PlusAccessories.Contains(worn) && !supporter.HasFlag(PetPerks.Plus) ? null : pet.Accessory,
            pet.MoodAt(now).ToString(),
            pet.Stage.ToString(),
            (int)Math.Round(pet.SatietyAt(now)),
            (int)Math.Round(pet.AffectionAt(now)),
            pet.Treats,
            level,
            pet.Xp,
            Pet.XpForLevel(level),
            Pet.XpForLevel(level + 1),
            Math.Round(pet.DaysSinceStudy(now), 2),
            pet.LastStudyDay == today,
            pet.StreakOn(today),
            pet.BestStreak,
            pet.PatsLeft(today),
            pet.LessonsCompleted,
            pet.TreatsEaten,
            pet.WordsAdded,
            pet.TextsRead,
            pet.QuizCorrect,
            pet.GamesPlayed,
            pet.QuestsCompleted,
            pet.QuestDay == today ? pet.Quests.Select(ToDto).ToList() : [],
            catalog.EnabledDecor.Select(d =>
            {
                int progress = pet.CounterValue(d.Counter);
                return new PetDecorDto(d.Key, d.Counter.ToString(), d.Target, Math.Min(progress, d.Target), progress >= d.Target, d.Label);
            }).ToList(),
            pet.AccessoriesFor(supporter, catalog, now),
            pet.CreatedAt,
            PetEvents.Unseen(pet.SeenEvent, now) is { } e
                ? new PetEventDto(e.Key, e.Title, e.Accessory, e.AccessoryLabel, e.End, e.Gifted(pet.CreatedAt, now))
                : null);
    }
}

/// <summary>Закончено занятие — угощения, ласка, опыт, серия дней, просьба «пройди занятие»; питомец возвращается с прогулки.</summary>
public sealed class FeedPetOnSessionFinished(IPetsDb db, PetDays days) : IIntegrationEventHandler<SessionFinished>
{
    public async Task HandleAsync(SessionFinished integrationEvent, CancellationToken cancellationToken)
    {
        Pet? pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == integrationEvent.UserId, cancellationToken);
        if (pet is null)
        {
            return;
        }

        DateOnly today = await days.TodayAsync(pet.Id, integrationEvent.OccurredAt, cancellationToken);
        pet.OnLessonFinished(integrationEvent.Answered, integrationEvent.Correct, integrationEvent.Kind == "Mistakes", today, integrationEvent.OccurredAt);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Пользователь сам добавил слово — это идёт в просьбу «добавь новые слова» и в достижение «книжная полка».</summary>
public sealed class CountWordForPet(IPetsDb db, PetDays days) : IIntegrationEventHandler<UserWordAdded>
{
    public async Task HandleAsync(UserWordAdded integrationEvent, CancellationToken cancellationToken)
    {
        if (!integrationEvent.ByUser)
        {
            return;
        }

        Pet? pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == integrationEvent.UserId, cancellationToken);
        if (pet is null)
        {
            return;
        }

        DateOnly today = await days.TodayAsync(pet.Id, integrationEvent.OccurredAt, cancellationToken);
        pet.Record(PetActivity.AddWords, 1, today, integrationEvent.OccurredAt);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Питомцы для модуля друзей: как выглядит питомец друга, и угощение от друга.</summary>
public sealed class PetDirectory(IPetsDb db, PetDays days, PetCatalogs catalogs) : IPetDirectory
{
    public async Task<IReadOnlyDictionary<Guid, PetSummary>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, PetSummary>();
        }

        List<Pet> pets = await db.Pets.AsNoTracking().Where(p => userIds.Contains(p.Id)).ToListAsync(cancellationToken);
        PetCatalog catalog = await catalogs.GetAsync(cancellationToken);
        DateTimeOffset now = days.Now;
        var result = new Dictionary<Guid, PetSummary>();
        foreach (Pet pet in pets)
        {
            (DateOnly today, PetPerks perks) = await days.UserDayAsync(pet.Id, now, cancellationToken);
            PetDto dto = PetService.ToDto(pet, now, today, catalog, perks);
            result[pet.Id] = new PetSummary(
                pet.Id,
                dto.Name,
                dto.Species,
                dto.Palette,
                dto.Accessory,
                dto.Mood,
                dto.Stage,
                dto.Level,
                dto.Streak,
                dto.StudiedToday,
                dto.WordsAdded,
                dto.LessonsCompleted,
                dto.Decor.Where(d => d.Unlocked).Select(d => d.Key).ToList());
        }

        return result;
    }

    public async Task<string?> GiveTreatAsync(Guid userId, CancellationToken cancellationToken)
    {
        Pet? pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == userId, cancellationToken);
        if (pet is null)
        {
            return null;
        }

        pet.ReceiveTreat(days.Now);
        await db.SaveChangesAsync(cancellationToken);
        return pet.Name;
    }
}
