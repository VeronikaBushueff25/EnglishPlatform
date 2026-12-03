using System.Text;
using EnglishPlatform.Vocabulary.Application.Speech;

namespace EnglishPlatform.Integration.Tests;

/// <summary>Синтезатор в тестах: вместо звука — текст с именем голоса, чтобы проверить, какой голос выбран.</summary>
public sealed class FakeSpeechSynthesizer : ISpeechSynthesizer
{
    public Task<byte[]?> SynthesizeAsync(string text, string voice, CancellationToken cancellationToken) =>
        Task.FromResult<byte[]?>(Encoding.UTF8.GetBytes($"RIFF {voice}: {text}"));
}
