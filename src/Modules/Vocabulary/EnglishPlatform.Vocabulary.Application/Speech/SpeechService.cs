using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EnglishPlatform.Vocabulary.Application.Speech;

/// <summary>Произношение: британское или американское (выбирается в профиле).</summary>
public enum SpeechAccent
{
    British,
    American,
}

/// <summary>
/// Озвучка на сервере (раздел Speech). Пустой <see cref="PiperPath"/> — озвучки нет, сайт читает голосом устройства.
/// Голоса — модели Piper: британский <c>en_GB-cori-medium</c> (CC BY 4.0), американский <c>en_US-ljspeech-medium</c>
/// (общественное достояние).
/// </summary>
public sealed class SpeechOptions
{
    public const string Section = "Speech";

    public string? PiperPath { get; set; }

    public string VoicesDir { get; set; } = "voices";

    /// <summary>Готовые файлы: одно слово озвучивается один раз на голос.</summary>
    public string CacheDir { get; set; } = "speech-cache";

    public string BritishVoice { get; set; } = "en_GB-cori-medium";

    public string AmericanVoice { get; set; } = "en_US-ljspeech-medium";

    /// <summary>Сколько озвучек одновременно: остальные ждут. Два ядра сервера — не больше двух.</summary>
    public int MaxConcurrency { get; set; } = 2;

    /// <summary>Чуть медленнее обычного — ученику так понятнее.</summary>
    public double LengthScale { get; set; } = 1.05;

    public bool Enabled => !string.IsNullOrWhiteSpace(PiperPath);
}

/// <summary>Синтезатор: текст → WAV. null — не получилось (синтезатора нет, ошибка, слишком долго).</summary>
public interface ISpeechSynthesizer
{
    Task<byte[]?> SynthesizeAsync(string text, string voice, CancellationToken cancellationToken);
}

/// <summary>Готовый звук.</summary>
public sealed record SpeechAudio(byte[] Content, string ETag);

/// <summary>
/// Озвучка слов и коротких фраз с кешем на диске. Одинаковый текст одним голосом озвучивается один раз — даже если
/// его попросили одновременно несколько человек; число одновременных озвучек ограничено.
/// </summary>
public sealed partial class SpeechService(SpeechOptions options, ISpeechSynthesizer synthesizer)
{
    public const int MaxTextLength = 200;

    private readonly SemaphoreSlim _slots = new(Math.Max(1, options.MaxConcurrency));
    private readonly ConcurrentDictionary<string, Lazy<Task<byte[]?>>> _inFlight = new();

    public bool Enabled => options.Enabled;

    /// <summary>Текст для озвучки: без управляющих символов и лишних пробелов, до <see cref="MaxTextLength"/>. null — озвучивать нечего.</summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string clean = Spaces().Replace(new string(text.Where(c => !char.IsControl(c)).ToArray()), " ").Trim();
        return clean.Length is 0 or > MaxTextLength || !clean.Any(char.IsLetter) ? null : clean;
    }

    public string VoiceFor(SpeechAccent accent) => accent == SpeechAccent.American ? options.AmericanVoice : options.BritishVoice;

    /// <summary>Имя файла в кеше: хеш голоса и текста (регистр важен: «May» и «may» звучат одинаково, но так проще и надёжнее).</summary>
    public static string CacheKey(string voice, string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{voice}\n{text}")))[..32];

    public async Task<SpeechAudio?> GetAsync(string? text, SpeechAccent accent, CancellationToken cancellationToken)
    {
        string? clean = Normalize(text);
        if (!Enabled || clean is null)
        {
            return null;
        }

        string voice = VoiceFor(accent);
        string key = CacheKey(voice, clean);
        string path = Path.Combine(options.CacheDir, voice, key[..2], key + ".wav");
        if (File.Exists(path))
        {
            return new SpeechAudio(await File.ReadAllBytesAsync(path, cancellationToken), key);
        }

        // Одновременные запросы одного и того же слова ждут одну озвучку.
        Lazy<Task<byte[]?>> job = _inFlight.GetOrAdd(key, _ => new Lazy<Task<byte[]?>>(() => SynthesizeAndStoreAsync(clean, voice, path)));
        try
        {
            byte[]? audio = await job.Value.WaitAsync(cancellationToken);
            return audio is null ? null : new SpeechAudio(audio, key);
        }
        finally
        {
            _inFlight.TryRemove(key, out _);
        }
    }

    private async Task<byte[]?> SynthesizeAndStoreAsync(string text, string voice, string path)
    {
        // Без токена отмены: если первый попросивший ушёл, озвучка всё равно пригодится следующим.
        await _slots.WaitAsync();
        try
        {
            byte[]? audio = await synthesizer.SynthesizeAsync(text, voice, CancellationToken.None);
            if (audio is null || audio.Length == 0)
            {
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temp, audio);
            File.Move(temp, path, overwrite: true);
            return audio;
        }
        finally
        {
            _slots.Release();
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
