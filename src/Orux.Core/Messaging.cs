namespace Orux.Core.Messaging;

/// <summary>Describes an expected rejection.</summary>
public sealed record Error(int Status, string Code);

/// <summary>Contains either a successful value or a rejection.</summary>
public sealed class Result<T>
{
    private readonly T? value;

    private Result(T? value, Error? error)
    {
        this.value = value;
        Error = error;
    }

    /// <summary>Gets the rejection, if any.</summary>
    public Error? Error { get; }

    /// <summary>Gets the value or reports the rejection to an existing API caller.</summary>
    public T Value => Error == null ? value! : throw new ApiError(Error.Status, Error.Code);

    /// <summary>Creates a successful result.</summary>
    public static Result<T> Success(T value) => new(value, null);

    /// <summary>Creates a failed result.</summary>
    public static Result<T> Failure(Error error) =>
        new(default, error ?? throw new ArgumentNullException(nameof(error)));
}

/// <summary>Commits accepted operations and rolls back rejections or exceptions.</summary>
public interface IUnitOfWork
{
    /// <summary>Runs a synchronous command within a single transaction.</summary>
    Result<T> Execute<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable);
}
