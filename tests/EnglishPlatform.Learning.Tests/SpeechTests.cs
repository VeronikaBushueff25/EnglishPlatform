using EnglishPlatform.Vocabulary.Application.Speech;
using Shouldly;

namespace EnglishPlatform.Learning.Tests;

public sealed class SpeechTests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _cache = Path.Combine(Path.GetTempPath(), "owlish-speech-test-" + Guid.NewGuid().ToString("N"));

    private sealed class FakeSynthesizer : ISpeechSynthesizer
    {
        public int Calls;
        public TimeSpan Delay = TimeSpan.Zero;
        public bool Fail;

        public async Task<byte[]?> SynthesizeAsync(string text, string voice, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Delay, cancellationToken);
            return Fail ? null : System.Text.Encoding.UTF8.GetBytes($"RIFF {voice}: {text}");
        }
    }

    private SpeechService Service(FakeSynthesizer fake, string? piper = "piper") =>
        new(new SpeechOptions { PiperPath = piper, CacheDir = _cache }, fake);

    [Fact]
    public void Text_is_cleaned_and_limited()
    {
        SpeechService.Normalize("  give\n  up ").ShouldBe("give up");
        SpeechService.Normalize("   ").ShouldBeNull();
        SpeechService.Normalize("123 !!").ShouldBeNull();
        SpeechService.Normalize(new string('a', SpeechService.MaxTextLength + 1)).ShouldBeNull();
    }

    [Fact]
    public async Task Each_word_is_synthesized_once_per_accent_and_then_read_from_disk()
    {
        var fake = new FakeSynthesizer();
        SpeechService speech = Service(fake);

        (await speech.GetAsync("house", SpeechAccent.British, Ct))!.Content.ShouldNotBeEmpty();
        await speech.GetAsync(" house ", SpeechAccent.British, Ct);
        fake.Calls.ShouldBe(1);

        SpeechAudio american = (await speech.GetAsync("house", SpeechAccent.American, Ct))!;
        System.Text.Encoding.UTF8.GetString(american.Content).ShouldContain("en_US");
        fake.Calls.ShouldBe(2);

        // Новый экземпляр (перезапуск сервера) берёт готовый файл.
        await Service(fake).GetAsync("house", SpeechAccent.British, Ct);
        fake.Calls.ShouldBe(2);
    }

    [Fact]
    public async Task Simultaneous_requests_share_one_synthesis()
    {
        var fake = new FakeSynthesizer { Delay = TimeSpan.FromMilliseconds(200) };
        SpeechService speech = Service(fake);
        SpeechAudio?[] results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => speech.GetAsync("kettle", SpeechAccent.British, Ct)));
        results.ShouldAllBe(r => r != null);
        fake.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task Failures_are_not_cached_and_no_piper_means_no_speech()
    {
        var fake = new FakeSynthesizer { Fail = true };
        SpeechService speech = Service(fake);
        (await speech.GetAsync("river", SpeechAccent.British, Ct)).ShouldBeNull();
        fake.Fail = false;
        (await speech.GetAsync("river", SpeechAccent.British, Ct)).ShouldNotBeNull();

        SpeechService off = Service(new FakeSynthesizer(), piper: null);
        off.Enabled.ShouldBeFalse();
        (await off.GetAsync("river", SpeechAccent.British, Ct)).ShouldBeNull();
    }

    public void Dispose()
    {
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }
}
