using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>«Найди ошибку»: раунд под уровень и банк заданий в админке.</summary>
public sealed class FindErrorFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Round_is_built_around_the_level()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await ClientAsync(admin: false);

        JsonElement round = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/find-error", Ct);
        round.GetProperty("level").GetString().ShouldBe("A2"); // теста не было
        round.GetProperty("levelFromTest").GetBoolean().ShouldBeFalse();
        JsonElement[] items = round.GetProperty("items").EnumerateArray().ToArray();
        items.Length.ShouldBe(10);
        foreach (JsonElement item in items)
        {
            int start = item.GetProperty("errorStart").GetInt32();
            int length = item.GetProperty("errorLength").GetInt32();
            length.ShouldBeGreaterThan(0);
            (start + length).ShouldBeLessThanOrEqualTo(item.GetProperty("tokens").GetArrayLength());
        }

        items.Count(i => i.GetProperty("level").GetString() == "A2").ShouldBeGreaterThanOrEqualTo(6);
        items.Select(i => i.GetProperty("level").GetString()).ShouldAllBe(l => l == "A1" || l == "A2" || l == "B1");

        JsonElement c1 = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/find-error?level=C1&count=5", Ct);
        c1.GetProperty("level").GetString().ShouldBe("C1");
        c1.GetProperty("items").GetArrayLength().ShouldBe(5);
    }

    [Fact]
    public async Task Admin_adds_checks_and_removes_sentences()
    {
        factory.SkipIfUnavailable();
        HttpClient admin = await ClientAsync(admin: true);
        string wrong = $"My cat like fish number {Guid.NewGuid():N}.";
        string correct = wrong.Replace("like", "likes");

        // Слово только добавлено — на что нажимать? Не сохраняем.
        HttpResponseMessage bad = await admin.PostAsJsonAsync("/api/v1/admin/error-sentences",
            new { level = "A1", category = "Present Simple", wrong = "She going home.", correct = "She is going home.", explanation = "Нужен is." }, Ct);
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        HttpResponseMessage created = await admin.PostAsJsonAsync("/api/v1/admin/error-sentences",
            new { level = "A1", category = "Present Simple", wrong, correct, explanation = "he/she/it — likes.", topicSlug = (string?)null }, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement sentence = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        sentence.GetProperty("errorStart").GetInt32().ShouldBe(2);
        sentence.GetProperty("fix").GetString().ShouldBe("likes");

        (await admin.PostAsJsonAsync("/api/v1/admin/error-sentences",
            new { level = "A1", category = "Present Simple", wrong, correct, explanation = "дубль" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        JsonElement levels = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/error-sentences/levels", Ct);
        levels.EnumerateArray().First(l => l.GetProperty("level").GetString() == "B1").GetProperty("count").GetInt32().ShouldBeGreaterThan(20);

        string id = sentence.GetProperty("id").GetString()!;
        (await admin.DeleteAsync($"/api/v1/admin/error-sentences/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        HttpClient user = await ClientAsync(admin: false);
        (await user.GetAsync("/api/v1/admin/error-sentences", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> ClientAsync(bool admin)
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        object body = admin
            ? new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }
            : new { email = $"find-{Guid.NewGuid():N}@example.com", password = "secret123" };
        HttpResponseMessage response = await client.PostAsJsonAsync(admin ? "/api/v1/auth/login" : "/api/v1/auth/register", body, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string token = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
