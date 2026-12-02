using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Infrastructure.Ocr;

public sealed class TesseractCliRecognizer(TesseractOptions options, TimeProvider timeProvider) : ITextRecognizer
{
    public async Task<Result<TextRecognition>> RecognizeAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageContent);

        var startedAt = timeProvider.GetTimestamp();
        var inputPath = Path.Combine(Path.GetTempPath(), $"{Guid.CreateVersion7():N}.img");

        try
        {
            await using (var inputFile = File.Create(inputPath))
            {
                await imageContent.CopyToAsync(inputFile, cancellationToken);
            }

            return await RunTesseractAsync(inputPath, startedAt, cancellationToken);
        }
        finally
        {
            File.Delete(inputPath);
        }
    }

    private async Task<Result<TextRecognition>> RunTesseractAsync(
        string inputPath,
        long startedAt,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(options.ExecutablePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(inputPath);
        startInfo.ArgumentList.Add("stdout");
        startInfo.ArgumentList.Add("-l");
        startInfo.ArgumentList.Add(options.Languages);

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return AnalysisErrors.OcrProcessNotStarted(options.ExecutablePath, "process did not start");
            }
        }
        catch (Win32Exception ex)
        {
            return AnalysisErrors.OcrProcessNotStarted(options.ExecutablePath, ex.Message);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(options.Timeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            KillProcessTree(process);

            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return AnalysisErrors.OcrTimeout(options.Timeout);
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0)
        {
            return AnalysisErrors.OcrFailed(process.ExitCode, stderr.Trim());
        }

        var durationMs = (long)timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;
        return Result.Success(new TextRecognition(stdout.Trim(), options.Languages, durationMs));
    }

    private static void KillProcessTree(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }
    }
}
