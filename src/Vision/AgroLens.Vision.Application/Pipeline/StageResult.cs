using System.Diagnostics.CodeAnalysis;

namespace AgroLens.Vision.Application.Pipeline;

public static class StageResult
{
    public static StageResult<T> Succeeded<T>(T value, long elapsedMs) => new(value, null, elapsedMs);

    public static StageResult<T> Failed<T>(StageFailure failure, long elapsedMs) => new(default, failure, elapsedMs);
}

public sealed class StageResult<T>
{
    internal StageResult(T? value, StageFailure? failure, long elapsedMs)
    {
        Value = value;
        Failure = failure;
        ElapsedMs = elapsedMs;
    }

    public T? Value { get; }

    public StageFailure? Failure { get; }

    public long ElapsedMs { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Failure))]
    public bool IsSuccess => Failure is null;
}
