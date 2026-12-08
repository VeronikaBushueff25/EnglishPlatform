using System.Text.RegularExpressions;

namespace EnglishPlatform.Social.Domain;

/// <summary>
/// Публичный профиль: ник (его видят другие вместо почты), пара слов о себе и настройки приватности.
/// Без профиля друзей нет: ник нужен, чтобы человека можно было найти и пригласить.
/// </summary>
public sealed partial class SocialProfile
{
    public const int MinNicknameLength = 3;
    public const int MaxNicknameLength = 20;
    public const int MaxBioLength = 160;

    /// <summary>Ники, которые нельзя занять: похожи на служебные страницы или вводят в заблуждение.</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin", "administrator", "owlish", "support", "help", "moderator", "system", "root", "api", "null", "undefined",
        "me", "you", "friends", "settings", "login", "register", "official",
    };

    private SocialProfile()
    {
        Nickname = string.Empty;
        NormalizedNickname = string.Empty;
        Bio = string.Empty;
    }

    public Guid UserId { get; private set; }

    public string Nickname { get; private set; }

    public string NormalizedNickname { get; private set; }

    public string Bio { get; private set; }

    /// <summary>Можно найти по нику в поиске. Ссылка-приглашение работает в любом случае.</summary>
    public bool Searchable { get; private set; }

    /// <summary>Принимать заявки в друзья от тех, кто нашёл по нику или по ссылке.</summary>
    public bool AllowRequests { get; private set; }

    /// <summary>Друзья видят мои достижения в ленте и статистику на моей странице.</summary>
    public bool ShowActivity { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static SocialProfile Create(Guid userId, DateTimeOffset now) => new()
    {
        UserId = userId,
        Searchable = true,
        AllowRequests = true,
        ShowActivity = true,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Update(string nickname, string? bio, bool searchable, bool allowRequests, bool showActivity, DateTimeOffset now)
    {
        Nickname = nickname.Trim();
        NormalizedNickname = Normalize(nickname);
        Bio = (bio ?? string.Empty).Trim();
        Searchable = searchable;
        AllowRequests = allowRequests;
        ShowActivity = showActivity;
        UpdatedAt = now;
    }

    public static string Normalize(string nickname) => nickname.Trim().TrimStart('@').ToLowerInvariant();

    /// <summary>Что не так с ником; null — ник подходит.</summary>
    public static string? Problem(string nickname)
    {
        string value = nickname.Trim().TrimStart('@');
        if (value.Length < MinNicknameLength || value.Length > MaxNicknameLength)
        {
            return "Ник — от 3 до 20 символов";
        }

        if (!NicknamePattern().IsMatch(value))
        {
            return "Латинские буквы, цифры, точка и подчёркивание; начинается с буквы";
        }

        return Reserved.Contains(value) ? "Этот ник занят" : null;
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_.]*$")]
    private static partial Regex NicknamePattern();
}

/// <summary>Дружба хранится двумя строками (у каждого — своя), чтобы список друзей читался одним запросом.</summary>
public sealed class Friendship
{
    private Friendship()
    {
    }

    public Guid UserId { get; private set; }

    public Guid FriendId { get; private set; }

    public DateTimeOffset Since { get; private set; }

    public static (Friendship, Friendship) Between(Guid a, Guid b, DateTimeOffset now) =>
        (new Friendship { UserId = a, FriendId = b, Since = now }, new Friendship { UserId = b, FriendId = a, Since = now });
}

/// <summary>Заявка в друзья, ждёт ответа.</summary>
public sealed class FriendRequest
{
    private FriendRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid FromUserId { get; private set; }

    public Guid ToUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static FriendRequest Create(Guid from, Guid to, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), FromUserId = from, ToUserId = to, CreatedAt = now };
}

/// <summary>Пользователь заблокировал другого: тот не найдёт его, не пришлёт заявку и ничего ему не отправит.</summary>
public sealed class UserBlock
{
    private UserBlock()
    {
    }

    public Guid UserId { get; private set; }

    public Guid BlockedUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserBlock Create(Guid userId, Guid blocked, DateTimeOffset now) => new() { UserId = userId, BlockedUserId = blocked, CreatedAt = now };
}

