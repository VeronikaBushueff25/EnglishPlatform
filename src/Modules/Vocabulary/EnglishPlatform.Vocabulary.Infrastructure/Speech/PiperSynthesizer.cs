using System.Diagnostics;
using EnglishPlatform.Vocabulary.Application.Speech;
using Microsoft.Extensions.Logging;

namespace EnglishPlatform.Vocabulary.Infrastructure.Speech;

/// <summary>
/// Piper (https://github.com/rhasspy/piper, MIT): отдельная программа, текст — на вход, WAV — в файл.
/// Запускается на каждую озвучку: на слово уходит доля секунды, а готовый звук кешируется, поэтому держать процесс
/// постоянно запущенным незачем.
/// </summary>
internal sealed class PiperSynthesizer(SpeechOptions options, ILogger<PiperSynthesizer> logger) : ISpeechSynthesizer
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public async Task<byte[]?> SynthesizeAsync(string text, string voice, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.PiperPath))
        {
            return null;
        }

        string model = Path.Combine(options.VoicesDir, voice + ".onnx");
        if (!File.Exists(model))
        {
            logger.LogError("Озвучка: нет модели голоса {Model}", model);
            return null;
        }

        string output = Path.Combine(Path.GetTempPath(), $"owlish-speech-{Guid.NewGuid():N}.wav");
        var start = new ProcessStartInfo(options.PiperPath)
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(options.PiperPath)) ?? string.Empty,
        };
        foreach (string arg in (string[])["--model", model, "--output_file", output, "--length_scale",
                     options.LengthScale.ToString(System.Globalization.CultureInfo.InvariantCulture), "--quiet"])
        {
            start.ArgumentList.Add(arg);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using Process process = Process.Start(start) ?? throw new InvalidOperationException("Piper не запустился");
            Task<string> errors = process.StandardError.ReadToEndAsync(timeout.Token);
            _ = process.StandardOutput.ReadToEndAsync(timeout.Token);
            // Piper читает строки: одна строка — одна фраза.
            await process.StandardInput.WriteLineAsync(text.Replace('\n', ' '));
            process.StandardInput.Close();
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            if (process.ExitCode != 0 || !File.Exists(output))
            {
                logger.LogError("Озвучка не удалась (код {Code}): {Errors}", process.ExitCode, await errors);
                return null;
            }

            return await File.ReadAllBytesAsync(output, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Озвучка не удалась");
            return null;
        }
        finally
        {
            try
            {
                File.Delete(output);
            }
            catch (IOException)
            {
                // временный файл удалит система
            }
        }
    }
}
