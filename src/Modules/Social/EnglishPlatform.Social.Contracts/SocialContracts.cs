using EnglishPlatform.BuildingBlocks.Events;

namespace EnglishPlatform.Social.Contracts;

/// <summary>Награда за приглашение: медальон дружбы для питомца.</summary>
public interface IInviteRewards
{
    /// <summary>true — пользователь пришёл по приглашению друга или по его приглашению кто-то пришёл.</summary>
    Task<bool> HasRewardAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// Друг напомнил о занятии: модуль с почтой отправляет письмо (если пользователь не отписался от писем).
/// </summary>
public sealed record FriendNudged(Guid UserId, string FromName, string? PetName, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
}
