using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Constants;
using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Application.Common.Behaviors;

/// <summary>Runs every <see cref="IValidator{TRequest}"/> for the request and short-circuits with one aggregated failure.</summary>
public sealed class ValidationBehavior<TRequest, TResult>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResult> where TResult : Result, IFailureFactory<TResult>
{

    public async Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        List<ErrorDetail>? failures = null;

        // Sequential on purpose: validators may share a scoped DbContext, which is not thread-safe.
        foreach (var validator in validators)
        {
            var found = await validator.ValidateAsync(request, cancellationToken);
            if (found.Count == 0) continue;

            failures ??= [];
            failures.AddRange(found);
        }

        return failures is null
            ? await next()
            : TResult.CreateFailure(Error.Validation(ErrorCodes.General.Validation, ValidationDefaults.Summary, failures));
    }
}
