using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Значения многозначных слов: правка в админке (номера значений у слов пользователей пересчитываются) и практика.</summary>
public sealed class SensesFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Sense(string translation, string? example = null, string? exampleTranslation = null) =>
        new { translations = new[] { translation }, partOfSpeech = "Verb", hint = (string?)null, example, exampleTranslation };

    [Fact]
    public async Task Admin_reorders_senses_and_learners_keep_their_meaning()
    {
        factory.SkipIfUnavailable();
        HttpClient user = await UserClientAsync();
        HttpClient admin = await AdminClientAsync();
        Guid id = (await GetJsonAsync(user, "/api/v1/dictionary/lookup?text=glimmerwick")).GetProperty("items")[0].GetProperty("id").GetGuid();

        object glow = Sense("мерцать", "The old lamp glimmerwicks in the dark.", "Старая лампа мерцает в темноте.");
        object cheat = Sense("обманывать", "He glimmerwicked his partner.", "Он обманул своего партнёра.");
        (await admin.PutAsJsonAsync($"/api/v1/admin/lexemes/{id}/senses", new { senses = new[] { glow, cheat } }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        JsonElement added = await PostJsonAsync(user, "/api/v1/my-words", new { lexemeId = id, sense = 1 });
        added.GetProperty("translations")[0].GetString().ShouldBe("обманывать");

        // Администратор поставил «обманывать» первым — у ученика это значение теперь под номером 0.
        HttpResponseMessage saved = await admin.PutAsJsonAsync($"/api/v1/admin/lexemes/{id}/senses", new { senses = new[] { cheat, glow } }, Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));
        JsonElement word = await GetJsonAsync(user, $"/api/v1/my-words/{added.GetProperty("id").GetGuid()}");
        word.GetProperty("sense").GetInt32().ShouldBe(0);
        (await GetJsonAsync(user, "/api/v1/dictionary/lookup?text=glimmerwick")).GetProperty("items")[0]
            .GetProperty("mySenses").EnumerateArray().Select(s => s.GetInt32()).ShouldBe([0]);

        // Практика: раунды по словам с примерами у двух значений.
        JsonElement rounds = await GetJsonAsync(user, "/api/v1/practice/senses?count=20");
        JsonElement[] mine = rounds.EnumerateArray().Where(r => r.GetProperty("word").GetString() == "glimmerwick").ToArray();
        mine.ShouldNotBeEmpty();
        foreach (JsonElement round in mine)
        {
            int correct = round.GetProperty("correct").GetInt32();
            if (round.GetProperty("kind").GetString() == "Meaning")
            {
                string sentence = round.GetProperty("sentence").GetString()!;
                round.GetProperty("highlight").GetString().ShouldNotBeNullOrEmpty();
                string answer = round.GetProperty("options")[correct].GetString()!;
                (sentence.Contains("lamp") ? "мерцать" : "обманывать").ShouldBe(answer);
            }
            else
            {
                string meaning = round.GetProperty("meaning").GetString()!;
                string answer = round.GetProperty("options")[correct].GetString()!;
                answer.ShouldContain(meaning == "мерцать" ? "lamp" : "partner");
            }
        }
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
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
        string email = $"senses-{Guid.NewGuid():N}@example.com";
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }
}
