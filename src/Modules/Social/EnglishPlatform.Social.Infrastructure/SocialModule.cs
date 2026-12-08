using EnglishPlatform.BuildingBlocks.Events;
using EnglishPlatform.BuildingBlocks.Infrastructure.Http;
using EnglishPlatform.BuildingBlocks.Infrastructure.Modules;
using EnglishPlatform.BuildingBlocks.Infrastructure.Persistence;
using EnglishPlatform.Grammar.Contracts;
using EnglishPlatform.Identity.Contracts;
using EnglishPlatform.Pets.Contracts;
using EnglishPlatform.Social.Application;
using EnglishPlatform.Social.Contracts;
using EnglishPlatform.Social.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishPlatform.Social.Infrastructure;

/// <summary>Модуль Social: профиль с ником, друзья, приглашения, лента достижений, уведомления.</summary>
public sealed class SocialModule : IModule
{
    public string Name => "Social";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<SocialDb>(configuration, SocialDb.SchemaName);
        services.AddScoped<ISocialDb>(sp => sp.GetRequiredService<SocialDb>());
        services.AddScoped<SocialService>();
        services.AddScoped<FeedService>();
        services.AddScoped<IInviteRewards, InviteRewards>();
        services.AddScoped<IIntegrationEventHandler<UserRegistered>, RememberNewMember>();
        services.AddScoped<IIntegrationEventHandler<PetMilestone>, PetMilestoneToFeed>();
        services.AddScoped<IIntegrationEventHandler<GrammarTopicMastered>, GrammarMasteredToFeed>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        api.MapGet("/social/invites/{nickname}", async (string nickname, SocialService s, CancellationToken ct) => (await s.InviteInfoAsync(nickname, ct)).ToHttpResult())
            .WithTags("Social")
            .AllowAnonymous()
            .WithName("GetInviteInfo")
            .Produces<InviteInfoDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        RouteGroupBuilder social = api.MapGroup("/social").WithTags("Social").RequireAuthorization();

        social.MapGet("/me", async (SocialService s, CancellationToken ct) => TypedResults.Ok(await s.GetMyProfileAsync(ct)))
            .WithName("GetMySocialProfile");
        social.MapPut("/me", async (SaveSocialProfileRequest request, SocialService s, CancellationToken ct) => (await s.SaveMyProfileAsync(request, ct)).ToHttpResult())
            .WithValidation<SaveSocialProfileRequest>()
            .WithName("SaveMySocialProfile")
            .Produces<MySocialProfileDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        social.MapGet("/search", async (string? q, SocialService s, CancellationToken ct) => TypedResults.Ok(await s.SearchAsync(q, ct)))
            .WithName("SearchPeople");
        social.MapGet("/users/{nickname}", async (string nickname, SocialService s, CancellationToken ct) => (await s.GetByNicknameAsync(nickname, ct)).ToHttpResult())
            .WithName("GetPublicProfile")
            .Produces<PublicProfileDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        social.MapGet("/requests", async (SocialService s, CancellationToken ct) => TypedResults.Ok(await s.ListRequestsAsync(ct)))
            .WithName("ListFriendRequests");
        social.MapPost("/requests", async (SendFriendRequest request, SocialService s, CancellationToken ct) => (await s.SendRequestAsync(request, ct)).ToHttpResult())
            .WithValidation<SendFriendRequest>()
            .WithName("SendFriendRequest")
            .Produces<FriendActionResultDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        social.MapPost("/requests/{id:guid}/accept", async (Guid id, SocialService s, CancellationToken ct) => (await s.AcceptAsync(id, ct)).ToHttpResult())
            .WithName("AcceptFriendRequest")
            .ProducesProblem(StatusCodes.Status404NotFound);
        social.MapDelete("/requests/{id:guid}", async (Guid id, SocialService s, CancellationToken ct) => (await s.DeleteRequestAsync(id, ct)).ToHttpResult())
            .WithName("DeleteFriendRequest")
            .ProducesProblem(StatusCodes.Status404NotFound);

