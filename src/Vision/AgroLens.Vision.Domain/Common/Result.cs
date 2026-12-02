namespace AgroLens.Vision.Domain.Common;

public sealed class Result
{
    private static readonly Result _success = new(true, Error.None);

    private readonly bool _isSuccess;

    private Result(bool isSuccess, Error error)
    {
        _isSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess => _isSuccess;

    public bool IsFailure => !_isSuccess;

    public Error Error { get; }

    public static Result Success() => _success;

    public static Result Failure(Error error) => new(false, error);

    public static Result<T> Success<T>(T value) => new(value);

    public static Result<T> Failure<T>(Error error) => new(error);
}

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
