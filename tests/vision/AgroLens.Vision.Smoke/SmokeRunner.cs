using System.Globalization;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using Microsoft.Extensions.DependencyInjection;

namespace AgroLens.Vision.Smoke;

internal static class SmokeRunner
{
    public static async Task<bool> RunCaseAsync(
        IServiceProvider root,
        SmokeObservations observations,
        DetectionPolicy policy,
        SmokeCase smokeCase)
    {
        observations.Reset();
        using var scope = root.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>>();
        var command = new AnalyzeImageCommand(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            smokeCase.FileName,
            $"smoke-{smokeCase.Name}",
            Attempt: 1);

        Console.WriteLine(
            $"[case] {smokeCase.Name} file={smokeCase.FileName} " +
            $"required={string.Join(",", smokeCase.RequiredAcceptedClasses)} " +
            $"forbidden={string.Join(",", smokeCase.ForbiddenRawClasses)} expectOcr={smokeCase.ExpectOcr?.ToString() ?? "<none>"}");
        var result = await handler.HandleAsync(command);
        if (result.IsFailure)
        {
            Console.WriteLine($"[case] handler failed code={result.Error.Code} message={result.Error.Message}");
            return false;
        }

        var outcome = result.Value;
        var detections = observations.Detections
            .Select(d =>
            {
                var detection = Detection.Create(d.ClassName, d.Confidence, d.X, d.Y, d.Width, d.Height);
                var accepted = detection.IsSuccess && policy.Accepts(detection.Value);
                return (d.ClassName, d.Confidence, Accepted: accepted);
            })
            .ToList();
        var raw = detections.Select(d => (d.ClassName, d.Confidence)).ToList();
        var accepted = detections.Where(d => d.Accepted).Select(d => (d.ClassName, d.Confidence)).ToList();

        Console.WriteLine($"[case] outcome={outcome.Kind} analysisId={outcome.AnalysisId} stage={outcome.Stage} reason={outcome.Reason}");
        Console.WriteLine($"[case] raw detections={raw.Count}: {Describe(raw)}");
        foreach (var detection in detections)
        {
            Console.WriteLine(
                $"[case] detection class={detection.ClassName} confidence={FormatConfidence(detection.Confidence)} accepted={detection.Accepted}");
        }
        Console.WriteLine($"[case] accepted detections={accepted.Count}: {Describe(accepted)}");
        Console.WriteLine($"[case] ocr calls={observations.OcrCalls} text={observations.OcrText ?? "<none>"}");

        if (outcome.Kind != AnalysisOutcomeKind.Completed)
        {
            Console.WriteLine($"[case] {smokeCase.Name} => FAIL");
            return false;
        }

        var isMeasurement = smokeCase.ExpectOcr is null && smokeCase.RequiredAcceptedClasses.Count == 0;
        if (isMeasurement)
        {
            Console.WriteLine($"[case] {smokeCase.Name} => MEASURE (no assertion on detections)");
            return true;
        }

        var acceptedClasses = accepted.Select(d => d.ClassName).ToHashSet();
        var rawClasses = raw.Select(d => d.ClassName).ToHashSet();
        var requiredMet = smokeCase.RequiredAcceptedClasses.All(acceptedClasses.Contains);
        var forbiddenAbsent = smokeCase.ForbiddenRawClasses.All(forbidden => !rawClasses.Contains(forbidden));
        var ocrMatches = smokeCase.ExpectOcr switch
        {
            true => observations.OcrCalls == 1,
            false => observations.OcrCalls == 0,
            null => true,
        };

        var passed = requiredMet && forbiddenAbsent && ocrMatches;
        Console.WriteLine(
            $"[check] required={requiredMet} forbiddenAbsent={forbiddenAbsent} ocr={ocrMatches}");
        Console.WriteLine($"[case] {smokeCase.Name} => {(passed ? "PASS" : "FAIL")}");
        return passed;
    }

    private static string Describe(IEnumerable<(string ClassName, double Confidence)> items) =>
        string.Join(", ", items.Select(item => $"{item.ClassName}({FormatConfidence(item.Confidence)})"));

    private static string FormatConfidence(double confidence) =>
        confidence.ToString("0.00", CultureInfo.InvariantCulture);
}
