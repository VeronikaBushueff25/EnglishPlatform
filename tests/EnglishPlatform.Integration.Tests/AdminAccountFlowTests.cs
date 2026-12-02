using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Блокировка пользователей и статус поддержки в админке, «запомнить меня», ручная смена этапа слов.</summary>
public sealed class AdminAccountFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "secret123";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_blocks_and_unblocks_a_user_and_sees_supporters()
    {
        factory.SkipIfUnavailable();
        (HttpClient user, string email, string userId) = await RegisterAsync();
        (await user.PostAsync("/api/v1/me/supporter", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        HttpClient admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        JsonElement found = await FindAsync(admin, email);
        found.GetProperty("isSupporter").GetBoolean().ShouldBeTrue();
        found.GetProperty("isBlocked").GetBoolean().ShouldBeFalse();
        (await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/users?filter=supporters&pageSize=100", Ct)).GetProperty("items")
            .EnumerateArray().ShouldContain(u => u.GetProperty("email").GetString() == email);

        (await admin.PutAsJsonAsync($"/api/v1/admin/users/{userId}/blocked", new { blocked = true }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FindAsync(admin, email)).GetProperty("isBlocked").GetBoolean().ShouldBeTrue();
        // Сессии закрыты, войти нельзя — с понятным сообщением.
        (await user.PostAsync("/api/v1/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        HttpResponseMessage blocked = await NewClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, Ct);
        blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await blocked.Content.ReadAsStringAsync(Ct)).ShouldContain("заблокирован");
        // С неверным паролем — обычный ответ: блокировка не выдаёт, что аккаунт существует.
        (await NewClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = "wrong-pass9" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/users?filter=blocked&pageSize=100", Ct)).GetProperty("items")
            .EnumerateArray().ShouldContain(u => u.GetProperty("email").GetString() == email);

        (await admin.PutAsJsonAsync($"/api/v1/admin/users/{userId}/blocked", new { blocked = false }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NewClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Себя и администраторов не блокируем.
        JsonElement me = await FindAsync(admin, ApiFactory.AdminEmail);
        (await admin.PutAsJsonAsync($"/api/v1/admin/users/{me.GetProperty("id").GetString()}/blocked", new { blocked = true }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Remember_me_decides_whether_the_cookie_outlives_the_browser()
    {
        factory.SkipIfUnavailable();
        (_, string email, _) = await RegisterAsync();

        HttpResponseMessage remembered = await NewClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, rememberMe = true }, Ct);
        Cookie(remembered).ShouldContain("expires=", Case.Insensitive);

        HttpClient browser = NewClient();
        HttpResponseMessage session = await browser.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, rememberMe = false }, Ct);
        session.StatusCode.ShouldBe(HttpStatusCode.OK);
        Cookie(session).ShouldNotContain("expires=", Case.Insensitive);
        // После обновления токена выбор сохраняется.
        HttpResponseMessage refreshed = await browser.PostAsync("/api/v1/auth/refresh", null, Ct);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        Cookie(refreshed).ShouldNotContain("expires=", Case.Insensitive);
    }

    [Fact]
    public async Task Words_can_be_moved_to_any_stage()
    {
        factory.SkipIfUnavailable();
        (HttpClient user, _, _) = await RegisterAsync();
        var ids = new List<string>();
        foreach (string text in new[] { "passport", "luggage" })
        {
            JsonElement lexeme = (await user.GetFromJsonAsync<JsonElement>("/api/v1/lexemes?search=" + text, Ct)).GetProperty("items")
                .EnumerateArray().First(i => i.GetProperty("text").GetString() == text);
            HttpResponseMessage added = await user.PostAsJsonAsync("/api/v1/my-words", new { lexemeId = lexeme.GetProperty("id").GetGuid() }, Ct);
            added.StatusCode.ShouldBe(HttpStatusCode.OK);
            ids.Add((await added.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetString()!);
        }

        foreach (string stage in new[] { "Active", "Passive", "Learning", "New" })
        {
            HttpResponseMessage set = await user.PutAsJsonAsync("/api/v1/my-words/stage", new { ids, stage }, Ct);
            set.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await set.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("updated").GetInt32().ShouldBe(2);
            JsonElement[] progress = (await user.GetFromJsonAsync<JsonElement>("/api/v1/my-words/progress", Ct)).EnumerateArray().ToArray();
            foreach (string id in ids)
            {
                progress.Single(p => p.GetProperty("userWordId").GetString() == id).GetProperty("stage").GetString().ShouldBe(stage);
            }
        }

        // Чужие и несуществующие слова не трогаются; неизвестный этап — ошибка.
        (await (await user.PutAsJsonAsync("/api/v1/my-words/stage", new { ids = new[] { Guid.NewGuid() }, stage = "Active" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("updated").GetInt32().ShouldBe(0);
        (await user.PutAsJsonAsync("/api/v1/my-words/stage", new { ids, stage = "Expert" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? values) ? values.First(v => v.StartsWith("ep_refresh=", StringComparison.Ordinal)) : string.Empty;

    private static async Task<JsonElement> FindAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/users?search=" + Uri.EscapeDataString(email), Ct)).GetProperty("items")
            .EnumerateArray().Single(u => u.GetProperty("email").GetString() == email);

    private HttpClient NewClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });

    private async Task<(HttpClient Client, string Email, string Id)> RegisterAsync()
    {
        HttpClient client = NewClient();
        string email = $"acc-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement auth = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return (client, email, auth.GetProperty("user").GetProperty("id").GetString()!);
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        HttpClient client = NewClient();
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString());
        return client;
    }
}
