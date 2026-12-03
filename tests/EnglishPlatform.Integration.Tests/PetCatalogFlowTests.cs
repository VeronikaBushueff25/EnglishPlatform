using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Каталог питомцев в админке: новый окрас доступен пользователям; смена зверька сохраняет прогресс.</summary>
public sealed class PetCatalogFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_adds_a_palette_and_user_switches_to_another_animal_keeping_progress()
    {
        factory.SkipIfUnavailable();
        HttpClient admin = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        HttpClient user = await RegisterAsync();

        (await user.GetAsync("/api/v1/admin/pets/catalog", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        JsonNode catalog = (await admin.GetFromJsonAsync<JsonNode>("/api/v1/admin/pets/catalog", Ct))!;
        JsonArray hamster = catalog["species"]!.AsArray().Single(s => s!["species"]!.GetValue<string>() == "Hamster")!["palettes"]!.AsArray();
        string key = $"t{Guid.NewGuid():N}"[..12];
        JsonObject mint = hamster[0]!.DeepClone().AsObject();
        mint["key"] = key;
        mint["label"] = "Мятный";
        mint["colors"]!["fur"] = "#7FD8BE";
        hamster.Add(mint);

        try
        {
            // Плохой цвет не сохранится.
            JsonNode broken = catalog.DeepClone();
            broken["species"]!.AsArray().Single(s => s!["species"]!.GetValue<string>() == "Hamster")!["palettes"]!.AsArray()[^1]!["colors"]!["fur"] = "зелёный";
            (await admin.PutAsJsonAsync("/api/v1/admin/pets/catalog", broken, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

            HttpResponseMessage saved = await admin.PutAsJsonAsync("/api/v1/admin/pets/catalog", catalog, Ct);
            saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));

            JsonElement forUser = await user.GetFromJsonAsync<JsonElement>("/api/v1/pet/catalog", Ct);
            forUser.GetProperty("species").EnumerateArray().Single(s => s.GetProperty("species").GetString() == "Hamster")
                .GetProperty("palettes").EnumerateArray().ShouldContain(p => p.GetProperty("key").GetString() == key);

            JsonElement pet = await SendAsync(user, HttpMethod.Post, "/api/v1/pet", new { species = "Cat", palette = "ginger", name = "Пушок" });
            pet.GetProperty("decor").EnumerateArray().First().GetProperty("label").GetString().ShouldNotBeNullOrEmpty();
            await SendAsync(user, HttpMethod.Post, "/api/v1/pet/feed", new { });

            (await user.PutAsJsonAsync("/api/v1/pet/species", new { species = "Corgi", palette = "ginger" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            JsonElement hamsterPet = await SendAsync(user, HttpMethod.Put, "/api/v1/pet/species", new { species = "Hamster", palette = key });
            hamsterPet.GetProperty("species").GetString().ShouldBe("Hamster");
            hamsterPet.GetProperty("palette").GetString().ShouldBe(key);
            hamsterPet.GetProperty("name").GetString().ShouldBe("Пушок");
            hamsterPet.GetProperty("treats").GetInt32().ShouldBe(2); // угощения те же

            JsonElement stats = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/pets/stats", Ct);
            stats.GetProperty("species").EnumerateArray().Single(s => s.GetProperty("species").GetString() == "Hamster")
                .GetProperty("palettes").EnumerateArray().ShouldContain(p => p.GetProperty("key").GetString() == key);
        }
        finally
        {
            (await admin.DeleteAsync("/api/v1/admin/pets/catalog", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    private static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string url, object body)
    {
        HttpResponseMessage response = await client.SendAsync(new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"{method} {url}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<HttpClient> RegisterAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"petcat-{Guid.NewGuid():N}@example.com";
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString());
        return client;
    }
}
