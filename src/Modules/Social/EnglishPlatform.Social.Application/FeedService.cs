using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Grammar.Contracts;
using EnglishPlatform.Identity.Contracts;
using EnglishPlatform.Pets.Contracts;
using EnglishPlatform.Social.Contracts;
using EnglishPlatform.Social.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Social.Application;

/// <summary>Лента друзей (достижения и реакции) и уведомления.</summary>
public sealed class FeedService(ISocialDb db, ICurrentUser currentUser, TimeProvider time)
{
    public const int FeedLimit = 60;
    public static readonly TimeSpan FeedAge = TimeSpan.FromDays(30);

    private Guid Me => currentUser.UserId;

    /// <summary>Моя лента: мои события и события друзей, которые показывают свою активность.</summary>
    public async Task<IReadOnlyList<FeedItemDto>> FeedAsync(CancellationToken cancellationToken)
    {
        List<Guid> friends = await db.Friendships.AsNoTracking().Where(f => f.UserId == Me).Select(f => f.FriendId).ToListAsync(cancellationToken);
        HashSet<Guid> hidden = (await db.Profiles.AsNoTracking().Where(p => friends.Contains(p.UserId) && !p.ShowActivity).Select(p => p.UserId).ToListAsync(cancellationToken)).ToHashSet();
        List<Guid> authors = [Me, .. friends.Where(f => !hidden.Contains(f))];
        return await ItemsAsync(db, Me, authors, FeedLimit, cancellationToken);
    }

