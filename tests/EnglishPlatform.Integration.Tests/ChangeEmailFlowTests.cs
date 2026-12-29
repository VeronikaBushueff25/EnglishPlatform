using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Смена почты в профиле: код на новый адрес, уведомление на старый (свой класс — свой лимит запросов входа).</summary>
public sealed class ChangeEmailFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "secret123";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Email_is_changed_with_the_code_sent_to_the_new_address()
    {
        factory.SkipIfUnavailable();
        (HttpClient client, string email, _) = await RegisterAsync();
        (_, string taken, _) = await RegisterAsync();
        string newEmail = $"new-{Guid.NewGuid():N}@example.com";

        (await client.PostAsJsonAsync("/api/v1/auth/change-email", new { newEmail, currentPassword = "nope12345" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/auth/change-email", new { newEmail = email.ToUpperInvariant(), currentPassword = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/auth/change-email", new { newEmail = taken, currentPassword = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await client.PostAsJsonAsync("/api/v1/auth/change-email", new { newEmail, currentPassword = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        string code = factory.Mail.LastCode(newEmail);
        factory.Mail.To(newEmail).Last().Subject.ShouldContain("смены почты");

        string wrong = code == "000000" ? "111111" : "000000";
        (await client.PostAsJsonAsync("/api/v1/auth/change-email/confirm", new { code = wrong }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        HttpResponseMessage changed = await client.PostAsJsonAsync("/api/v1/auth/change-email/confirm", new { code }, Ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement session = await changed.Content.ReadFromJsonAsync<JsonElement>(Ct);
        JsonElement user = session.GetProperty("user");
        user.GetProperty("email").GetString().ShouldBe(newEmail);
        user.GetProperty("emailConfirmed").GetBoolean().ShouldBeTrue();

        // Профиль видит новый адрес (из нового токена), на старый пришло уведомление.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", session.GetProperty("accessToken").GetString());
        (await client.GetFromJsonAsync<JsonElement>("/api/v1/me", Ct)).GetProperty("email").GetString().ShouldBe(newEmail);
        factory.Mail.To(email).Last().Subject.ShouldBe("Почта аккаунта Owlish изменена");

        // Код одноразовый; войти можно только с новой почтой.
        (await client.PostAsJsonAsync("/api/v1/auth/change-email/confirm", new { code }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/v1/auth/login", new { email = newEmail, password = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<(HttpClient Client, string Email, JsonElement Auth)> RegisterAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        string email = $"mail-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement auth = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return (client, email, auth);
    }
}
