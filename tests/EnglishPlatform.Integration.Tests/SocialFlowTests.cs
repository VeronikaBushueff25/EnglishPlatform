using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Друзья: ник, заявки, дела для друга (помахать, угостить, напомнить), приглашение, лента, блокировка.</summary>
public sealed class SocialFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Friends_wave_treat_nudge_invite_and_block()
    {
        factory.SkipIfUnavailable();
        string tag = Guid.NewGuid().ToString("N")[..6];
        (HttpClient anna, _) = await UserAsync();
        (HttpClient boris, string borisEmail) = await UserAsync();
        (HttpClient cleo, _) = await UserAsync();

        // Без ника — ни заявок, ни поиска.
        (await anna.PostAsJsonAsync("/api/v1/social/requests", new { nickname = "nobody" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await anna.PutAsJsonAsync("/api/v1/social/me", new { nickname = "1bad nick" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await anna.PutAsJsonAsync("/api/v1/social/me", new { nickname = "admin" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement me = await PutAsync(anna, "/api/v1/social/me", new { nickname = $"@anna_{tag}", bio = "Учу английский" });
        me.GetProperty("nickname").GetString().ShouldBe($"anna_{tag}");
        await PutAsync(boris, "/api/v1/social/me", new { nickname = $"boris_{tag}" });
        (await boris.PutAsJsonAsync("/api/v1/social/me", new { nickname = $"ANNA_{tag}" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Борис находит Анну и зовёт в друзья, Анна соглашается.
        JsonElement[] found = (await GetAsync(boris, $"/api/v1/social/search?q=anna_{tag}")).EnumerateArray().ToArray();
        found.Single().GetProperty("relation").GetString().ShouldBe("None");
        await PostAsync(boris, "/api/v1/social/requests", new { nickname = $"anna_{tag}" });
        (await boris.PostAsJsonAsync("/api/v1/social/requests", new { nickname = $"anna_{tag}" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await GetAsync(anna, "/api/v1/social/badge")).GetProperty("incoming").GetInt32().ShouldBe(1);
        Guid requestId = (await GetAsync(anna, "/api/v1/social/requests")).GetProperty("incoming")[0].GetProperty("id").GetGuid();
        (await anna.PostAsync($"/api/v1/social/requests/{requestId}/accept", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();

        JsonElement borisAsFriend = (await GetAsync(anna, "/api/v1/social/friends"))[0];
        Guid borisId = borisAsFriend.GetProperty("userId").GetGuid();
        borisAsFriend.GetProperty("nickname").GetString().ShouldBe($"boris_{tag}");
        borisAsFriend.GetProperty("canTreat").GetBoolean().ShouldBeFalse(); // питомца ещё нет

        // Помахать — раз в день.
        await PostAsync(anna, $"/api/v1/social/friends/{borisId}/wave", new { });
        (await anna.PostAsJsonAsync($"/api/v1/social/friends/{borisId}/wave", new { }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Угостить можно, когда у друга есть питомец.
        (await anna.PostAsJsonAsync($"/api/v1/social/friends/{borisId}/treat", new { }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        int treats = (await PostAsync(boris, "/api/v1/pet", new { species = "Corgi", palette = "red", name = "Бублик" })).GetProperty("treats").GetInt32();
        (await PostAsync(anna, $"/api/v1/social/friends/{borisId}/treat", new { })).GetProperty("message").GetString()!.ShouldContain("Бублик");
        (await GetAsync(boris, "/api/v1/pet")).GetProperty("pet").GetProperty("treats").GetInt32().ShouldBe(treats + 1);

        // Напомнить: уведомление и одно письмо.
        await PostAsync(anna, $"/api/v1/social/friends/{borisId}/nudge", new { });
        factory.Mail.To(borisEmail).ShouldContain(m => m.Subject.Contains($"anna_{tag}"));

        JsonElement[] notes = (await GetAsync(boris, "/api/v1/social/notifications")).EnumerateArray().ToArray();
        notes.Select(n => n.GetProperty("kind").GetString()).ShouldBe(["Nudge", "Treat", "Wave", "FriendAccepted"]);
        (await GetAsync(boris, "/api/v1/social/badge")).GetProperty("unread").GetInt32().ShouldBe(4);
        (await boris.PostAsync("/api/v1/social/notifications/read", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(boris, "/api/v1/social/badge")).GetProperty("unread").GetInt32().ShouldBe(0);

        // В гостях: питомец с вещами комнаты и статистика.
        JsonElement visit = await GetAsync(anna, $"/api/v1/social/friends/{borisId}");
        visit.GetProperty("friend").GetProperty("pet").GetProperty("name").GetString().ShouldBe("Бублик");
        visit.GetProperty("stats").ValueKind.ShouldBe(JsonValueKind.Object);

        // Лента: «теперь друзья» и реакция.
        JsonElement[] feed = (await GetAsync(anna, "/api/v1/social/feed")).EnumerateArray().ToArray();
        JsonElement borisNews = feed.First(i => i.GetProperty("userId").GetGuid() == borisId);
        borisNews.GetProperty("kind").GetString().ShouldBe("NewFriend");
        (await anna.PutAsJsonAsync($"/api/v1/social/feed/{borisNews.GetProperty("id").GetGuid()}/reaction", new { emoji = "🔥" }, Ct)).IsSuccessStatusCode.ShouldBeTrue();
        (await anna.PutAsJsonAsync($"/api/v1/social/feed/{borisNews.GetProperty("id").GetGuid()}/reaction", new { emoji = "💩" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetAsync(boris, "/api/v1/social/notifications"))[0].GetProperty("text").GetString().ShouldBe("🔥");

        // Приглашение: новичок Клео приходит по ссылке Анны — оба получают медальон дружбы.
        await PostAsync(anna, "/api/v1/pet", new { species = "Cat", palette = "ginger", name = "Мурка" });
        (await GetAsync(anna, "/api/v1/pet")).GetProperty("pet").GetProperty("accessories").EnumerateArray().Select(a => a.GetString()).ShouldNotContain("friends");
        (await GetAsync(cleo, "/api/v1/social/me")).GetProperty("canAcceptInvite").GetBoolean().ShouldBeTrue();
        await PostAsync(cleo, "/api/v1/social/invites/accept", new { nickname = $"anna_{tag}" });
        (await cleo.PostAsJsonAsync("/api/v1/social/invites/accept", new { nickname = $"boris_{tag}" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetAsync(anna, "/api/v1/pet")).GetProperty("pet").GetProperty("accessories").EnumerateArray().Select(a => a.GetString()).ShouldContain("friends");
        (await GetAsync(anna, "/api/v1/social/me")).GetProperty("invited").GetInt32().ShouldBe(1);
        (await GetAsync(anna, "/api/v1/social/friends")).GetArrayLength().ShouldBe(2);

        // Блокировка: дружба пропадает, найти нельзя.
        Guid cleoId = (await GetAsync(anna, "/api/v1/social/friends")).EnumerateArray().Select(f => f.GetProperty("userId").GetGuid()).Single(id => id != borisId);
        (await anna.PostAsync($"/api/v1/social/blocks/{cleoId}", null, Ct)).IsSuccessStatusCode.ShouldBeTrue();
        (await GetAsync(cleo, "/api/v1/social/friends")).GetArrayLength().ShouldBe(0);
        (await cleo.GetAsync($"/api/v1/social/users/anna_{tag}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(anna, "/api/v1/social/blocks")).GetArrayLength().ShouldBe(1);

        // Удалить из друзей.
        (await anna.DeleteAsync($"/api/v1/social/friends/{borisId}", Ct)).IsSuccessStatusCode.ShouldBeTrue();
        (await GetAsync(boris, "/api/v1/social/friends")).GetArrayLength().ShouldBe(0);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string url) => await client.GetFromJsonAsync<JsonElement>(url, Ct);

    private static async Task<JsonElement> PostAsync(HttpClient client, string url, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(url, body, Ct);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> PutAsync(HttpClient client, string url, object body)
    {
        HttpResponseMessage response = await client.PutAsJsonAsync(url, body, Ct);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<(HttpClient Client, string Email)> UserAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"social-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string token = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, email);
    }
}
