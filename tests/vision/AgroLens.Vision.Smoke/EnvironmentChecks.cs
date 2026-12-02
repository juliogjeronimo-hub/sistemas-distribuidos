using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace AgroLens.Vision.Smoke;

internal static class EnvironmentChecks
{
    private const int ExpectedUid = 1001;
    private static readonly string[] RequiredLanguages = ["por", "eng"];

    public static async Task<bool> RunAsync(string modelPath)
    {
        var passed = true;

        var version = await RunCommandAsync("tesseract", "--version");
        Print("tesseract --version", version);
        passed &= version.Success;

        var languages = await RunCommandAsync("tesseract", "--list-langs");
        Print("tesseract --list-langs", languages);
        var available = languages.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var missing = RequiredLanguages.Where(language => !available.Contains(language)).ToArray();
        if (missing.Length > 0)
        {
            Console.WriteLine($"[check] missing tesseract languages: {string.Join(", ", missing)}");
        }
        passed &= languages.Success && missing.Length == 0;

        var uid = await RunCommandAsync("id", "-u");
        Print("id -u", uid);
        var uidMatches = uid.Success && uid.Output.Trim() == ExpectedUid.ToString(CultureInfo.InvariantCulture);
        Console.WriteLine($"[check] uid is {ExpectedUid}: {uidMatches}");
        passed &= uidMatches;

        var runtimes = await RunCommandAsync("dotnet", "--list-runtimes");
        Print("dotnet --list-runtimes", runtimes);
        passed &= runtimes.Success;

        var modelFound = File.Exists(modelPath);
        Console.WriteLine($"[check] model {modelPath} found: {modelFound}");
        passed &= modelFound;

        Console.WriteLine($"[check] environment checks passed: {passed}");
        return passed;
    }

    private static void Print(string command, CommandResult result)
    {
        Console.WriteLine($"[check] $ {command}");
        Console.WriteLine(result.Output.TrimEnd());
        Console.WriteLine($"[check] exit={result.ExitCode}");
    }

    private static async Task<CommandResult> RunCommandAsync(string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Process '{fileName}' did not start.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var output = await stdout + await stderr;
            return new CommandResult(process.ExitCode == 0, process.ExitCode, output);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return new CommandResult(false, -1, ex.Message);
        }
    }

    private sealed record CommandResult(bool Success, int ExitCode, string Output);
}
