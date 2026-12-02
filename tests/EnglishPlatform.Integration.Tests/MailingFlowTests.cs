using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EnglishPlatform.Identity.Infrastructure.Email;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Рассылки администратора: предпросмотр, тест себе, отправка выбранным в фоне, отписка.</summary>
public sealed class MailingFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Content(string subject) => new
    {
        subject,
        title = "Новая игра в Owlish",
        body = "Привет!\n\n**Найди ошибку** уже в практике: [попробовать](https://owlish.ru/practice/find-error)",
        buttonText = "Открыть Owlish",
        buttonUrl = "https://owlish.ru",
        note = "P.S. Пишите пожелания.",
    };

    [Fact]
    public async Task Admin_previews_tests_and_sends_a_mailing_and_people_can_unsubscribe()
    {
        factory.SkipIfUnavailable();
        HttpClient admin = await LoginAdminAsync();
        string first = await RegisterAsync();
        string second = await RegisterAsync();
        JsonElement users = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/users?pageSize=100&search=mail-", Ct);
        string[] ids = users.GetProperty("items").EnumerateArray()
            .Where(u => u.GetProperty("email").GetString() is { } e && (e == first || e == second))
            .Select(u => u.GetProperty("id").GetString()!).ToArray();
        ids.Length.ShouldBe(2);

        // Предпросмотр и проверка полей.
        JsonElement preview = await (await admin.PostAsJsonAsync("/api/v1/admin/mailings/preview", Content("Тема"), Ct)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        preview.GetProperty("html").GetString()!.ShouldContain("<b>Найди ошибку</b>");
        (await admin.PostAsJsonAsync("/api/v1/admin/mailings/preview",
            new { subject = "s", title = "t", body = "b", buttonText = "Кнопка", buttonUrl = (string?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Тест себе.
        (await admin.PostAsJsonAsync("/api/v1/admin/mailings/test", Content("Проверка"), Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Mail.To(ApiFactory.AdminEmail).Last().Subject.ShouldBe("[Тест] Проверка");

        // Рассылка выбранным уходит в фоне.
        string subject = $"Новости {Guid.NewGuid():N}";
        HttpResponseMessage created = await admin.PostAsJsonAsync("/api/v1/admin/mailings", new { content = Content(subject), audience = "Selected", userIds = ids }, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        string mailingId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetString()!;
        JsonElement done = await WaitDoneAsync(admin, mailingId);
        done.GetProperty("mailing").GetProperty("sent").GetInt32().ShouldBe(2);
        MailMessage letter = factory.Mail.To(first).Single(m => m.Subject == subject);
        letter.Html.ShouldContain("Открыть Owlish");
        letter.UnsubscribeUrl.ShouldNotBeNull();

        // Отписка по ссылке: дальше обычная рассылка его пропускает, служебная — нет.
        var unsubscribe = new Uri(letter.UnsubscribeUrl!);
        HttpClient anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        HttpResponseMessage page = await anonymous.GetAsync(unsubscribe.PathAndQuery, Ct);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await page.Content.ReadAsStringAsync(Ct)).ShouldContain("Вы отписались");
        (await anonymous.GetAsync(unsubscribe.PathAndQuery.Replace("&t=", "&t=x"), Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        string firstId = ids.Single(id => users.GetProperty("items").EnumerateArray().Any(u => u.GetProperty("id").GetString() == id && u.GetProperty("email").GetString() == first));
        (await admin.PostAsJsonAsync("/api/v1/admin/mailings", new { content = Content("снова"), audience = "Selected", userIds = new[] { firstId } }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/v1/admin/mailings", new { content = Content("важно"), audience = "Selected", userIds = new[] { firstId }, important = true }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        JsonElement audiences = await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/mailings/audiences", Ct);
        audiences.GetProperty("unsubscribed").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        (await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/mailings", Ct)).EnumerateArray()
            .ShouldContain(m => m.GetProperty("subject").GetString() == subject);
    }

    private static async Task<JsonElement> WaitDoneAsync(HttpClient admin, string id)
    {
        for (int i = 0; i < 60; i++)
        {
            JsonElement details = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/mailings/{id}", Ct);
            if (details.GetProperty("mailing").GetProperty("status").GetString() == "Done")
            {
                return details;
            }

            await Task.Delay(500, Ct);
        }

        throw new TimeoutException("Рассылка не закончилась за 30 секунд");
    }

    private async Task<string> RegisterAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"mail-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "secret123" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return email;
    }

    private async Task<HttpClient> LoginAdminAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString());
        return client;
    }
}
