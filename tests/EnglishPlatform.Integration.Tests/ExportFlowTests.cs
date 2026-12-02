using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Экспорт своих слов: CSV загружается обратно импортом без потерь, Excel — читаемая таблица.</summary>
public sealed class ExportFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Csv_export_can_be_imported_back_and_xlsx_is_a_workbook()
    {
        factory.SkipIfUnavailable();
        HttpClient source = await RegisterAsync();
        const string content = "text;translation;level;type;example;example_translation;note\n" +
                               "serendipity;счастливая случайность | удача;C1;word;It was pure serendipity.;\"Это была чистая случайность; правда.\";из книги\n" +
                               "give up;бросить | сдаться;A2;phrasal verb;Don't give up!;Не сдавайся!;\n";
        (await source.PostAsJsonAsync("/api/v1/my-words/import", new { content }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage csv = await source.GetAsync("/api/v1/my-words/export?format=csv", Ct);
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        csv.Content.Headers.ContentDisposition!.FileNameStar.ShouldEndWith(".csv");
        string exported = await csv.Content.ReadAsStringAsync(Ct);
        exported.ShouldContain("phrasal verb");
        exported.ShouldContain("\"Это была чистая случайность; правда.\"");

        // На другом аккаунте тот же файл импортируется целиком, с переводами, уровнем и типом.
        HttpClient target = await RegisterAsync();
        JsonElement imported = await (await target.PostAsJsonAsync("/api/v1/my-words/import", new { content = exported }, Ct))
            .Content.ReadFromJsonAsync<JsonElement>(Ct);
        imported.GetProperty("added").GetInt32().ShouldBe(2);
        JsonElement words = await target.GetFromJsonAsync<JsonElement>("/api/v1/my-words?pageSize=50", Ct);
        JsonElement giveUp = words.GetProperty("items").EnumerateArray().Single(w => w.GetProperty("text").GetString() == "give up");
        giveUp.GetProperty("type").GetString().ShouldBe("PhrasalVerb");
        giveUp.GetProperty("level").GetString().ShouldBe("A2");
        giveUp.GetProperty("translations").GetArrayLength().ShouldBe(2);

        HttpResponseMessage xlsx = await source.GetAsync("/api/v1/my-words/export?format=xlsx", Ct);
        xlsx.StatusCode.ShouldBe(HttpStatusCode.OK);
        xlsx.Content.Headers.ContentType!.MediaType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        using var zip = new ZipArchive(new MemoryStream(await xlsx.Content.ReadAsByteArrayAsync(Ct)));
        zip.GetEntry("xl/workbook.xml").ShouldNotBeNull();
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open(), Encoding.UTF8);
        string sheet = await reader.ReadToEndAsync(Ct);
        sheet.ShouldContain("serendipity");
        sheet.ShouldContain("фразовый глагол");
        sheet.ShouldContain("ещё не начато");
    }

    private async Task<HttpClient> RegisterAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/register", new { email = $"exp-{Guid.NewGuid():N}@example.com", password = "secret123" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString());
        return client;
    }
}