        social.MapGet("/friends", async (SocialService s, CancellationToken ct) => TypedResults.Ok(await s.ListFriendsAsync(ct)))
            .WithName("ListFriends");
        social.MapGet("/friends/{id:guid}", async (Guid id, SocialService s, CancellationToken ct) => (await s.GetFriendAsync(id, ct)).ToHttpResult())
            .WithName("GetFriend")
            .Produces<FriendDetailsDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        social.MapDelete("/friends/{id:guid}", async (Guid id, SocialService s, CancellationToken ct) => (await s.RemoveFriendAsync(id, ct)).ToHttpResult())
            .WithName("RemoveFriend")
            .ProducesProblem(StatusCodes.Status404NotFound);
        social.MapPost("/friends/{id:guid}/wave", (Guid id, SocialService s, CancellationToken ct) => Act(s, id, FriendAction.Wave, ct))
            .WithName("WaveToFriend")
            .Produces<FriendActionResultDto>()
            .ProducesProblem(StatusCodes.Status409Conflict);
        social.MapPost("/friends/{id:guid}/treat", (Guid id, SocialService s, CancellationToken ct) => Act(s, id, FriendAction.Treat, ct))
            .WithName("TreatFriendPet")
            .Produces<FriendActionResultDto>()
            .ProducesProblem(StatusCodes.Status409Conflict);
        social.MapPost("/friends/{id:guid}/nudge", (Guid id, SocialService s, CancellationToken ct) => Act(s, id, FriendAction.Nudge, ct))
            .WithName("NudgeFriend")
            .Produces<FriendActionResultDto>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        social.MapGet("/blocks", async (SocialService s, CancellationToken ct) => TypedResults.Ok(await s.ListBlockedAsync(ct)))
            .WithName("ListBlockedUsers");
        social.MapPost("/blocks/{id:guid}", async (Guid id, SocialService s, CancellationToken ct) => (await s.BlockAsync(id, ct)).ToHttpResult())
            .WithName("BlockUser")
            .ProducesProblem(StatusCodes.Status404NotFound);
        social.MapDelete("/blocks/{id:guid}", async (Guid id, SocialService s, CancellationToken ct) => (await s.UnblockAsync(id, ct)).ToHttpResult())
            .WithName("UnblockUser")
            .ProducesProblem(StatusCodes.Status404NotFound);

        social.MapPost("/invites/accept", async (AcceptInviteRequest request, SocialService s, CancellationToken ct) => (await s.AcceptInviteAsync(request, ct)).ToHttpResult())
            .WithValidation<AcceptInviteRequest>()
            .WithName("AcceptInvite")
            .Produces<FriendActionResultDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        social.MapGet("/feed", async (FeedService f, CancellationToken ct) => TypedResults.Ok(await f.FeedAsync(ct)))
            .WithName("GetFriendsFeed");
        social.MapPut("/feed/{id:guid}/reaction", async (Guid id, ReactRequest request, FeedService f, CancellationToken ct) => (await f.ReactAsync(id, request.Emoji, ct)).ToHttpResult())
            .WithValidation<ReactRequest>()
            .WithName("ReactToFeedItem")
            .ProducesProblem(StatusCodes.Status404NotFound);
        social.MapDelete("/feed/{id:guid}/reaction", async (Guid id, FeedService f, CancellationToken ct) => (await f.UnreactAsync(id, ct)).ToHttpResult())
            .WithName("RemoveFeedReaction");

        social.MapGet("/notifications", async (FeedService f, CancellationToken ct) => TypedResults.Ok(await f.NotificationsAsync(ct)))
            .WithName("ListNotifications");
        social.MapPost("/notifications/read", async (FeedService f, CancellationToken ct) =>
            {
                await f.MarkReadAsync(ct);
                return TypedResults.NoContent();
            })
            .WithName("MarkNotificationsRead");
        social.MapGet("/badge", async (FeedService f, CancellationToken ct) => TypedResults.Ok(await f.BadgeAsync(ct)))
            .WithName("GetSocialBadge");
    }

    private static async Task<IResult> Act(SocialService s, Guid id, FriendAction action, CancellationToken ct) =>
        (await s.ActAsync(id, action, ct)).ToHttpResult();
}

public sealed class SocialDb(DbContextOptions<SocialDb> options) : ModuleDbContext(options), ISocialDb
{
    public const string SchemaName = "social";

