using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>«Уже знаю» на знакомстве с новым словом: слово выучено, вместо него — другое новое, норма дня не тратится.</summary>
public sealed class KnownWordTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Known_word_is_replaced_by_another_new_word_and_marked_learned()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();
        (await client.PutAsJsonAsync(
                "/api/v1/me/settings", new { interfaceLanguage = "Ru", goals = Array.Empty<string>(), dailyNewWords = 1, dailyReviews = 100, autoAddWords = false }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var ids = new Dictionary<string, Guid>();
        foreach (string text in new[] { "passport", "luggage" })
        {
            JsonElement lexeme = (await GetJsonAsync(client, "/api/v1/lexemes?search=" + text)).GetProperty("items")
                .EnumerateArray().First(i => i.GetProperty("text").GetString() == text);
            ids[text] = (await PostJsonAsync(client, "/api/v1/my-words", new { lexemeId = lexeme.GetProperty("id").GetGuid() })).GetProperty("id").GetGuid();
        }

        Guid sessionId = (await PostJsonAsync(client, "/api/v1/sessions", new { })).GetProperty("id").GetGuid();
        JsonElement task = (await GetJsonAsync(client, $"/api/v1/sessions/{sessionId}/next")).GetProperty("task");
        task.GetProperty("kind").GetString().ShouldBe("Introduce");
        string first = task.GetProperty("word").GetProperty("text").GetString()!;

        JsonElement step = await PostJsonAsync(client, $"/api/v1/sessions/{sessionId}/known", new { taskId = task.GetProperty("taskId").GetGuid() });

        step.GetProperty("finished").GetBoolean().ShouldBeFalse();
        JsonElement next = step.GetProperty("task");
        next.GetProperty("kind").GetString().ShouldBe("Introduce");
        string second = next.GetProperty("word").GetProperty("text").GetString()!;
        second.ShouldNotBe(first);
        step.GetProperty("stats").GetProperty("answered").GetInt32().ShouldBe(0);

        JsonElement progress = await GetJsonAsync(client, "/api/v1/my-words/progress");
        progress.EnumerateArray().Single(p => p.GetProperty("userWordId").GetGuid() == ids[first]).GetProperty("stage").GetString().ShouldBe("Active");

        // Старое задание уже неактуально.
        (await client.PostAsJsonAsync($"/api/v1/sessions/{sessionId}/known", new { taskId = task.GetProperty("taskId").GetGuid() }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // После знакомства — проверка; на ней «Уже знаю» нельзя.
        await PostJsonAsync(client, $"/api/v1/sessions/{sessionId}/answers", new
        {
            attemptId = Guid.NewGuid(), taskId = next.GetProperty("taskId").GetGuid(), answer = "", usedHint = false, elapsedMs = 3000,
        });
        JsonElement check = (await GetJsonAsync(client, $"/api/v1/sessions/{sessionId}/next")).GetProperty("task");
        check.GetProperty("kind").GetString().ShouldNotBe("Introduce");
        (await client.PostAsJsonAsync($"/api/v1/sessions/{sessionId}/known", new { taskId = check.GetProperty("taskId").GetGuid() }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Known_word_without_replacement_finishes_session()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();
        (await client.PutAsJsonAsync(
                "/api/v1/me/settings", new { interfaceLanguage = "Ru", goals = Array.Empty<string>(), dailyNewWords = 5, dailyReviews = 100, autoAddWords = false }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement lexeme = (await GetJsonAsync(client, "/api/v1/lexemes?search=receipt")).GetProperty("items")
            .EnumerateArray().First(i => i.GetProperty("text").GetString() == "receipt");
        await PostJsonAsync(client, "/api/v1/my-words", new { lexemeId = lexeme.GetProperty("id").GetGuid() });

        Guid sessionId = (await PostJsonAsync(client, "/api/v1/sessions", new { })).GetProperty("id").GetGuid();
        JsonElement task = (await GetJsonAsync(client, $"/api/v1/sessions/{sessionId}/next")).GetProperty("task");
        JsonElement step = await PostJsonAsync(client, $"/api/v1/sessions/{sessionId}/known", new { taskId = task.GetProperty("taskId").GetGuid() });

        step.GetProperty("finished").GetBoolean().ShouldBeTrue();
        (await GetJsonAsync(client, "/api/v1/learning/today")).GetProperty("toStudyNow").GetInt32().ShouldBe(0);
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

    private async Task<HttpClient> UserClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"known-{Guid.NewGuid():N}@example.com";
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }
}
