using System.ComponentModel.DataAnnotations;
using EnglishPlatform.BuildingBlocks.Results;
using EnglishPlatform.Social.Domain;
using Microsoft.EntityFrameworkCore;

namespace EnglishPlatform.Social.Application;

public interface ISocialDb
{
    DbSet<SocialProfile> Profiles { get; }

    DbSet<Friendship> Friendships { get; }

    DbSet<FriendRequest> Requests { get; }

    DbSet<UserBlock> Blocks { get; }

    DbSet<Invite> Invites { get; }

    DbSet<Member> Members { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<FriendActionLog> Actions { get; }

    DbSet<FeedItem> Feed { get; }

    DbSet<FeedReaction> Reactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Питомец друга в списке и в гостях. Decor — открытые вещи комнаты (только в гостях).</summary>
public sealed record FriendPetDto(
    string Name,
    string Species,
    string Palette,
    string? Accessory,
    string Mood,
    string Stage,
    int Level,
    IReadOnlyList<string> Decor);

/// <summary>Отношение ко мне: Self, Friend, Outgoing (я отправил заявку), Incoming (мне прислали), None.</summary>
public enum Relation
{
    None,
    Self,
    Friend,
    Outgoing,
    Incoming,
}

public sealed record MySocialProfileDto(
    Guid UserId,
    string? Nickname,
    string Bio,
    bool Searchable,
    bool AllowRequests,
    bool ShowActivity,
    int Friends,
    int Invited,
    bool InviteReward,
    bool CanAcceptInvite);

public sealed record SaveSocialProfileRequest(
    [property: Required(ErrorMessage = "Придумайте ник"), MaxLength(SocialProfile.MaxNicknameLength + 1)] string Nickname,
    [property: MaxLength(SocialProfile.MaxBioLength, ErrorMessage = "Не длиннее 160 символов")] string? Bio,
    bool Searchable = true,
    bool AllowRequests = true,
    bool ShowActivity = true);

/// <summary>Профиль другого человека: по нику из поиска или по ссылке-приглашению.</summary>
public sealed record PublicProfileDto(
    Guid UserId,
    string Nickname,
    string Bio,
    Relation Relation,
    bool CanRequest,
    Guid? RequestId,
    FriendPetDto? Pet);

public sealed record FriendDto(
    Guid UserId,
    string Nickname,
    string Bio,
    DateTimeOffset Since,
    bool StudiedToday,
    int Streak,
    FriendPetDto? Pet,
    bool CanWave,
    bool CanTreat,
    bool CanNudge);

public sealed record FriendStatsDto(int Streak, int WordsAdded, int LessonsCompleted, int PetLevel);

/// <summary>Страница друга: его питомец в комнате, статистика (если он её показывает) и последние события.</summary>
public sealed record FriendDetailsDto(FriendDto Friend, FriendStatsDto? Stats, IReadOnlyList<FeedItemDto> Recent);

public sealed record FriendRequestDto(Guid Id, Guid UserId, string Nickname, string Bio, FriendPetDto? Pet, DateTimeOffset CreatedAt);

public sealed record FriendRequestsDto(IReadOnlyList<FriendRequestDto> Incoming, IReadOnlyList<FriendRequestDto> Outgoing);

public sealed record SendFriendRequest([property: Required, MaxLength(SocialProfile.MaxNicknameLength + 1)] string Nickname);

public sealed record AcceptInviteRequest([property: Required, MaxLength(SocialProfile.MaxNicknameLength + 1)] string Nickname);

/// <summary>Итог действия для друга: Accepted — заявка сразу принята (он уже звал меня).</summary>
public sealed record FriendActionResultDto(string Message, bool Accepted = false);

public sealed record NotificationDto(Guid Id, NotificationKind Kind, Guid ActorId, string ActorNickname, string? Text, DateTimeOffset CreatedAt, bool Read);

public sealed record SocialBadgeDto(int Unread, int Incoming);

public sealed record ReactionCountDto(string Emoji, int Count);

public sealed record FeedItemDto(
    Guid Id,
    Guid UserId,
    string Nickname,
    FeedKind Kind,
    string Title,
    int Value,
    string? Species,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ReactionCountDto> Reactions,
    string? MyReaction);

public sealed record ReactRequest([property: Required, MaxLength(8)] string Emoji);

public sealed record BlockedUserDto(Guid UserId, string Nickname);

/// <summary>Страница приглашения для того, кто ещё не зарегистрирован: кто зовёт и его питомец.</summary>
public sealed record InviteInfoDto(string Nickname, string Bio, FriendPetDto? Pet);

public static class SocialErrors
{
    public static readonly Error NoProfile = Error.Validation("social.no_profile", "Сначала придумайте ник — без него друзья вас не найдут");
    public static readonly Error NicknameTaken = Error.Conflict("social.nickname_taken", "Этот ник уже занят");
    public static readonly Error UserNotFound = Error.NotFound("social.user_not_found", "Пользователь не найден");
    public static readonly Error NotFriends = Error.NotFound("social.not_friends", "Этого человека нет среди ваших друзей");
    public static readonly Error RequestNotFound = Error.NotFound("social.request_not_found", "Заявка не найдена");
    public static readonly Error AlreadyFriends = Error.Conflict("social.already_friends", "Вы уже друзья");
    public static readonly Error AlreadyRequested = Error.Conflict("social.already_requested", "Заявка уже отправлена");
    public static readonly Error RequestsClosed = Error.Validation("social.requests_closed", "Этот пользователь сейчас не принимает заявки в друзья");
    public static readonly Error Self = Error.Validation("social.self", "Это вы :)");
    public static readonly Error TooManyFriends = Error.Validation("social.too_many", "Друзей может быть не больше 200");
    public static readonly Error AlreadyDoneToday = Error.Conflict("social.done_today", "Сегодня вы это уже делали — приходите завтра");
    public static readonly Error NoPet = Error.Validation("social.no_pet", "У друга пока нет питомца");
    public static readonly Error StudiedAlready = Error.Validation("social.studied", "Друг сегодня уже занимался — напоминать не нужно");
    public static readonly Error InviteNotAvailable = Error.Validation("social.invite_closed", "Приглашение принимают только новые пользователи в первую неделю");
    public static readonly Error BadEmoji = Error.Validation("social.bad_emoji", "Такой реакции нет");
    public static readonly Error ItemNotFound = Error.NotFound("social.item_not_found", "Событие не найдено");

    public static Error BadNickname(string problem) => Error.Validation("social.bad_nickname", problem);
}