    public async Task<Result> ReactAsync(Guid itemId, string emoji, CancellationToken cancellationToken)
    {
        if (!FeedReaction.Allowed.Contains(emoji))
        {
            return SocialErrors.BadEmoji;
        }

        FeedItem? item = await VisibleItemAsync(itemId, cancellationToken);
        if (item is null)
        {
            return SocialErrors.ItemNotFound;
        }

        DateTimeOffset now = time.GetUtcNow();
        FeedReaction? reaction = await db.Reactions.SingleOrDefaultAsync(r => r.FeedItemId == itemId && r.UserId == Me, cancellationToken);
        if (reaction is null)
        {
            db.Reactions.Add(FeedReaction.Create(itemId, Me, emoji, now));
            if (item.UserId != Me)
            {
                db.Notifications.Add(Notification.Create(item.UserId, Me, NotificationKind.Reaction, emoji, now));
            }
        }
        else
        {
            reaction.Change(emoji, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> UnreactAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await db.Reactions.Where(r => r.FeedItemId == itemId && r.UserId == Me).ExecuteDeleteAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<IReadOnlyList<NotificationDto>> NotificationsAsync(CancellationToken cancellationToken)
    {
        List<Notification> list = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == Me)
            .OrderByDescending(n => n.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);
        List<Guid> actors = list.Select(n => n.ActorId).Distinct().ToList();
        Dictionary<Guid, string> names = await db.Profiles.AsNoTracking().Where(p => actors.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, p => p.Nickname, cancellationToken);
        return list.Select(n => new NotificationDto(n.Id, n.Kind, n.ActorId, names.GetValueOrDefault(n.ActorId) ?? SocialService.NoNickname, n.Text, n.CreatedAt, n.ReadAt is not null)).ToList();
    }

    public async Task MarkReadAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        await db.Notifications.Where(n => n.UserId == Me && n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);
    }

    /// <summary>Для значка в меню: непрочитанные уведомления и входящие заявки.</summary>
    public async Task<SocialBadgeDto> BadgeAsync(CancellationToken cancellationToken) => new(
        await db.Notifications.CountAsync(n => n.UserId == Me && n.ReadAt == null, cancellationToken),
        await db.Requests.CountAsync(r => r.ToUserId == Me, cancellationToken));

    internal static async Task<IReadOnlyList<FeedItemDto>> ItemsAsync(ISocialDb db, Guid me, IReadOnlyCollection<Guid> authors, int limit, CancellationToken cancellationToken)
    {
        DateTimeOffset since = DateTimeOffset.UtcNow - FeedAge;
        List<FeedItem> items = await db.Feed.AsNoTracking()
            .Where(i => authors.Contains(i.UserId) && i.CreatedAt >= since)
            .OrderByDescending(i => i.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
        List<Guid> ids = items.Select(i => i.Id).ToList();
        List<FeedReaction> reactions = await db.Reactions.AsNoTracking().Where(r => ids.Contains(r.FeedItemId)).ToListAsync(cancellationToken);
        List<Guid> users = items.Select(i => i.UserId).Distinct().ToList();
        Dictionary<Guid, string> names = await db.Profiles.AsNoTracking().Where(p => users.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, p => p.Nickname, cancellationToken);
        return items.Select(i =>
            {
                List<FeedReaction> mine = reactions.Where(r => r.FeedItemId == i.Id).ToList();
                return new FeedItemDto(
                    i.Id,
                    i.UserId,
                    names.GetValueOrDefault(i.UserId) ?? SocialService.NoNickname,
                    i.Kind,
                    i.Title,
                    i.Value,
                    i.Species,
                    i.CreatedAt,
                    mine.GroupBy(r => r.Emoji).Select(g => new ReactionCountDto(g.Key, g.Count())).OrderByDescending(r => r.Count).ToList(),
                    mine.FirstOrDefault(r => r.UserId == me)?.Emoji);
            })
            .ToList();
    }

    private async Task<FeedItem?> VisibleItemAsync(Guid itemId, CancellationToken cancellationToken)
    {
        FeedItem? item = await db.Feed.AsNoTracking().SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null || item.UserId == Me)
        {
            return item;
        }

        return await db.Friendships.AnyAsync(f => f.UserId == Me && f.FriendId == item.UserId, cancellationToken) ? item : null;
    }
}

/// <summary>Медальон дружбы: тем, кто пригласил друга, и тем, кто пришёл по приглашению.</summary>
public sealed class InviteRewards(ISocialDb db) : IInviteRewards
{
    public Task<bool> HasRewardAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Invites.AnyAsync(i => i.InviterId == userId || i.InviteeId == userId, cancellationToken);
}

/// <summary>Запоминаем дату регистрации — приглашение принимают только новички.</summary>
public sealed class RememberNewMember(ISocialDb db) : IIntegrationEventHandler<UserRegistered>
{
    public async Task HandleAsync(UserRegistered integrationEvent, CancellationToken cancellationToken)
    {
        if (!await db.Members.AnyAsync(m => m.UserId == integrationEvent.UserId, cancellationToken))
        {
            db.Members.Add(Member.Create(integrationEvent.UserId, integrationEvent.OccurredAt));
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}

/// <summary>Достижение питомца — в ленту друзей.</summary>
public sealed class PetMilestoneToFeed(ISocialDb db) : IIntegrationEventHandler<PetMilestone>
{
    public async Task HandleAsync(PetMilestone e, CancellationToken cancellationToken)
    {
        FeedKind? kind = e.Kind switch
        {
            "Level" => FeedKind.PetLevel,
            "Streak" => FeedKind.Streak,
            "Words" => FeedKind.Words,
            _ => null,
        };
        if (kind is null)
        {
            return;
        }

        db.Feed.Add(FeedItem.Create(e.UserId, kind.Value, e.PetName, e.Value, e.Species, e.OccurredAt));
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Усвоена тема грамматики — в ленту друзей.</summary>
public sealed class GrammarMasteredToFeed(ISocialDb db) : IIntegrationEventHandler<GrammarTopicMastered>
{
    public async Task HandleAsync(GrammarTopicMastered e, CancellationToken cancellationToken)
    {
        db.Feed.Add(FeedItem.Create(e.UserId, FeedKind.GrammarMastered, e.Title, 0, null, e.OccurredAt));
        await db.SaveChangesAsync(cancellationToken);
    }
}