/// <summary>Новый пользователь пришёл по ссылке друга. У каждого — не больше одного пригласившего.</summary>
public sealed class Invite
{
    /// <summary>Принять приглашение можно в первые дни после регистрации — иначе это просто заявка в друзья.</summary>
    public static readonly TimeSpan AcceptWindow = TimeSpan.FromDays(7);

    private Invite()
    {
    }

    public Guid InviteeId { get; private set; }

    public Guid InviterId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Invite Create(Guid inviter, Guid invitee, DateTimeOffset now) => new() { InviterId = inviter, InviteeId = invitee, CreatedAt = now };
}

/// <summary>Когда пользователь зарегистрировался (из события регистрации) — чтобы приглашение принимали только новички.</summary>
public sealed class Member
{
    private Member()
    {
    }

    public Guid UserId { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public static Member Create(Guid userId, DateTimeOffset joinedAt) => new() { UserId = userId, JoinedAt = joinedAt };
}

public enum NotificationKind
{
    FriendRequest,
    FriendAccepted,
    Wave,
    Treat,
    Nudge,
    InviteJoined,
    Reaction,
}

/// <summary>Уведомление для пользователя: заявка, «помахал», «угостил», «напомнил», реакция на достижение.</summary>
public sealed class Notification
{
    public const int MaxTextLength = 120;

    private Notification()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ActorId { get; private set; }

    public NotificationKind Kind { get; private set; }

    /// <summary>Подробность: имя питомца, эмодзи реакции и т.п.</summary>
    public string? Text { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(Guid userId, Guid actorId, NotificationKind kind, string? text, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        ActorId = actorId,
        Kind = kind,
        Text = text is null ? null : text.Length > MaxTextLength ? text[..MaxTextLength] : text,
        CreatedAt = now,
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}

public enum FriendAction
{
    Wave,
    Treat,
    Nudge,
}

/// <summary>Что пользователь сделал для друга сегодня: помахать, угостить, напомнить — по разу в день на друга.</summary>
public sealed class FriendActionLog
{
    private FriendActionLog()
    {
    }

    public Guid ActorId { get; private set; }

    public Guid TargetId { get; private set; }

    public FriendAction Action { get; private set; }

    public DateOnly Day { get; private set; }

    public static FriendActionLog Create(Guid actor, Guid target, FriendAction action, DateOnly day) =>
        new() { ActorId = actor, TargetId = target, Action = action, Day = day };
}

public enum FeedKind
{
    PetLevel,
    Streak,
    Words,
    GrammarMastered,
    NewFriend,
    Joined,
}

/// <summary>Событие в ленте друзей: «Котик Мурзик достиг 5 уровня», «Анна усвоила тему Present Perfect».</summary>
public sealed class FeedItem
{
    public const int MaxTitleLength = 128;

    private FeedItem()
    {
        Title = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public FeedKind Kind { get; private set; }

    /// <summary>О чём: имя питомца, название темы, ник нового друга.</summary>
    public string Title { get; private set; }

    /// <summary>Число: уровень, дней подряд, слов.</summary>
    public int Value { get; private set; }

    /// <summary>Вид питомца (для картинки), если событие про питомца.</summary>
    public string? Species { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static FeedItem Create(Guid userId, FeedKind kind, string title, int value, string? species, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Kind = kind,
        Title = title.Length > MaxTitleLength ? title[..MaxTitleLength] : title,
        Value = value,
        Species = species,
        CreatedAt = now,
    };
}

/// <summary>Реакция друга на событие в ленте: одна от человека, можно поменять.</summary>
public sealed class FeedReaction
{
    public static readonly string[] Allowed = ["👏", "🔥", "🦉", "❤️"];

    private FeedReaction()
    {
        Emoji = string.Empty;
    }

    public Guid FeedItemId { get; private set; }

    public Guid UserId { get; private set; }

    public string Emoji { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static FeedReaction Create(Guid itemId, Guid userId, string emoji, DateTimeOffset now) =>
        new() { FeedItemId = itemId, UserId = userId, Emoji = emoji, CreatedAt = now };

    public void Change(string emoji, DateTimeOffset now)
    {
        Emoji = emoji;
        CreatedAt = now;
    }
}
