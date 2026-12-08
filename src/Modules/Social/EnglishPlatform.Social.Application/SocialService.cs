using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.BuildingBlocks.Security;
using EnglishPlatform.Pets.Contracts;
using EnglishPlatform.Social.Contracts;
using EnglishPlatform.Social.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Social.Application;

/// <summary>Профиль, поиск, заявки, друзья, блокировки, приглашения и дела для друзей (помахать, угостить, напомнить).</summary>
public sealed class SocialService(ISocialDb db, IPetDirectory pets, IEventBus eventBus, ICurrentUser currentUser, TimeProvider time)
{
    public const int MaxFriends = 200;
    public const int SearchLimit = 10;
    public const string NoNickname = "без ника";

    private Guid Me => currentUser.UserId;

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    // ---------- Профиль ----------

    public async Task<MySocialProfileDto> GetMyProfileAsync(CancellationToken cancellationToken)
    {
        SocialProfile? profile = await db.Profiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == Me, cancellationToken);
        int friends = await db.Friendships.CountAsync(f => f.UserId == Me, cancellationToken);
        int invited = await db.Invites.CountAsync(i => i.InviterId == Me, cancellationToken);
        bool invitedMe = await db.Invites.AnyAsync(i => i.InviteeId == Me, cancellationToken);
        return new MySocialProfileDto(
            Me,
            profile?.Nickname,
            profile?.Bio ?? string.Empty,
            profile?.Searchable ?? true,
            profile?.AllowRequests ?? true,
            profile?.ShowActivity ?? true,
            friends,
            invited,
            invited > 0 || invitedMe,
            !invitedMe && await IsNewcomerAsync(cancellationToken));
    }

    public async Task<Result<MySocialProfileDto>> SaveMyProfileAsync(SaveSocialProfileRequest request, CancellationToken cancellationToken)
    {
        if (SocialProfile.Problem(request.Nickname) is { } problem)
        {
            return SocialErrors.BadNickname(problem);
        }

        string normalized = SocialProfile.Normalize(request.Nickname);
        if (await db.Profiles.AnyAsync(p => p.NormalizedNickname == normalized && p.UserId != Me, cancellationToken))
        {
            return SocialErrors.NicknameTaken;
        }

        DateTimeOffset now = time.GetUtcNow();
        SocialProfile? profile = await db.Profiles.SingleOrDefaultAsync(p => p.UserId == Me, cancellationToken);
        if (profile is null)
        {
            profile = SocialProfile.Create(Me, now);
            db.Profiles.Add(profile);
        }

        profile.Update(request.Nickname.Trim().TrimStart('@'), request.Bio, request.Searchable, request.AllowRequests, request.ShowActivity, now);
        await db.SaveChangesAsync(cancellationToken);
        return await GetMyProfileAsync(cancellationToken);
    }

    // ---------- Поиск и профиль по нику ----------

    public async Task<IReadOnlyList<PublicProfileDto>> SearchAsync(string? query, CancellationToken cancellationToken)
    {
        string key = SocialProfile.Normalize(query ?? string.Empty);
        if (key.Length < 2)
        {
            return [];
        }

        HashSet<Guid> blocked = await BlockedEitherWayAsync(cancellationToken);
        List<SocialProfile> found = await db.Profiles.AsNoTracking()
            .Where(p => p.Searchable && p.UserId != Me && p.NormalizedNickname.StartsWith(key))
            .OrderBy(p => p.NormalizedNickname == key ? 0 : 1)
            .ThenBy(p => p.NormalizedNickname)
            .Take(SearchLimit + blocked.Count)
            .ToListAsync(cancellationToken);
        found = found.Where(p => !blocked.Contains(p.UserId)).Take(SearchLimit).ToList();
        return await PublicAsync(found, cancellationToken);
    }

    /// <summary>Профиль по нику — для ссылки-приглашения (работает, даже если человек скрыт из поиска).</summary>
    public async Task<Result<PublicProfileDto>> GetByNicknameAsync(string nickname, CancellationToken cancellationToken)
    {
        SocialProfile? profile = await FindByNicknameAsync(nickname, cancellationToken);
        if (profile is null || (await BlockedEitherWayAsync(cancellationToken)).Contains(profile.UserId))
        {
            return SocialErrors.UserNotFound;
        }

        return (await PublicAsync([profile], cancellationToken))[0];
    }

    /// <summary>Кто приглашает — для страницы по ссылке, открытой без входа.</summary>
    public async Task<Result<InviteInfoDto>> InviteInfoAsync(string nickname, CancellationToken cancellationToken)
    {
        SocialProfile? profile = await FindByNicknameAsync(nickname, cancellationToken);
        if (profile is null)
        {
            return SocialErrors.UserNotFound;
        }

        PetSummary? pet = (await pets.GetAsync([profile.UserId], cancellationToken)).GetValueOrDefault(profile.UserId);
        return new InviteInfoDto(profile.Nickname, profile.Bio, pet is null ? null : ToPet(pet, withDecor: false));
    }

    // ---------- Заявки ----------

    public async Task<Result<FriendActionResultDto>> SendRequestAsync(SendFriendRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Profiles.AnyAsync(p => p.UserId == Me, cancellationToken))
        {
            return SocialErrors.NoProfile;
        }

        SocialProfile? target = await FindByNicknameAsync(request.Nickname, cancellationToken);
        if (target is null || (await BlockedEitherWayAsync(cancellationToken)).Contains(target.UserId))
        {
            return SocialErrors.UserNotFound;
        }

        if (target.UserId == Me)
        {
            return SocialErrors.Self;
        }

        if (await AreFriendsAsync(target.UserId, cancellationToken))
        {
            return SocialErrors.AlreadyFriends;
        }

        if (await db.Requests.AnyAsync(r => r.FromUserId == Me && r.ToUserId == target.UserId, cancellationToken))
        {
            return SocialErrors.AlreadyRequested;
        }

        // Он уже звал меня — просто соглашаемся.
        FriendRequest? incoming = await db.Requests.SingleOrDefaultAsync(r => r.FromUserId == target.UserId && r.ToUserId == Me, cancellationToken);
        if (incoming is not null)
        {
            Result accepted = await AcceptAsync(incoming.Id, cancellationToken);
            return accepted.IsSuccess ? new FriendActionResultDto($"Вы с {target.Nickname} теперь друзья!", Accepted: true) : accepted.Error;
        }

        if (!target.AllowRequests)
        {
            return SocialErrors.RequestsClosed;
        }

        if (await db.Friendships.CountAsync(f => f.UserId == Me, cancellationToken) >= MaxFriends)
        {
            return SocialErrors.TooManyFriends;
        }

        DateTimeOffset now = time.GetUtcNow();
        db.Requests.Add(FriendRequest.Create(Me, target.UserId, now));
        db.Notifications.Add(Notification.Create(target.UserId, Me, NotificationKind.FriendRequest, null, now));
        await db.SaveChangesAsync(cancellationToken);
        return new FriendActionResultDto($"Заявка для {target.Nickname} отправлена");
    }

    public async Task<FriendRequestsDto> ListRequestsAsync(CancellationToken cancellationToken)
    {
        List<FriendRequest> requests = await db.Requests.AsNoTracking()
            .Where(r => r.ToUserId == Me || r.FromUserId == Me)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        List<Guid> others = requests.Select(r => r.FromUserId == Me ? r.ToUserId : r.FromUserId).Distinct().ToList();
        Dictionary<Guid, SocialProfile> profiles = await ProfilesAsync(others, cancellationToken);
        IReadOnlyDictionary<Guid, PetSummary> petsOf = await pets.GetAsync(others, cancellationToken);

        FriendRequestDto Map(FriendRequest r, Guid other) => new(
            r.Id,
            other,
            profiles.GetValueOrDefault(other)?.Nickname ?? NoNickname,
            profiles.GetValueOrDefault(other)?.Bio ?? string.Empty,
            petsOf.TryGetValue(other, out PetSummary? pet) ? ToPet(pet, withDecor: false) : null,
            r.CreatedAt);

        return new FriendRequestsDto(
            requests.Where(r => r.ToUserId == Me).Select(r => Map(r, r.FromUserId)).ToList(),
            requests.Where(r => r.FromUserId == Me).Select(r => Map(r, r.ToUserId)).ToList());
    }

    public async Task<Result> AcceptAsync(Guid requestId, CancellationToken cancellationToken)
    {
        FriendRequest? request = await db.Requests.SingleOrDefaultAsync(r => r.Id == requestId && r.ToUserId == Me, cancellationToken);
        if (request is null)
        {
            return SocialErrors.RequestNotFound;
        }

        if (await db.Friendships.CountAsync(f => f.UserId == Me, cancellationToken) >= MaxFriends)
        {
            return SocialErrors.TooManyFriends;
        }

        DateTimeOffset now = time.GetUtcNow();
        await BefriendAsync(Me, request.FromUserId, now, cancellationToken);
        db.Notifications.Add(Notification.Create(request.FromUserId, Me, NotificationKind.FriendAccepted, null, now));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Отклонить входящую или отменить свою заявку. Отправитель об отказе не узнаёт.</summary>
    public async Task<Result> DeleteRequestAsync(Guid requestId, CancellationToken cancellationToken)
    {
        int removed = await db.Requests.Where(r => r.Id == requestId && (r.ToUserId == Me || r.FromUserId == Me)).ExecuteDeleteAsync(cancellationToken);
        return removed == 0 ? SocialErrors.RequestNotFound : Result.Success();
    }

    // ---------- Друзья ----------

    public async Task<IReadOnlyList<FriendDto>> ListFriendsAsync(CancellationToken cancellationToken)
    {
        List<Friendship> friendships = await db.Friendships.AsNoTracking().Where(f => f.UserId == Me).ToListAsync(cancellationToken);
        List<Guid> ids = friendships.Select(f => f.FriendId).ToList();
        Dictionary<Guid, SocialProfile> profiles = await ProfilesAsync(ids, cancellationToken);
        IReadOnlyDictionary<Guid, PetSummary> petsOf = await pets.GetAsync(ids, cancellationToken);
        List<FriendActionLog> done = await TodayActionsAsync(ids, cancellationToken);
        return friendships
            .Select(f => ToFriend(f, profiles.GetValueOrDefault(f.FriendId), petsOf.GetValueOrDefault(f.FriendId), done, withDecor: false))
            .OrderByDescending(f => f.StudiedToday)
            .ThenByDescending(f => f.Streak)
            .ThenBy(f => f.Nickname)
            .ToList();
    }

    public async Task<Result<FriendDetailsDto>> GetFriendAsync(Guid friendId, CancellationToken cancellationToken)
    {
        Friendship? friendship = await db.Friendships.AsNoTracking().SingleOrDefaultAsync(f => f.UserId == Me && f.FriendId == friendId, cancellationToken);
        if (friendship is null)
        {
            return SocialErrors.NotFriends;
        }

        SocialProfile? profile = await db.Profiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == friendId, cancellationToken);
        PetSummary? pet = (await pets.GetAsync([friendId], cancellationToken)).GetValueOrDefault(friendId);
        List<FriendActionLog> done = await TodayActionsAsync([friendId], cancellationToken);
        FriendDto friend = ToFriend(friendship, profile, pet, done, withDecor: true);
        bool open = profile?.ShowActivity ?? true;
        FriendStatsDto? stats = open && pet is not null ? new FriendStatsDto(pet.Streak, pet.WordsAdded, pet.LessonsCompleted, pet.Level) : null;
        IReadOnlyList<FeedItemDto> recent = open ? await FeedService.ItemsAsync(db, Me, [friendId], 10, cancellationToken) : [];
        return new FriendDetailsDto(friend, stats, recent);
    }

    public async Task<Result> RemoveFriendAsync(Guid friendId, CancellationToken cancellationToken)
    {
        int removed = await db.Friendships
            .Where(f => (f.UserId == Me && f.FriendId == friendId) || (f.UserId == friendId && f.FriendId == Me))
            .ExecuteDeleteAsync(cancellationToken);
        return removed == 0 ? SocialErrors.NotFriends : Result.Success();
    }

    // ---------- Блокировки ----------

    public async Task<Result> BlockAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Me)
        {
            return SocialErrors.Self;
        }

        if (!await db.Profiles.AnyAsync(p => p.UserId == userId, cancellationToken)
            && !await db.Friendships.AnyAsync(f => f.UserId == Me && f.FriendId == userId, cancellationToken)
            && !await db.Requests.AnyAsync(r => r.FromUserId == userId && r.ToUserId == Me, cancellationToken))
        {
            return SocialErrors.UserNotFound;
        }

        await db.Friendships.Where(f => (f.UserId == Me && f.FriendId == userId) || (f.UserId == userId && f.FriendId == Me)).ExecuteDeleteAsync(cancellationToken);
        await db.Requests.Where(r => (r.FromUserId == Me && r.ToUserId == userId) || (r.FromUserId == userId && r.ToUserId == Me)).ExecuteDeleteAsync(cancellationToken);
        await db.Notifications.Where(n => n.UserId == Me && n.ActorId == userId).ExecuteDeleteAsync(cancellationToken);
        if (!await db.Blocks.AnyAsync(b => b.UserId == Me && b.BlockedUserId == userId, cancellationToken))
        {
            db.Blocks.Add(UserBlock.Create(Me, userId, time.GetUtcNow()));
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    public async Task<Result> UnblockAsync(Guid userId, CancellationToken cancellationToken)
    {
        int removed = await db.Blocks.Where(b => b.UserId == Me && b.BlockedUserId == userId).ExecuteDeleteAsync(cancellationToken);
        return removed == 0 ? SocialErrors.UserNotFound : Result.Success();
    }

    public async Task<IReadOnlyList<BlockedUserDto>> ListBlockedAsync(CancellationToken cancellationToken)
    {
        List<Guid> ids = await db.Blocks.AsNoTracking().Where(b => b.UserId == Me).OrderByDescending(b => b.CreatedAt).Select(b => b.BlockedUserId).ToListAsync(cancellationToken);
        Dictionary<Guid, SocialProfile> profiles = await ProfilesAsync(ids, cancellationToken);
        return ids.Select(id => new BlockedUserDto(id, profiles.GetValueOrDefault(id)?.Nickname ?? NoNickname)).ToList();
    }

    // ---------- Дела для друга ----------

    public async Task<Result<FriendActionResultDto>> ActAsync(Guid friendId, FriendAction action, CancellationToken cancellationToken)
    {
        if (!await AreFriendsAsync(friendId, cancellationToken))
        {
            return SocialErrors.NotFriends;
        }

        DateOnly today = Today;
        if (await db.Actions.AnyAsync(a => a.ActorId == Me && a.TargetId == friendId && a.Action == action && a.Day == today, cancellationToken))
        {
            return SocialErrors.AlreadyDoneToday;
        }

        DateTimeOffset now = time.GetUtcNow();
        SocialProfile? friendProfile = await db.Profiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == friendId, cancellationToken);
        string friendName = friendProfile?.Nickname ?? "другу";
        string message;
        switch (action)
        {
            case FriendAction.Treat:
            {
                string? petName = await pets.GiveTreatAsync(friendId, cancellationToken);
                if (petName is null)
                {
                    return SocialErrors.NoPet;
                }

                db.Notifications.Add(Notification.Create(friendId, Me, NotificationKind.Treat, petName, now));
                message = $"{petName} получил угощение!";
                break;
            }

            case FriendAction.Nudge:
            {
                PetSummary? pet = (await pets.GetAsync([friendId], cancellationToken)).GetValueOrDefault(friendId);
                if (pet?.StudiedToday == true)
                {
                    return SocialErrors.StudiedAlready;
                }

                string me = (await db.Profiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == Me, cancellationToken))?.Nickname ?? "Друг";
                DateTimeOffset dayStart = new(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

                // Письмо — не чаще раза в день, даже если напомнили несколько друзей; уведомление — от каждого.
                bool emailedToday = await db.Notifications.AnyAsync(n => n.UserId == friendId && n.Kind == NotificationKind.Nudge && n.CreatedAt >= dayStart, cancellationToken);
                db.Notifications.Add(Notification.Create(friendId, Me, NotificationKind.Nudge, pet?.Name, now));
                if (!emailedToday)
                {
                    await eventBus.PublishAsync(new FriendNudged(friendId, me, pet?.Name, now), cancellationToken);
                }

                message = $"Напомнили {friendName} о занятии";
                break;
            }

            default:
            {
                PetSummary? mine = (await pets.GetAsync([Me], cancellationToken)).GetValueOrDefault(Me);
                db.Notifications.Add(Notification.Create(friendId, Me, NotificationKind.Wave, mine?.Name, now));
                message = mine is null ? $"Вы помахали {friendName}" : $"{mine.Name} помахал {friendName} лапкой";
                break;
            }
        }

        db.Actions.Add(FriendActionLog.Create(Me, friendId, action, today));
        await db.SaveChangesAsync(cancellationToken);
        return new FriendActionResultDto(message);
    }

    // ---------- Приглашения ----------

    /// <summary>Новичок пришёл по ссылке друга: сразу друзья, обоим — медальон дружбы для питомца.</summary>
    public async Task<Result<FriendActionResultDto>> AcceptInviteAsync(AcceptInviteRequest request, CancellationToken cancellationToken)
    {
        SocialProfile? inviter = await FindByNicknameAsync(request.Nickname, cancellationToken);
        if (inviter is null)
        {
            return SocialErrors.UserNotFound;
        }

        if (inviter.UserId == Me)
        {
            return SocialErrors.Self;
        }

        if (!await IsNewcomerAsync(cancellationToken) || await db.Invites.AnyAsync(i => i.InviteeId == Me, cancellationToken))
        {
            return SocialErrors.InviteNotAvailable;
        }

        if ((await BlockedEitherWayAsync(cancellationToken)).Contains(inviter.UserId))
        {
            return SocialErrors.UserNotFound;
        }

        DateTimeOffset now = time.GetUtcNow();
        db.Invites.Add(Invite.Create(inviter.UserId, Me, now));
        await BefriendAsync(Me, inviter.UserId, now, cancellationToken);
        db.Notifications.Add(Notification.Create(inviter.UserId, Me, NotificationKind.InviteJoined, null, now));
        db.Feed.Add(FeedItem.Create(Me, FeedKind.Joined, inviter.Nickname, 0, null, now));
        await db.SaveChangesAsync(cancellationToken);
        return new FriendActionResultDto($"Вы с {inviter.Nickname} теперь друзья — а у питомцев медальоны дружбы!", Accepted: true);
    }

    // ---------- Внутреннее ----------

    private async Task BefriendAsync(Guid a, Guid b, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await db.Requests.Where(r => (r.FromUserId == a && r.ToUserId == b) || (r.FromUserId == b && r.ToUserId == a)).ExecuteDeleteAsync(cancellationToken);
        if (await db.Friendships.AnyAsync(f => f.UserId == a && f.FriendId == b, cancellationToken))
        {
            return;
        }

        (Friendship ab, Friendship ba) = Friendship.Between(a, b, now);
        db.Friendships.AddRange(ab, ba);
        Dictionary<Guid, SocialProfile> profiles = await ProfilesAsync([a, b], cancellationToken);
        if (profiles.TryGetValue(b, out SocialProfile? pb))
        {
            db.Feed.Add(FeedItem.Create(a, FeedKind.NewFriend, pb.Nickname, 0, null, now));
        }

        if (profiles.TryGetValue(a, out SocialProfile? pa))
        {
            db.Feed.Add(FeedItem.Create(b, FeedKind.NewFriend, pa.Nickname, 0, null, now));
        }
    }

    private async Task<bool> IsNewcomerAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset since = time.GetUtcNow() - Invite.AcceptWindow;
        return await db.Members.AnyAsync(m => m.UserId == Me && m.JoinedAt >= since, cancellationToken);
    }

    private Task<bool> AreFriendsAsync(Guid other, CancellationToken cancellationToken) =>
        db.Friendships.AnyAsync(f => f.UserId == Me && f.FriendId == other, cancellationToken);

    private async Task<HashSet<Guid>> BlockedEitherWayAsync(CancellationToken cancellationToken) =>
        (await db.Blocks.AsNoTracking()
            .Where(b => b.UserId == Me || b.BlockedUserId == Me)
            .Select(b => b.UserId == Me ? b.BlockedUserId : b.UserId)
            .ToListAsync(cancellationToken)).ToHashSet();

    private async Task<SocialProfile?> FindByNicknameAsync(string nickname, CancellationToken cancellationToken)
    {
        string key = SocialProfile.Normalize(nickname);
        return await db.Profiles.AsNoTracking().SingleOrDefaultAsync(p => p.NormalizedNickname == key, cancellationToken);
    }

    private async Task<Dictionary<Guid, SocialProfile>> ProfilesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Profiles.AsNoTracking().Where(p => ids.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, cancellationToken);

    private async Task<List<FriendActionLog>> TodayActionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        DateOnly today = Today;
        return await db.Actions.AsNoTracking().Where(a => a.ActorId == Me && a.Day == today && ids.Contains(a.TargetId)).ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<PublicProfileDto>> PublicAsync(IReadOnlyList<SocialProfile> profiles, CancellationToken cancellationToken)
    {
        List<Guid> ids = profiles.Select(p => p.UserId).ToList();
        HashSet<Guid> friends = (await db.Friendships.AsNoTracking().Where(f => f.UserId == Me && ids.Contains(f.FriendId)).Select(f => f.FriendId).ToListAsync(cancellationToken)).ToHashSet();
        List<FriendRequest> requests = await db.Requests.AsNoTracking()
            .Where(r => (r.FromUserId == Me && ids.Contains(r.ToUserId)) || (r.ToUserId == Me && ids.Contains(r.FromUserId)))
            .ToListAsync(cancellationToken);
        IReadOnlyDictionary<Guid, PetSummary> petsOf = await pets.GetAsync(ids, cancellationToken);
        return profiles.Select(p =>
            {
                FriendRequest? outgoing = requests.FirstOrDefault(r => r.FromUserId == Me && r.ToUserId == p.UserId);
                FriendRequest? incoming = requests.FirstOrDefault(r => r.ToUserId == Me && r.FromUserId == p.UserId);
                Relation relation = p.UserId == Me ? Relation.Self
                    : friends.Contains(p.UserId) ? Relation.Friend
                    : incoming is not null ? Relation.Incoming
                    : outgoing is not null ? Relation.Outgoing
                    : Relation.None;
                bool canRequest = relation == Relation.Incoming || (relation == Relation.None && p.AllowRequests);
                return new PublicProfileDto(
                    p.UserId,
                    p.Nickname,
                    p.Bio,
                    relation,
                    canRequest,
                    (incoming ?? outgoing)?.Id,
                    petsOf.TryGetValue(p.UserId, out PetSummary? pet) ? ToPet(pet, withDecor: false) : null);
            })
            .ToList();
    }

    private static FriendDto ToFriend(Friendship f, SocialProfile? profile, PetSummary? pet, List<FriendActionLog> done, bool withDecor)
    {
        bool Did(FriendAction action) => done.Any(a => a.TargetId == f.FriendId && a.Action == action);
        bool studied = pet?.StudiedToday ?? false;
        return new FriendDto(
            f.FriendId,
            profile?.Nickname ?? NoNickname,
            profile?.Bio ?? string.Empty,
            f.Since,
            studied,
            pet?.Streak ?? 0,
            pet is null ? null : ToPet(pet, withDecor),
            !Did(FriendAction.Wave),
            pet is not null && !Did(FriendAction.Treat),
            !studied && !Did(FriendAction.Nudge));
    }

    private static FriendPetDto ToPet(PetSummary pet, bool withDecor) =>
        new(pet.Name, pet.Species, pet.Palette, pet.Accessory, pet.Mood, pet.Stage, pet.Level, withDecor ? pet.Decor : []);
}
