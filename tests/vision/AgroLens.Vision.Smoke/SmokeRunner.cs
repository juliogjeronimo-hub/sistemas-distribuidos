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

        Console.WriteLine($"[case] {smokeCase.Name} file={smokeCase.FileName} expectedClass={smokeCase.ExpectedClass ?? "<none>"}");
        var result = await handler.HandleAsync(command);
        if (result.IsFailure)
        {
            Console.WriteLine($"[case] handler failed code={result.Error.Code} message={result.Error.Message}");
            return false;
        }

        var outcome = result.Value;
        var raw = observations.Detections.Select(d => (d.ClassName, d.Confidence)).ToList();
        var accepted = observations.Detections
            .Select(d => Detection.Create(d.ClassName, d.Confidence, d.X, d.Y, d.Width, d.Height))
            .Where(detection => detection.IsSuccess && policy.Accepts(detection.Value))
            .Select(detection => (detection.Value.ClassName, detection.Value.Confidence))
            .ToList();

        Console.WriteLine($"[case] outcome={outcome.Kind} analysisId={outcome.AnalysisId} stage={outcome.Stage} reason={outcome.Reason}");
        Console.WriteLine($"[case] raw detections={raw.Count}: {Describe(raw)}");
        Console.WriteLine($"[case] accepted detections={accepted.Count}: {Describe(accepted)}");
        Console.WriteLine($"[case] ocr calls={observations.OcrCalls} text={observations.OcrText ?? "<none>"}");

        var hasExpectedClass = accepted.Any(detection => detection.ClassName == smokeCase.ExpectedClass);
        var detectionsMatch = smokeCase.ExpectTarget ? hasExpectedClass : accepted.Count == 0;
        var passed = outcome.Kind == AnalysisOutcomeKind.Completed
            && (observations.OcrCalls > 0) == smokeCase.ExpectTarget
            && detectionsMatch;
        Console.WriteLine($"[case] {smokeCase.Name} => {(passed ? "PASS" : "FAIL")}");
        return passed;
    }

    private static string Describe(IEnumerable<(string ClassName, double Confidence)> items) =>
        string.Join(
            ", ",
            items.Select(item => $"{item.ClassName}({item.Confidence.ToString("0.00", CultureInfo.InvariantCulture)})"));
}
