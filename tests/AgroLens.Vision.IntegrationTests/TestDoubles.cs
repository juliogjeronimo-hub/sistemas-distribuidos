using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.IntegrationTests;

internal sealed class ScriptedEngine : IImageFileReader, IImageDecodeVerifier, IObjectDetector, ITextRecognizer
{
    private int detectCalls;

    public int DetectCalls => Volatile.Read(ref detectCalls);

    public ModelInfo Model { get; } = new("yolov8n", "integration-tests");

    public Func<Result<IReadOnlyList<RawDetection>>> DetectBehavior { get; set; } = () =>
        Result.Success<IReadOnlyList<RawDetection>>(
        [
            new RawDetection("cup", 0.91, 10, 20, 30, 40),
            new RawDetection("cup", 0.80, 50, 60, 30, 40),
        ]);

    public static Result<IReadOnlyList<RawDetection>> TransientDetectionFailure() =>
        Result.Failure<IReadOnlyList<RawDetection>>(AnalysisErrors.DetectionFailed("simulated engine failure"));

    public Task<Result<Stream>> OpenReadAsync(string storageKey, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<Stream>(new MemoryStream([1, 2, 3])));

    public Task<Result> VerifyAsync(Stream imageContent, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());

    public Task<Result<IReadOnlyList<RawDetection>>> DetectAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref detectCalls);
        return Task.FromResult(DetectBehavior());
    }

    public Task<Result<TextRecognition>> RecognizeAsync(Stream imageContent, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new TextRecognition("LOTE 42", "por+eng", 35)));
}

internal sealed class FaultSwitch
{
    private int remaining;

    public void FailNext(int commits) => Volatile.Write(ref remaining, commits);

    public void FailAlways() => Volatile.Write(ref remaining, int.MaxValue);

    public bool TryConsume()
    {
        while (true)
        {
            var current = Volatile.Read(ref remaining);
            if (current <= 0)
            {
                return false;
            }

            if (current == int.MaxValue || Interlocked.CompareExchange(ref remaining, current - 1, current) == current)
            {
                return true;
            }
        }
    }
}

internal sealed class FaultInjectingUnitOfWork(IUnitOfWork inner, FaultSwitch faults) : IUnitOfWork
{
    public Task<Result> CommitAsync(CancellationToken cancellationToken) =>
        faults.TryConsume()
            ? throw new InvalidOperationException("Simulated failure before commit.")
            : inner.CommitAsync(cancellationToken);
}

internal sealed class NoOpMetrics : IAnalysisMetrics
{
    public void RecordStageDuration(AnalysisFailureStage stage, TimeSpan duration)
    {
    }

    public void RecordDetections(IEnumerable<string> classNames)
    {
    }

    public void RecordOutcome(AnalysisOutcomeKind kind)
    {
    }
}

internal static class Eventually
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    public static async Task<T> UntilAsync<T>(
        Func<Task<T>> probe,
        Func<T, bool> condition,
        TimeSpan timeout,
        string description)
    {
        var deadline = TimeProvider.System.GetUtcNow() + timeout;
        while (true)
        {
            var value = await probe();
            if (condition(value))
            {
                return value;
            }

            if (TimeProvider.System.GetUtcNow() >= deadline)
            {
                throw new TimeoutException($"Timed out after {timeout.TotalSeconds:0}s waiting for: {description}. Last value: {value}");
            }

            await Task.Delay(PollInterval);
        }
    }
}
