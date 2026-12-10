namespace Monolith.Domain.Results;

/// <summary>
/// Outcome of an operation that can fail in an expected way. Expected failures (not found, conflict, validation)
/// are values, not exceptions: they are part of the contract and exceptions are expensive and invisible in signatures.
/// </summary>
public class Result : IFailureFactory<Result>
{
    protected Result(bool isSuccess, Error error)
    {
        // Invariant: a result is success XOR carries an error. Enforced here so no caller can build a lying result.
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("A successful result cannot carry an error.");
        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("A failed result must carry an error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);
    public static Result<T> Success<T>(T value) => new(value, true, Error.None);
    public static Result<T> Failure<T>(Error error) => new(default, false, error);

    static Result IFailureFactory<Result>.CreateFailure(Error error) => Failure(error);
}

/// <inheritdoc cref="Result"/>
/// <typeparam name="T">Payload type, available only on success.</typeparam>
public sealed class Result<T> : Result, IFailureFactory<Result<T>>
{
    private readonly T? _value;

    internal Result(T? value, bool isSuccess, Error error) : base(isSuccess, error) => _value = value;

    /// <summary>The payload. Throws on failure so a forgotten <see cref="Result.IsSuccess"/> check fails loudly, not with a null.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot read Value of a failed result.");

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure<T>(error);

    static Result<T> IFailureFactory<Result<T>>.CreateFailure(Error error) => Failure<T>(error);
}
