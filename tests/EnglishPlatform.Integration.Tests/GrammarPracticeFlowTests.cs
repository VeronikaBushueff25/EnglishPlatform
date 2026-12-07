using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Тренировка грамматики: темы с упражнениями, рекомендации, прогресс и смешанная тренировка.</summary>
public sealed class GrammarPracticeFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Practice_updates_progress_and_recommendations()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await ClientAsync();

        JsonElement overview = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/overview", Ct);
        overview.GetProperty("level").GetString().ShouldBe("A2"); // теста уровня не было
        overview.GetProperty("total").GetInt32().ShouldBeGreaterThanOrEqualTo(30);
        overview.GetProperty("started").GetInt32().ShouldBe(0);
        JsonElement[] topics = overview.GetProperty("topics").EnumerateArray().ToArray();
        topics.ShouldAllBe(t => t.GetProperty("exerciseCount").GetInt32() >= 8);
        topics.ShouldAllBe(t => t.GetProperty("section").GetString() != null);
        JsonElement[] recommended = overview.GetProperty("recommended").EnumerateArray().ToArray();
        recommended.Length.ShouldBe(3);
        recommended[0].GetProperty("level").GetString().ShouldBe("A2"); // своего уровня — первыми

        // Тренировка по теме: варианты перемешаны, номер верного указан.
        JsonElement practice = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/topics/past-simple/practice?count=5", Ct);
        JsonElement[] questions = practice.GetProperty("questions").EnumerateArray().ToArray();
        questions.Length.ShouldBe(5);
        foreach (JsonElement q in questions)
        {
            int correct = q.GetProperty("correct").GetInt32();
            correct.ShouldBeInRange(0, q.GetProperty("options").GetArrayLength() - 1);
            q.GetProperty("topicSlug").GetString().ShouldBe("past-simple");
        }

        // Слабый результат — тема «учится» и вернётся завтра; хороший — сила растёт.
        JsonElement[] weak = await SubmitAsync(client, ("past-simple", 2, 8));
        weak[0].GetProperty("status").GetString().ShouldBe("Learning");
        weak[0].GetProperty("lastScore").GetInt32().ShouldBe(25);

        JsonElement after = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/overview", Ct);
        after.GetProperty("started").GetInt32().ShouldBe(1);
        JsonElement first = after.GetProperty("recommended")[0];
        first.GetProperty("slug").GetString().ShouldBe("past-simple"); // слабую тему советуют закрепить
        first.GetProperty("reason").GetString()!.ShouldContain("25%");

        JsonElement[] good = await SubmitAsync(client, ("past-simple", 8, 8));
        good[0].GetProperty("strength").GetInt32().ShouldBe(1);
        good[0].GetProperty("bestScore").GetInt32().ShouldBe(100);

        JsonElement progress = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/topics/past-simple/progress", Ct);
        progress.GetProperty("attempts").GetInt32().ShouldBe(2);

        // Смешанная тренировка — несколько тем вперемешку.
        JsonElement mix = await client.GetFromJsonAsync<JsonElement>("/api/v1/grammar/practice/mix?count=12", Ct);
        JsonElement[] mixed = mix.GetProperty("questions").EnumerateArray().ToArray();
        mixed.Length.ShouldBe(12);
        mixed.Select(q => q.GetProperty("topicSlug").GetString()).Distinct().Count().ShouldBeGreaterThan(1);

        (await client.PostAsJsonAsync("/api/v1/grammar/practice/results", new { results = new[] { new { slug = "no-such-topic", correct = 1, total = 2 } } }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/v1/grammar/practice/results", new { results = new[] { new { slug = "past-simple", correct = 1, total = 0 } } }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<JsonElement[]> SubmitAsync(HttpClient client, (string Slug, int Correct, int Total) result)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/grammar/practice/results",
            new { results = new[] { new { slug = result.Slug, correct = result.Correct, total = result.Total } } },
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).EnumerateArray().ToArray();
    }

    private async Task<HttpClient> ClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", new { email = $"grammar-{Guid.NewGuid():N}@example.com", password = "secret123" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string token = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
