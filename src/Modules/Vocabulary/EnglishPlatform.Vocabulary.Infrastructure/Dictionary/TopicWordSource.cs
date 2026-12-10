using System.Net;
using System.Text.Json;
using EnglishPlatform.Vocabulary.Application.Dictionary;
using EnglishPlatform.Vocabulary.Application.Topics;
using EnglishPlatform.Vocabulary.Domain;
using EnglishPlatform.Vocabulary.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Vocabulary.Infrastructure.Dictionary;

/// <summary>
/// Слова тем: участники категорий Викисловаря (MediaWiki API) и близкие по смыслу слова (Datamuse). Ответы хранятся
/// в vocabulary.dictionary_cache под ключами «#cat/…» и «#ml/…» (обычные слова начинаются с буквы, ключи не пересекаются).
/// </summary>
public sealed class TopicWordSource(
    IHttpClientFactory httpClientFactory,
    VocabularyDb db,
    DictionaryOptions options,
    TimeProvider time,
    ILogger<TopicWordSource> logger) : ITopicWordSource
{
    public const string HttpClientName = "topics";

    /// <summary>Категории бывают огромными (Medicine — 10 тысяч слов): берём не больше стольких страниц по 500.</summary>
    private const int MaxPages = 10;

    public Task<IReadOnlyList<string>> CategoryMembersAsync(string category, CancellationToken cancellationToken) =>
        CachedAsync("#cat/" + category, ct => FetchCategoryAsync(category, ct), cancellationToken);

    public Task<IReadOnlyList<string>> RelatedWordsAsync(string seed, CancellationToken cancellationToken) =>
        CachedAsync("#ml/" + seed.ToLowerInvariant(), ct => FetchRelatedAsync(seed, ct), cancellationToken);

    private async Task<IReadOnlyList<string>> CachedAsync(string key, Func<CancellationToken, Task<List<string>?>> fetch, CancellationToken cancellationToken)
    {
        if (!options.Enabled || key.Length > DictionaryCacheEntry.MaxKeyLength)
        {
            return [];
        }

        DateTimeOffset now = time.GetUtcNow();
        DictionaryCacheEntry? cached = await db.DictionaryCache.SingleOrDefaultAsync(c => c.Id == key, cancellationToken);
        if (cached is not null && cached.FetchedAt > now.AddDays(-options.TopicCacheDays))
        {
            return Split(cached.Payload);
        }

        List<string> words = await fetch(cancellationToken)
            ?? (cached is not null ? Split(cached.Payload).ToList() : throw new DictionaryUnavailableException($"Не удалось получить слова темы «{key}»"));
        string payload = string.Join('\n', words);
        if (cached is null)
        {
            db.DictionaryCache.Add(DictionaryCacheEntry.Create(key, payload, words.Count > 0, now));
        }
        else
        {
            cached.Refresh(payload, words.Count > 0, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Тот же список параллельно уже сохранил другой запрос.
        }

        return words;
    }

    private static IReadOnlyList<string> Split(string payload) =>
        payload.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Страницы категории Category:en:… (только статьи); null — API не ответил.</summary>
    private async Task<List<string>?> FetchCategoryAsync(string category, CancellationToken cancellationToken)
    {
        var words = new List<string>();
        string? next = null;
        for (int page = 0; page < MaxPages; page++)
        {
            string url = $"{options.WiktionaryApiUrl}?action=query&list=categorymembers&format=json&cmnamespace=0&cmlimit=500"
                         + $"&cmtitle={Uri.EscapeDataString(CategoryTitle(category))}"
                         + (next is null ? "" : $"&cmcontinue={Uri.EscapeDataString(next)}");
            using JsonDocument? json = await GetJsonAsync(url, cancellationToken);
            if (json is null)
            {
                return page == 0 ? null : words;
            }

            if (json.RootElement.TryGetProperty("query", out JsonElement query)
                && query.TryGetProperty("categorymembers", out JsonElement members))
            {
                foreach (JsonElement member in members.EnumerateArray())
                {
                    if (member.TryGetProperty("title", out JsonElement title) && title.GetString() is { Length: > 0 } text)
                    {
                        words.Add(text);
                    }
                }
            }

            next = json.RootElement.TryGetProperty("continue", out JsonElement more) && more.TryGetProperty("cmcontinue", out JsonElement token)
                ? token.GetString()
                : null;
            if (next is null)
            {
                break;
            }
        }

        return words;
    }

    /// <summary>«Animals» — тематическая Category:en:Animals; «English idioms» — служебная категория как есть.</summary>
    public static string CategoryTitle(string category) =>
        category.StartsWith("English ", StringComparison.Ordinal) ? "Category:" + category : "Category:en:" + category;

    /// <summary>Близкие по смыслу слова; имена собственные (тег prop) пропускаются. null — API не ответил.</summary>
    private async Task<List<string>?> FetchRelatedAsync(string seed, CancellationToken cancellationToken)
    {
        string url = $"{options.DatamuseUrl}?ml={Uri.EscapeDataString(seed)}&max=300";
        using JsonDocument? json = await GetJsonAsync(url, cancellationToken);
        if (json is null || json.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var words = new List<string>();
        foreach (JsonElement item in json.RootElement.EnumerateArray())
        {
            bool proper = item.TryGetProperty("tags", out JsonElement tags)
                          && tags.ValueKind == JsonValueKind.Array
                          && tags.EnumerateArray().Any(t => t.GetString() == "prop");
            if (!proper && item.TryGetProperty("word", out JsonElement word) && word.GetString() is { Length: > 0 } text)
            {
                words.Add(text);
            }
        }

        return words;
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using HttpClient client = httpClientFactory.CreateClient(HttpClientName);
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            using HttpResponseMessage response = await client.GetAsync(url, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                logger.LogWarning("Источник тем ответил {Status}: {Url}", (int)response.StatusCode, url);
                return null;
            }

            await using Stream body = await response.Content.ReadAsStreamAsync(timeout.Token);
            return await JsonDocument.ParseAsync(body, cancellationToken: timeout.Token);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "Источник тем недоступен: {Url}", url);
            return null;
        }
    }
}
