using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Озвучка на сервере (с подменённым синтезатором) и выбор акцента в профиле.</summary>
public sealed class SpeechFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Speech_is_served_as_cacheable_audio_without_login()
    {
        factory.SkipIfUnavailable();
        HttpClient anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        HttpResponseMessage audio = await anonymous.GetAsync("/api/v1/speech?text=house&accent=american", Ct);
        audio.StatusCode.ShouldBe(HttpStatusCode.OK);
        audio.Content.Headers.ContentType!.MediaType.ShouldBe("audio/wav");
        audio.Headers.CacheControl!.MaxAge.ShouldNotBeNull();
        (await audio.Content.ReadAsStringAsync(Ct)).ShouldContain("en_US-ljspeech-medium");

        (await (await anonymous.GetAsync("/api/v1/speech?text=house", Ct)).Content.ReadAsStringAsync(Ct)).ShouldContain("en_GB-cori-medium");
        (await anonymous.GetAsync("/api/v1/speech?text=%20%20", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Accent_is_saved_in_the_profile()
    {
        factory.SkipIfUnavailable();
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        HttpResponseMessage registered = await client.PostAsJsonAsync("/api/v1/auth/register", new { email = $"acc-{Guid.NewGuid():N}@example.com", password = "secret123" }, Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await registered.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString());

        JsonElement me = await client.GetFromJsonAsync<JsonElement>("/api/v1/me", Ct);
        me.GetProperty("settings").GetProperty("accent").GetString().ShouldBe("British");

        HttpResponseMessage saved = await client.PutAsJsonAsync("/api/v1/me/settings",
            new { interfaceLanguage = "Ru", goals = Array.Empty<string>(), dailyNewWords = 10, dailyReviews = 100, accent = "American" }, Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetFromJsonAsync<JsonElement>("/api/v1/me", Ct)).GetProperty("settings").GetProperty("accent").GetString().ShouldBe("American");
    }
}