    public override string Schema => SchemaName;

    public DbSet<SocialProfile> Profiles => Set<SocialProfile>();

    public DbSet<Friendship> Friendships => Set<Friendship>();

    public DbSet<FriendRequest> Requests => Set<FriendRequest>();

    public DbSet<UserBlock> Blocks => Set<UserBlock>();

    public DbSet<Invite> Invites => Set<Invite>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<FriendActionLog> Actions => Set<FriendActionLog>();

    public DbSet<FeedItem> Feed => Set<FeedItem>();

    public DbSet<FeedReaction> Reactions => Set<FeedReaction>();
}

internal sealed class SocialConfiguration :
    IEntityTypeConfiguration<SocialProfile>,
    IEntityTypeConfiguration<Friendship>,
    IEntityTypeConfiguration<FriendRequest>,
    IEntityTypeConfiguration<UserBlock>,
    IEntityTypeConfiguration<Invite>,
    IEntityTypeConfiguration<Member>,
    IEntityTypeConfiguration<Notification>,
    IEntityTypeConfiguration<FriendActionLog>,
    IEntityTypeConfiguration<FeedItem>,
    IEntityTypeConfiguration<FeedReaction>
{
    public void Configure(EntityTypeBuilder<SocialProfile> b)
    {
        b.ToTable("profiles");
        b.HasKey(p => p.UserId);
        b.Property(p => p.Nickname).HasMaxLength(SocialProfile.MaxNicknameLength);
        b.Property(p => p.NormalizedNickname).HasMaxLength(SocialProfile.MaxNicknameLength);
        b.Property(p => p.Bio).HasMaxLength(SocialProfile.MaxBioLength);
        b.HasIndex(p => p.NormalizedNickname).IsUnique();
    }

    public void Configure(EntityTypeBuilder<Friendship> b)
    {
        b.ToTable("friendships");
        b.HasKey(f => new { f.UserId, f.FriendId });
    }

    public void Configure(EntityTypeBuilder<FriendRequest> b)
    {
        b.ToTable("friend_requests");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.HasIndex(r => new { r.FromUserId, r.ToUserId }).IsUnique();
        b.HasIndex(r => r.ToUserId);
    }

    public void Configure(EntityTypeBuilder<UserBlock> b)
    {
        b.ToTable("blocks");
        b.HasKey(x => new { x.UserId, x.BlockedUserId });
        b.HasIndex(x => x.BlockedUserId);
    }

    public void Configure(EntityTypeBuilder<Invite> b)
    {
        b.ToTable("invites");
        b.HasKey(i => i.InviteeId);
        b.HasIndex(i => i.InviterId);
    }

    public void Configure(EntityTypeBuilder<Member> b)
    {
        b.ToTable("members");
        b.HasKey(m => m.UserId);
    }

    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.HasKey(n => n.Id);
        b.Property(n => n.Id).ValueGeneratedNever();
        b.Property(n => n.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(n => n.Text).HasMaxLength(Notification.MaxTextLength);
        b.HasIndex(n => new { n.UserId, n.CreatedAt });
    }

    public void Configure(EntityTypeBuilder<FriendActionLog> b)
    {
        b.ToTable("friend_actions");
        b.HasKey(a => new { a.ActorId, a.TargetId, a.Action, a.Day });
        b.Property(a => a.Action).HasConversion<string>().HasMaxLength(8);
    }

    public void Configure(EntityTypeBuilder<FeedItem> b)
    {
        b.ToTable("feed");
        b.HasKey(i => i.Id);
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(i => i.Title).HasMaxLength(FeedItem.MaxTitleLength);
        b.Property(i => i.Species).HasMaxLength(16);
        b.HasIndex(i => new { i.UserId, i.CreatedAt });
    }

    public void Configure(EntityTypeBuilder<FeedReaction> b)
    {
        b.ToTable("feed_reactions");
        b.HasKey(r => new { r.FeedItemId, r.UserId });
        b.Property(r => r.Emoji).HasMaxLength(8);
        b.HasOne<FeedItem>().WithMany().HasForeignKey(r => r.FeedItemId).OnDelete(DeleteBehavior.Cascade);
    }
}
