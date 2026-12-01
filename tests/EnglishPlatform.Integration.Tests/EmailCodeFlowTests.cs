using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Коды из писем: подтверждение почты, восстановление пароля, смена пароля в профиле.</summary>
public sealed class EmailCodeFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "secret123";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Email_is_confirmed_with_the_code_from_the_letter()
    {
        factory.SkipIfUnavailable();
        (HttpClient client, string email, JsonElement registered) = await RegisterAsync();
        registered.GetProperty("user").GetProperty("emailConfirmed").GetBoolean().ShouldBeFalse();
        factory.Mail.To(email).Length.ShouldBe(1);
        string code = factory.Mail.LastCode(email);
        code.Length.ShouldBe(6);

        string wrong = code == "000000" ? "111111" : "000000";
        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { code = wrong }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // Повторное письмо раньше чем через минуту не уходит.
        (await client.PostAsync("/api/v1/auth/confirm-email/resend", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { code }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonElement refreshed = await (await client.PostAsync("/api/v1/auth/refresh", null, Ct)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        refreshed.GetProperty("user").GetProperty("emailConfirmed").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Password_is_reset_with_the_code_and_old_sessions_end()
    {
        factory.SkipIfUnavailable();
        (HttpClient client, string email, _) = await RegisterAsync();

        (await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string code = factory.Mail.LastCode(email);
        factory.Mail.To(email).Last().Subject.ShouldContain("пароля");

        // Слабый пароль не тратит код; неверный код не меняет пароль.
        (await client.PostAsJsonAsync("/api/v1/auth/reset-password", new { email, code, newPassword = "nodigitshere" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        string wrong = code == "000000" ? "111111" : "000000";
        (await client.PostAsJsonAsync("/api/v1/auth/reset-password", new { email, code = wrong, newPassword = "brandnew42" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/auth/reset-password", new { email, code, newPassword = "brandnew42" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PostAsync("/api/v1/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        HttpResponseMessage login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "brandnew42" }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        // Код пришёл на эту почту — она подтверждена; и пришло уведомление о смене пароля.
        (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("user").GetProperty("emailConfirmed").GetBoolean().ShouldBeTrue();
        factory.Mail.To(email).Last().Subject.ShouldBe("Пароль Owlish изменён");
    }

    [Fact]
    public async Task Password_is_changed_in_the_profile_with_the_current_one()
    {
        factory.SkipIfUnavailable();
        (HttpClient client, string email, _) = await RegisterAsync();

        HttpResponseMessage wrong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "nope12345", newPassword = "another77" }, Ct);
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest); // не 401 — иначе клиент разлогинит
        HttpResponseMessage changed = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = Password, newPassword = "another77" }, Ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await changed.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString().ShouldNotBeNullOrEmpty();

        (await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "another77" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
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
