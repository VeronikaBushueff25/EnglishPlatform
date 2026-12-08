using EnglishPlatform.BuildingBlocks.Events;

namespace EnglishPlatform.Pets.Contracts;

/// <summary>
/// Питомец пользователя глазами друзей: внешность, настроение, уровень, серия и открытые вещи комнаты.
/// Строки (вид, настроение, стадия) — чтобы контракт не зависел от домена.
/// </summary>
public sealed record PetSummary(
    Guid UserId,
    string Name,
    string Species,
    string Palette,
    string? Accessory,
    string Mood,
    string Stage,
    int Level,
    int Streak,
    bool StudiedToday,
    int WordsAdded,
    int LessonsCompleted,
    IReadOnlyList<string> Decor);

/// <summary>Питомцы других пользователей (для друзей) и угощение от друга.</summary>
public interface IPetDirectory
{
    /// <summary>Питомцы указанных пользователей; у кого питомца нет — того нет в словаре.</summary>
    Task<IReadOnlyDictionary<Guid, PetSummary>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Друг угостил питомца: +1 угощение в запас. null — питомца нет; иначе имя питомца.</summary>
    Task<string?> GiveTreatAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// Достижение питомца для ленты друзей. Kind: Level — новый уровень, Streak — серия дней (7, 30, 100…),
/// Words — слов в словаре (100, 500…).
/// </summary>
public sealed record PetMilestone(Guid UserId, string Kind, int Value, string PetName, string Species, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
}
