using EnglishPlatform.BuildingBlocks.Events;

namespace EnglishPlatform.Grammar.Contracts;

/// <summary>Пользователь впервые усвоил тему грамматики (для ленты друзей).</summary>
public sealed record GrammarTopicMastered(Guid UserId, string Slug, string Title, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.CreateVersion7();
}
