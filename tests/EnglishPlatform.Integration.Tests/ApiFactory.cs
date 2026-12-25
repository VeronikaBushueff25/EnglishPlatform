using EnglishPlatform.Identity.Infrastructure.Email;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace EnglishPlatform.Integration.Tests;

/// <summary>
/// Поднимает API на настоящем PostgreSQL. Источник базы:
/// 1) переменная TEST_DATABASE_CONNECTION (локальный сервер, база будет пересоздана миграциями);
/// 2) иначе контейнер Testcontainers. Если Docker недоступен, тесты помечаются пропущенными.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@integration.tests";
    public const string AdminPassword = "admin12345";

    private PostgreSqlContainer? _container;
    private string? _connectionString;

    public string? SkipReason { get; private set; }

    /// <summary>Письма, которые «отправило» приложение (коды подтверждения и сброса).</summary>
    public FakeMailTransport Mail { get; } = new();

    public async ValueTask InitializeAsync()
    {
        _connectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_CONNECTION");
        if (!string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        try
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
        catch (Exception exception)
        {
            SkipReason = $"Нет PostgreSQL для интеграционных тестов (Docker недоступен и TEST_DATABASE_CONNECTION не задана): {exception.Message}";
        }
    }

    public void SkipIfUnavailable() => Assert.SkipWhen(SkipReason is not null, SkipReason ?? string.Empty);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", _connectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Identity:AdminEmail", AdminEmail);
        builder.UseSetting("Identity:AdminPassword", AdminPassword);
        builder.UseSetting("Email:SendDelayMs", "0");
        builder.UseSetting("Plus:Enabled", "true");
        // Озвучка включена, но синтезатор подменён: без Piper и без файлов на диске теста.
        builder.UseSetting("Speech:PiperPath", "fake-piper");
        builder.UseSetting("Speech:CacheDir", Path.Combine(Path.GetTempPath(), "owlish-speech-it-" + Guid.NewGuid().ToString("N")));

        // Внешний словарь в тестах — подделка: без сети и с предсказуемыми статьями.
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDictionarySource>();
            services.AddSingleton<FakeDictionarySource>();
            services.AddSingleton<IDictionarySource>(sp => sp.GetRequiredService<FakeDictionarySource>());
            services.RemoveAll<EnglishPlatform.Vocabulary.Application.Topics.ITopicWordSource>();
            services.AddSingleton<EnglishPlatform.Vocabulary.Application.Topics.ITopicWordSource, FakeTopicWordSource>();
            services.RemoveAll<IExampleSource>();
            services.AddSingleton<IExampleSource, FakeExampleSource>();
            services.RemoveAll<EnglishPlatform.Vocabulary.Application.Speech.ISpeechSynthesizer>();
            services.AddSingleton<EnglishPlatform.Vocabulary.Application.Speech.ISpeechSynthesizer, FakeSpeechSynthesizer>();
            services.RemoveAll<IMailTransport>();
            services.AddSingleton<IMailTransport>(Mail);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
