namespace Monolith.Domain.Results;

/// <summary>
/// Lets generic pipeline code build a failed <typeparamref name="TSelf"/> (<c>Result</c> or <c>Result&lt;T&gt;</c>)
/// without reflection: static abstract members are resolved at compile time and are AOT-friendly.
/// </summary>
public interface IFailureFactory<TSelf> where TSelf : Result
{
    static abstract TSelf CreateFailure(Error error);
}
