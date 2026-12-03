namespace AgroLens.Monitoring.Domain.Common;

// Factories live on the non-generic Result to avoid CA1000 on the generic type.
public sealed class Result<T>
{
    private readonly T? _value;

    internal Result(T value)
    {
        _value = value;
        Error = Error.None;
        IsSuccess = true;
    }

    internal Result(Error error)
    {
        _value = default;
        Error = error;
        IsSuccess = false;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public T Value =>
        IsSuccess
            ? _value!
            : throw new InvalidOperationException(
                $"Cannot access Value of a failed Result. Error: {Error}");

    public static implicit operator Result<T>(T value) => new(value);

    public static implicit operator Result<T>(Error error) => new(error);

    public override string ToString() =>
        IsSuccess ? $"Success({_value})" : $"Failure({Error})";
}

public static class Result
{
    public static Result<T> Ok<T>(T value) => new(value);

    public static Result<T> Fail<T>(Error error) => new(error);
}
