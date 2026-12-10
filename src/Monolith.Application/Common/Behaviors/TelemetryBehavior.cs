using System.Diagnostics;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Common.Constants;
using Monolith.Domain.Results;

namespace Monolith.Application.Common.Behaviors;

/// <summary>Outermost behavior: one span + one duration sample per request, so it also times validation and logging.</summary>
public sealed class TelemetryBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TResult : Result, IFailureFactory<TResult>
{
    private static readonly string RequestName = typeof(TRequest).Name;

    public async Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        using var activity = ApplicationTelemetry.Source.StartActivity(RequestName);
        var start = Stopwatch.GetTimestamp();
        var outcome = TelemetryNames.Outcomes.Exception;

        try
        {
            var result = await next();
            outcome = result.IsSuccess ? TelemetryNames.Outcomes.Success : TelemetryNames.Outcomes.Failure;

            // Expected failures are not span errors (they are normal business outcomes); the code is recorded as a tag.
            if (result.IsFailure)
                activity?.SetTag(TelemetryNames.Tags.ErrorCode, result.Error.Code);

            return result;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            throw;
        }
        finally
        {
            ApplicationTelemetry.RequestDuration.Record(
                Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                new KeyValuePair<string, object?>(TelemetryNames.Tags.RequestName, RequestName),
                new KeyValuePair<string, object?>(TelemetryNames.Tags.Outcome, outcome));
        }
    }
}
