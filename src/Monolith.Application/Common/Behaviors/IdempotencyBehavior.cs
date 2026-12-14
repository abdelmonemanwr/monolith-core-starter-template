using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Context;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Results;

namespace Monolith.Application.Common.Behaviors;

/// <summary>
/// Makes <see cref="IIdempotentCommand"/>s safe to retry: first attempt runs and its SUCCESS is stored; a retry with
/// the same key and payload gets the stored value without running the handler; the same key with another payload is
/// rejected; a concurrent duplicate gets a 409-style failure instead of running twice.
/// </summary>
/// <remarks>
/// Sits after validation (an invalid request never burns a key). Only successes are stored: a failure (or exception)
/// releases the key so the client can retry, which is right for transient errors and harmless for deterministic ones.
/// Dependencies are resolved lazily from the container so requests that are not idempotent (almost all) cost nothing
/// and hosts without a store still work.
/// Limit: the handler's effects and this record are not one atomic unit. If the process dies after the effect but
/// before <c>CompleteAsync</c>, the lock expires and the retry runs again. For exactly-once money movement, also pass the
/// key to the provider (see <c>CreatePaymentRequest.IdempotencyKey</c>) or enforce a unique constraint in the same transaction.
/// </remarks>
public sealed class IdempotencyBehavior<TRequest, TResult>(IServiceProvider services)
    : IPipelineBehavior<TRequest, TResult> where TResult : Result, IFailureFactory<TResult>
{
    private static readonly string RequestName = typeof(TRequest).Name;

    // Result<T> is only known as a type argument here, so the success value is read/rebuilt through one-time
    // cached reflection (per closed generic type), not per call.
    private static readonly Type? PayloadType =
        typeof(TResult).IsGenericType ? typeof(TResult).GetGenericArguments()[0] : null;

    private static readonly Func<TResult, object?> ReadValue = CreateValueReader();
    private static readonly Func<object?, TResult> CreateSuccess = CreateSuccessFactory();

    public async Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        if (request is not IIdempotentCommand)
            return await next();

        var context = services.GetRequiredService<IIdempotencyContext>();
        var key = context.Key;

        if (string.IsNullOrEmpty(key))
            return TResult.CreateFailure(IdempotencyErrors.KeyRequired);
        if (!IdempotencyKeyRules.IsValid(key))
            return TResult.CreateFailure(IdempotencyErrors.KeyInvalid);

        var store = services.GetRequiredService<IIdempotencyStore>();
        var clock = services.GetRequiredService<IDateTimeProvider>();
        var settings = services.GetRequiredService<IOptions<IdempotencySettings>>().Value;
        var userId = services.GetRequiredService<IRequestContext>().UserId;

        var scope = BuildScope(userId);
        var now = clock.UtcNow;

        var begin = await store.TryBeginAsync(
            new IdempotencyBeginRequest(
                scope, key, Fingerprint(request), now,
                LockedUntilUtc: now.AddSeconds(settings.LockTimeoutSeconds),
                ExpiresAtUtc: now.AddHours(settings.RetentionHours)),
            cancellationToken);

        switch (begin.Status)
        {
            case IdempotencyBeginStatus.Completed:
                context.MarkReplayed();
                return Rehydrate(begin.ResponseJson);
            case IdempotencyBeginStatus.InProgress:
                return TResult.CreateFailure(IdempotencyErrors.RequestInProgress);
            case IdempotencyBeginStatus.PayloadMismatch:
                return TResult.CreateFailure(IdempotencyErrors.PayloadMismatch);
        }

        TResult result;
        try
        {
            result = await next();
        }
        catch
        {
            // CancellationToken.None: bookkeeping must finish even when the request itself was cancelled,
            // otherwise the key stays locked until the timeout.
            await store.ReleaseAsync(scope, key, CancellationToken.None);
            throw;
        }

        if (result.IsSuccess)
            await store.CompleteAsync(scope, key, Serialize(result), clock.UtcNow, CancellationToken.None);
        else
            await store.ReleaseAsync(scope, key, CancellationToken.None);

        return result;
    }

    private static string BuildScope(string? userId)
    {
        var scope = $"{userId ?? IdempotencyKeyRules.AnonymousScope}:{RequestName}";
        return scope.Length <= IdempotencyKeyRules.ScopeMaxLength ? scope : Hash(scope);
    }

    // Hash of the serialized command: a retry must be byte-identical in meaning. Commands holding streams cannot be
    // idempotent (nothing to fingerprint) and fail loudly here instead of being silently unprotected.
    private static string Fingerprint(TRequest request) =>
        Hash(JsonSerializer.SerializeToUtf8Bytes(request));

    private static string Hash(string value) => Hash(System.Text.Encoding.UTF8.GetBytes(value));

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string Serialize(TResult result) =>
        PayloadType is null ? JsonSerializer.Serialize<object?>(null) : JsonSerializer.Serialize(ReadValue(result), PayloadType);

    private static TResult Rehydrate(string? json) =>
        CreateSuccess(PayloadType is null || json is null ? null : JsonSerializer.Deserialize(json, PayloadType));

    private static Func<TResult, object?> CreateValueReader()
    {
        if (PayloadType is null) return static _ => null;

        var getter = typeof(TResult).GetProperty(nameof(Result<object>.Value))!.GetMethod!;
        return result => getter.Invoke(result, null);
    }

    private static Func<object?, TResult> CreateSuccessFactory()
    {
        if (PayloadType is null) return static _ => (TResult)(object)Result.Success();

        var factory = typeof(Result).GetMethods()
            .Single(m => m is { Name: nameof(Result.Success), IsGenericMethodDefinition: true })
            .MakeGenericMethod(PayloadType);

        return value => (TResult)factory.Invoke(null, [value])!;
    }
}
