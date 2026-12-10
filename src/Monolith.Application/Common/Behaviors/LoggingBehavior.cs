using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Domain.Results;

namespace Monolith.Application.Common.Behaviors;

/// <summary>
/// Logs request name, outcome and duration. Deliberately never logs the request payload: commands routinely carry
/// passwords, tokens and card data, and redaction by omission is the only approach that cannot leak.
/// Exceptions are not caught here; the Api's global exception middleware logs them once with full context.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResult>(ILogger<LoggingBehavior<TRequest, TResult>> logger)
    : IPipelineBehavior<TRequest, TResult> where TResult : Result, IFailureFactory<TResult>
{
    private static readonly string RequestName = typeof(TRequest).Name;

    public async Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var result = await next();
        var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        if (result.IsSuccess)
            logger.LogInformation("{RequestName} handled in {ElapsedMs:0.0} ms", RequestName, elapsedMs);
        else
            logger.LogWarning("{RequestName} failed with {ErrorCode} ({ErrorType}) in {ElapsedMs:0.0} ms",
                RequestName, result.Error.Code, result.Error.Type, elapsedMs);

        return result;
    }
}
