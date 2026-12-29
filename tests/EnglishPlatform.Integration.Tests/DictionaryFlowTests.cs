using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Внешний словарь: слово попадает в общую базу при первом поиске; «Улучшить мои слова» предлагает правки.</summary>
public sealed class DictionaryFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Polysemous_word_has_senses_and_is_learned_in_the_chosen_one()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();

        JsonElement item = (await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=flarnish")).GetProperty("items")[0];
        JsonElement senses = item.GetProperty("senses");
        senses.GetArrayLength().ShouldBe(2);
        senses[0].GetProperty("translations")[0].GetString().ShouldBe("водить");
        senses[0].GetProperty("example").GetProperty("text").GetString().ShouldBe("He flarnishes a truck.");
        senses[1].GetProperty("hint").GetString().ShouldBe("to manage");
        senses[1].GetProperty("example").GetProperty("translation").GetString().ShouldBe("Она руководит большой компанией.");

        // Встретили в тексте в значении «руководить» — учим только его, пример — предложение из текста.
        HttpResponseMessage added = await client.PostAsJsonAsync("/api/v1/my-words", new
        {
            lexemeId = item.GetProperty("id").GetGuid(),
            sense = 1,
            context = "My aunt flarnishes a bakery downtown.",
        }, Ct);
        added.StatusCode.ShouldBe(HttpStatusCode.OK, await added.Content.ReadAsStringAsync(Ct));
        JsonElement word = await added.Content.ReadFromJsonAsync<JsonElement>(Ct);
        word.GetProperty("translations").EnumerateArray().Select(t => t.GetString()).ShouldBe(["руководить", "управлять"]);
        word.GetProperty("example").GetString().ShouldBe("My aunt flarnishes a bakery downtown.");
        word.GetProperty("sense").GetInt32().ShouldBe(1);

        // Второе значение — отдельным словом (своя карточка); то же значение и «все значения» — уже нельзя.
        Guid lexemeId = item.GetProperty("id").GetGuid();
        (await client.PostAsJsonAsync("/api/v1/my-words", new { lexemeId, sense = 1 }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.PostAsJsonAsync("/api/v1/my-words", new { lexemeId }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.PostAsJsonAsync("/api/v1/my-words", new { lexemeId, sense = 0 }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        JsonElement again = (await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=flarnish")).GetProperty("items")[0];
        again.GetProperty("mySenses").EnumerateArray().Select(s => s.GetInt32()).ShouldBe([0, 1]);

        // В занятии у слова видны другие значения: на знакомстве их можно добавить сразу.
        Guid sessionId = (await PostJsonAsync(client, "/api/v1/sessions", new { })).GetProperty("id").GetGuid();
        JsonElement task = (await GetJsonAsync(client, $"/api/v1/sessions/{sessionId}/next")).GetProperty("task");
        task.GetProperty("kind").GetString().ShouldBe("Introduce");
        JsonElement others = task.GetProperty("word").GetProperty("otherSenses");
        others.GetArrayLength().ShouldBe(1);
        others[0].GetProperty("inDictionary").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Unknown_word_is_imported_once_and_then_found_in_base()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();
        FakeDictionarySource fake = factory.Services.GetRequiredService<FakeDictionarySource>();
        int before = fake.Calls.GetValueOrDefault("serendipity");

        JsonElement first = await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=Serendipity!");
        JsonElement item = first.GetProperty("items")[0];
        item.GetProperty("text").GetString().ShouldBe("serendipity");
        item.GetProperty("transcription").GetString().ShouldBe("ˌserənˈdɪpəti");
        item.GetProperty("translations")[0].GetProperty("text").GetString().ShouldBe("счастливая случайность");
        item.GetProperty("level").GetString().ShouldBe("C1"); // нет в списках CEFR — редкая лексика
        item.GetProperty("examples")[0].GetProperty("translation").GetString().ShouldBe("Встреча с ней была счастливой случайностью.");

        JsonElement second = await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=serendipity");
        second.GetProperty("fromDictionary").GetBoolean().ShouldBeFalse();
        second.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(item.GetProperty("id").GetGuid());
        fake.Calls.GetValueOrDefault("serendipity").ShouldBeLessThanOrEqualTo(before + 1);

        // Слово теперь в общей базе — его можно найти обычным поиском и добавить себе.
        JsonElement search = await GetJsonAsync(client, "/api/v1/lexemes?search=serendipity");
        search.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Word_form_leads_to_lemma_and_parts_of_speech_merge_into_one_entry()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();

        JsonElement overslept = await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=overslept");
        overslept.GetProperty("formOf").GetString().ShouldBe("overslept");
        overslept.GetProperty("items")[0].GetProperty("text").GetString().ShouldBe("oversleep");

        // Две части речи — одна запись: переводы обеих вместе; слова нет в списках CEFR — C1.
        JsonElement quixotic = await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=quixotic");
        quixotic.GetProperty("items").GetArrayLength().ShouldBe(1);
        JsonElement entry = quixotic.GetProperty("items")[0];
        entry.GetProperty("level").GetString().ShouldBe("C1");
        entry.GetProperty("partOfSpeech").GetString().ShouldBe("Adjective");
        entry.GetProperty("translations").EnumerateArray().Select(t => t.GetProperty("text").GetString())
            .ShouldBe(["донкихотский", "мечтательный", "мечтатель"]);
    }

    [Fact]
    public async Task Suggestions_fix_level_type_form_and_fill_gaps()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();
        await PostJsonAsync(client, "/api/v1/my-words", new { text = "overslept", translations = new[] { "проспал" }, level = "B1", type = "Word" });
        await PostJsonAsync(client, "/api/v1/my-words", new { text = "get over", translations = new[] { "пережить" }, level = "B1", type = "Phrase" });
        await PostJsonAsync(client, "/api/v1/my-words", new { text = "mostly", translations = new[] { "в основном" }, level = "B1", type = "Word" });

        JsonElement page = await GetJsonAsync(client, "/api/v1/my-words/suggestions?offset=0&limit=25");
        page.GetProperty("total").GetInt32().ShouldBe(3);
        page.GetProperty("checked").GetInt32().ShouldBe(3);
        Dictionary<string, JsonElement> byText = page.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("text").GetString()!);

        byText["overslept"].GetProperty("suggestedText").GetString().ShouldBe("oversleep");
        byText["overslept"].GetProperty("suggestedTranslations")[0].GetString().ShouldBe("проспать");
        byText["overslept"].GetProperty("suggestedTranscription").GetString().ShouldBe("ˌəʊvəˈsliːp");
        byText["get over"].GetProperty("suggestedType").GetString().ShouldBe("PhrasalVerb");
        byText["mostly"].GetProperty("suggestedLevel").GetString().ShouldBe("A2");

        var items = page.GetProperty("items").EnumerateArray().Select(i => new
        {
            userWordId = i.GetProperty("userWordId").GetGuid(),
            text = i.GetProperty("suggestedText").GetString(),
            type = i.GetProperty("suggestedType").GetString(),
            level = i.GetProperty("suggestedLevel").GetString(),
            transcription = i.GetProperty("suggestedTranscription").GetString(),
            partOfSpeech = i.GetProperty("suggestedPartOfSpeech").GetString(),
            example = i.GetProperty("suggestedExample").GetString(),
            translations = i.TryGetProperty("suggestedTranslations", out JsonElement t) && t.ValueKind == JsonValueKind.Array
                ? t.EnumerateArray().Select(x => x.GetString()).ToArray()
                : null,
        }).ToArray();
        JsonElement applied = await PostJsonAsync(client, "/api/v1/my-words/suggestions/apply", new { items });
        applied.GetProperty("updated").GetInt32().ShouldBe(3);

        JsonElement mine = await GetJsonAsync(client, "/api/v1/my-words?pageSize=50");
        Dictionary<string, JsonElement> words = mine.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("text").GetString()!);
        words.ShouldContainKey("oversleep");
        words["oversleep"].GetProperty("translations")[0].GetString().ShouldBe("проспать");
        words["get over"].GetProperty("type").GetString().ShouldBe("PhrasalVerb");
        words["mostly"].GetProperty("level").GetString().ShouldBe("A2");

        // Повторная проверка — исправлять больше нечего, кроме того, чего нет в словаре.
        JsonElement again = await GetJsonAsync(client, "/api/v1/my-words/suggestions");
        again.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("text").GetString()).ShouldNotContain("mostly");
    }

    [Fact]
    public async Task Word_added_from_text_is_complete_and_has_progress()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();

        Guid lexemeId = (await GetJsonAsync(client, "/api/v1/dictionary/lookup?text=serendipity")).GetProperty("items")[0].GetProperty("id").GetGuid();
        JsonElement word = await PostJsonAsync(client, "/api/v1/my-words", new { lexemeId });
        word.GetProperty("level").GetString().ShouldBe("C1");
        word.GetProperty("transcription").GetString().ShouldNotBeNullOrEmpty();
        word.GetProperty("partOfSpeech").GetString().ShouldBe("Noun");
        word.GetProperty("example").GetString().ShouldBe("Meeting her was pure serendipity.");
        word.GetProperty("exampleTranslation").GetString().ShouldBe("Встреча с ней была счастливой случайностью.");

        JsonElement progress = await GetJsonAsync(client, "/api/v1/my-words/progress");
        JsonElement mine = progress.EnumerateArray().Single(p => p.GetProperty("userWordId").GetGuid() == word.GetProperty("id").GetGuid());
        mine.GetProperty("stage").GetString().ShouldBe("New");
        mine.GetProperty("reviews").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task Topic_is_suggested_by_russian_name_and_its_words_are_loaded_from_the_dictionary()
    {
        factory.SkipIfUnavailable();
        HttpClient client = await UserClientAsync();

        JsonElement suggestions = await GetJsonAsync(client, "/api/v1/topics?search=живот");
        suggestions.EnumerateArray().Select(t => t.GetProperty("slug").GetString()).ShouldContain("animals");
        (await GetJsonAsync(client, "/api/v1/topics?search=ногти")).EnumerateArray().Select(t => t.GetProperty("slug").GetString()).ShouldContain("manicure");

        JsonElement loaded = await PostJsonAsync(client, "/api/v1/topics/load", new { slug = "animals" });
        loaded.GetProperty("name").GetString().ShouldBe("Животные");
        loaded.GetProperty("total").GetInt32().ShouldBeGreaterThanOrEqualTo(3);
        Guid categoryId = loaded.GetProperty("categoryId").GetGuid();

        JsonElement words = await GetJsonAsync(client, $"/api/v1/lexemes?categoryId={categoryId}&pageSize=50");
        string[] texts = words.GetProperty("items").EnumerateArray().Select(w => w.GetProperty("text").GetString()!).ToArray();
        texts.ShouldContain("otter");
        texts.ShouldContain("walrus");
        texts.ShouldNotContain("Lassie");
        texts.ShouldNotContain("xqzwv");
        texts.ShouldNotContain("drop");

        // Только фразы темы: «sea otter» есть, отдельных слов нет.
        await PostJsonAsync(client, "/api/v1/topics/load", new { slug = "animals", type = "Phrase" });
        JsonElement phrases = await GetJsonAsync(client, $"/api/v1/lexemes?categoryId={categoryId}&type=Phrase&pageSize=50");
        string[] phraseTexts = phrases.GetProperty("items").EnumerateArray().Select(w => w.GetProperty("text").GetString()!).ToArray();
        phraseTexts.ShouldContain("sea otter");
        phraseTexts.ShouldNotContain("otter");

        // Всё подгружено — повтор ничего не добавляет.
        JsonElement again = await PostJsonAsync(client, "/api/v1/topics/load", new { slug = "animals" });
        again.GetProperty("added").GetInt32().ShouldBe(0);
        again.GetProperty("hasMore").GetBoolean().ShouldBeFalse();

        // Своя тема по-английски: слова, близкие по смыслу, и тема появляется в подсказках.
        JsonElement custom = await PostJsonAsync(client, "/api/v1/topics/load", new { query = "puppy" });
        custom.GetProperty("slug").GetString().ShouldBe("q-puppy");
        custom.GetProperty("total").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
        (await GetJsonAsync(client, "/api/v1/topics?search=pup")).EnumerateArray().Select(t => t.GetProperty("slug").GetString()).ShouldContain("q-puppy");

        // Непонятная тема по-русски — понятная ошибка.
        HttpResponseMessage unknown = await client.PostAsJsonAsync("/api/v1/topics/load", new { query = "абырвалг" }, Ct);
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Admin_fills_the_base_with_idioms_in_the_background()
    {
        factory.SkipIfUnavailable();
        EnglishPlatform.Vocabulary.Infrastructure.Dictionary.CoreVocabularyImport.Pause = TimeSpan.Zero;
        HttpClient admin = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        JsonElement auth = await (await admin.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());

        // Без уровней слова CEFR не запустить, а идиомы — можно.
        (await admin.PostAsJsonAsync("/api/v1/admin/dictionary/import", new { levels = Array.Empty<string>(), limit = 5 }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/v1/admin/dictionary/import", new { levels = Array.Empty<string>(), limit = 5, type = "Idiom" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);

        JsonElement status = default;
        for (int i = 0; i < 100; i++)
        {
            status = await GetJsonAsync(admin, "/api/v1/admin/dictionary/import");
            if (!status.GetProperty("running").GetBoolean())
            {
                break;
            }

            await Task.Delay(100, Ct);
        }

        status.GetProperty("running").GetBoolean().ShouldBeFalse();
        status.GetProperty("label").GetString().ShouldBe("Идиомы");
        JsonElement idioms = await GetJsonAsync(admin, "/api/v1/lexemes?search=break the ice&type=Idiom");
        idioms.GetProperty("totalCount").GetInt32().ShouldBe(1);
        (await GetJsonAsync(admin, "/api/v1/lexemes?search=ice age")).GetProperty("totalCount").GetInt32().ShouldBe(0);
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
        response.IsSuccessStatusCode.ShouldBeTrue($"POST {url}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<HttpClient> UserClientAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"dict-{Guid.NewGuid():N}@example.com";
        JsonElement auth = await (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }
}
