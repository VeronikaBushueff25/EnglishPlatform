using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Plus: включение администратором, промокоды, бесплатные лимиты и функции только для Plus.</summary>
public sealed class PlusFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Srt = "1\n00:00:01,000 --> 00:00:03,000\nWe need a warrant to search the warehouse.\n\n2\n00:00:04,000 --> 00:00:06,000\nThe suspect has an alibi.\n";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_grants_and_cancels_plus_and_it_shows_in_profile_and_user_list()
    {
        factory.SkipIfUnavailable();
        HttpClient admin = await AdminClientAsync();
        (HttpClient user, Guid userId, string email) = await UserClientAsync();

        (await GetJsonAsync(user, "/api/v1/me")).GetProperty("plan").GetString().ShouldBe("Free");
        (await user.PostAsJsonAsync($"/api/v1/admin/plus/users/{userId}/grant", new { months = 1 }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await admin.PostAsJsonAsync($"/api/v1/admin/plus/users/{userId}/grant", new { months = 0, days = 0 }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        JsonElement granted = await PostJsonAsync(admin, $"/api/v1/admin/plus/users/{userId}/grant", new { months = 1, note = "Boosty, 299 ₽" });
        granted.GetProperty("active").GetBoolean().ShouldBeTrue();
        granted.GetProperty("history")[0].GetProperty("note").GetString().ShouldBe("Boosty, 299 ₽");

        JsonElement me = await GetJsonAsync(user, "/api/v1/me");
        me.GetProperty("plan").GetString().ShouldBe("Plus");
        me.GetProperty("plusUntil").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddDays(27));

        JsonElement listed = await GetJsonAsync(admin, $"/api/v1/admin/users?search={Uri.EscapeDataString(email)}&filter=plus");
        listed.GetProperty("items").GetArrayLength().ShouldBe(1);
        listed.GetProperty("items")[0].GetProperty("plusUntil").ValueKind.ShouldBe(JsonValueKind.String);

        JsonElement cancelled = await PostJsonAsync(admin, $"/api/v1/admin/plus/users/{userId}/cancel", new { note = "возврат" });
        cancelled.GetProperty("active").GetBoolean().ShouldBeFalse();
        cancelled.GetProperty("history").GetArrayLength().ShouldBe(2);
        (await GetJsonAsync(user, "/api/v1/me")).GetProperty("plan").GetString().ShouldBe("Free");
    }

    [Fact]
    public async Task Promo_code_gives_plus_once_per_user_and_runs_out()
    {
        factory.SkipIfUnavailable();
        HttpClient admin = await AdminClientAsync();
        string code = "IT" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        JsonElement promo = await PostJsonAsync(admin, "/api/v1/admin/plus/promo-codes", new { code, days = 14, maxUses = 1 });
        promo.GetProperty("code").GetString().ShouldBe(code);
        (await admin.PostAsJsonAsync("/api/v1/admin/plus/promo-codes", new { code, days = 14, maxUses = 1 }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonElement generated = await PostJsonAsync(admin, "/api/v1/admin/plus/promo-codes", new { days = 7, maxUses = 5 });
        generated.GetProperty("code").GetString()!.Length.ShouldBe(8);

        (HttpClient first, _, _) = await UserClientAsync();
        (await first.PostAsJsonAsync("/api/v1/me/plus/promo", new { code = "NOPE-NOPE" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement redeemed = await PostJsonAsync(first, "/api/v1/me/plus/promo", new { code = code.ToLowerInvariant() });
        redeemed.GetProperty("days").GetInt32().ShouldBe(14);
        (await GetJsonAsync(first, "/api/v1/me")).GetProperty("plan").GetString().ShouldBe("Plus");
        (await first.PostAsJsonAsync("/api/v1/me/plus/promo", new { code }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (HttpClient second, _, _) = await UserClientAsync();
        (await second.PostAsJsonAsync("/api/v1/me/plus/promo", new { code }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict); // кончился
    }

    [Fact]
    public async Task Free_user_gets_two_subtitle_analyses_a_month_and_plus_is_unlimited()
    {
        factory.SkipIfUnavailable();
        (HttpClient user, Guid userId, _) = await UserClientAsync();

        (await PostJsonAsync(user, "/api/v1/practice/subtitles/analyze", new { text = Srt })).GetProperty("total").GetInt32().ShouldBeGreaterThan(0);
        (await PostJsonAsync(user, "/api/v1/practice/subtitles/analyze", new { text = Srt, level = "C1" })).GetProperty("level").GetString().ShouldBe("C1"); // тот же файл — не считается
        await PostJsonAsync(user, "/api/v1/practice/subtitles/analyze", new { text = Srt + "\n3\n00:00:07,000 --> 00:00:08,000\nCall the lawyer.\n" });

        HttpResponseMessage third = await user.PostAsJsonAsync("/api/v1/practice/subtitles/analyze", new { text = "1\n00:00:01,000 --> 00:00:02,000\nAnother episode begins.\n" }, Ct);
        third.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await third.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString().ShouldBe("plus.required");

        JsonElement limits = await GetJsonAsync(user, "/api/v1/plus/limits");
        limits.GetProperty("plus").GetBoolean().ShouldBeFalse();
        limits.GetProperty("subtitles").GetProperty("used").GetInt32().ShouldBe(2);
        limits.GetProperty("subtitles").GetProperty("limit").GetInt32().ShouldBe(2);

        await PostJsonAsync(await AdminClientAsync(), $"/api/v1/admin/plus/users/{userId}/grant", new { months = 1 });
        await PostJsonAsync(user, "/api/v1/practice/subtitles/analyze", new { text = "1\n00:00:01,000 --> 00:00:02,000\nAnother episode begins.\n" });
        (await GetJsonAsync(user, "/api/v1/plus/limits")).GetProperty("plus").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Own_texts_are_private_limited_without_plus_and_get_a_level()
    {
        factory.SkipIfUnavailable();
        (HttpClient user, _, _) = await UserClientAsync();
        var ids = new List<Guid>();
        for (int i = 0; i < 3; i++)
        {
            JsonElement created = await PostJsonAsync(user, "/api/v1/reading/my-texts", new { title = $"Note {i}", body = "The cat is on the table. I like my cat very much." });
            created.GetProperty("own").GetBoolean().ShouldBeTrue();
            created.GetProperty("level").GetString().ShouldBe("A1");
            ids.Add(created.GetProperty("id").GetGuid());
        }

        // Удаление лимит не возвращает.
        (await user.DeleteAsync($"/api/v1/reading/my-texts/{ids[0]}", Ct)).IsSuccessStatusCode.ShouldBeTrue();
        HttpResponseMessage fourth = await user.PostAsJsonAsync("/api/v1/reading/my-texts", new { title = "Four", body = "Hello there." }, Ct);
        fourth.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        JsonElement mine = await GetJsonAsync(user, "/api/v1/reading/my-texts");
        mine.GetArrayLength().ShouldBe(2);
        (await GetJsonAsync(user, $"/api/v1/reading/texts/{ids[1]}")).GetProperty("title").GetString().ShouldBe("Note 1");
        (await PostJsonAsync(user, $"/api/v1/reading/texts/{ids[1]}/read", new { })).GetProperty("firstTime").GetBoolean().ShouldBeTrue();

        // Чужой текст не виден ни другому пользователю, ни администратору, и в библиотеку не попадает.
        (HttpClient other, _, _) = await UserClientAsync();
        (await other.GetAsync($"/api/v1/reading/texts/{ids[1]}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await other.DeleteAsync($"/api/v1/reading/my-texts/{ids[1]}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        HttpClient admin = await AdminClientAsync();
        (await admin.GetAsync($"/api/v1/admin/reading-texts/{ids[1]}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        JsonElement library = await GetJsonAsync(admin, "/api/v1/admin/reading-texts?pageSize=100");
        library.GetProperty("items").EnumerateArray().ShouldNotContain(t => t.GetProperty("id").GetGuid() == ids[1]);
    }

    [Fact]
    public async Task Phrase_gloss_is_for_plus()
    {
        factory.SkipIfUnavailable();
        (HttpClient user, Guid userId, _) = await UserClientAsync();
        (await user.PostAsJsonAsync("/api/v1/reading/gloss", new { text = "The cats are sleeping." }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await PostJsonAsync(await AdminClientAsync(), $"/api/v1/admin/plus/users/{userId}/grant", new { months = 0, days = 3 });
        JsonElement gloss = await PostJsonAsync(user, "/api/v1/reading/gloss", new { text = "The cats are sleeping." });
        gloss.GetProperty("words").EnumerateArray().Select(w => w.GetProperty("text").GetString()).ShouldBe(["The", "cats", "are", "sleeping"]);
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        HttpResponseMessage response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"GET {url}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> PostJsonAsync(HttpClient client, string url, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(url, body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"POST {url}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<(HttpClient Client, Guid UserId, string Email)> UserClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"plus-{Guid.NewGuid():N}@example.com";
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        Guid id = (await GetJsonAsync(client, "/api/v1/me")).GetProperty("id").GetGuid();
        return (client, id, email);
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }
}
