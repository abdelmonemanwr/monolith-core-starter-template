using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Context;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Behaviors;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Constants;
using Monolith.Domain.Results;
using Monolith.Infrastructure.Idempotency;
using Monolith.UnitTests.Security;

namespace Monolith.UnitTests.Idempotency;

public sealed record PayCommand(string Reference, decimal Amount) : ICommand<Guid>, IIdempotentCommand;

public sealed record PingCommand(string Name) : ICommand<Guid>;

public sealed record VoidIdempotentCommand(int Id) : ICommand, IIdempotentCommand;

internal sealed class FakeIdempotencyContext : IIdempotencyContext
{
    public string? Key { get; set; }
    public bool Replayed { get; private set; }
    public void MarkReplayed() => Replayed = true;
}

internal sealed class FakeRequestContext(string? userId) : IRequestContext
{
    public string CorrelationId => "test";
    public string? UserId => userId;
    public string? TenantId => null;
}

public class IdempotencyBehaviorTests
{
    private sealed class Harness
    {
        public FakeIdempotencyContext Context { get; } = new() { Key = "key-1" };
        public MutableClock Clock { get; } = new(SecurityTestData.Utc(2026, 1, 1));
        public ServiceProvider Provider { get; }

        public Harness(string? userId = "user-1")
        {
            var services = new ServiceCollection();
            services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
            services.AddSingleton<IIdempotencyContext>(Context);
            services.AddSingleton<IDateTimeProvider>(Clock);
            services.AddSingleton<IRequestContext>(new FakeRequestContext(userId));
            services.AddSingleton(Options.Create(new IdempotencySettings()));
            Provider = services.BuildServiceProvider();
        }

        public IdempotencyBehavior<PayCommand, Result<Guid>> Pay() => new(Provider);
    }

    private static Func<Task<Result<Guid>>> Succeeds(Guid id, Action? onCall = null) => () =>
    {
        onCall?.Invoke();
        return Task.FromResult(Result.Success(id));
    };

    [Fact]
    public async Task Requests_without_the_marker_pass_through_and_need_no_services()
    {
        using var empty = new ServiceCollection().BuildServiceProvider();
        var behavior = new IdempotencyBehavior<PingCommand, Result<Guid>>(empty);
        var id = Guid.NewGuid();

        var result = await behavior.HandleAsync(new PingCommand("x"), Succeeds(id), CancellationToken.None);

        Assert.Equal(id, result.Value);
    }

    [Theory]
    [InlineData(null, ErrorCodes.Idempotency.KeyRequired)]
    [InlineData("bad key!", ErrorCodes.Idempotency.KeyInvalid)]
    [InlineData("a,b", ErrorCodes.Idempotency.KeyInvalid)]
    public async Task Missing_or_malformed_key_is_a_validation_failure(string? key, string code)
    {
        var h = new Harness();
        h.Context.Key = key;
        var called = false;

        var result = await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid(), () => called = true), CancellationToken.None);

        Assert.Equal(code, result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.False(called);
    }

    [Fact]
    public async Task Retry_with_same_key_and_payload_replays_the_stored_value_without_running_the_handler()
    {
        var h = new Harness();
        var id = Guid.NewGuid();
        var calls = 0;

        var first = await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(id, () => calls++), CancellationToken.None);
        var second = await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid(), () => calls++), CancellationToken.None);

        Assert.Equal(id, first.Value);
        Assert.Equal(id, second.Value);
        Assert.Equal(1, calls);
        Assert.True(h.Context.Replayed);
    }

    [Fact]
    public async Task Same_key_with_a_different_payload_is_rejected()
    {
        var h = new Harness();
        await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid()), CancellationToken.None);

        var result = await h.Pay().HandleAsync(new PayCommand("o1", 6), Succeeds(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ErrorCodes.Idempotency.PayloadMismatch, result.Error.Code);
    }

    [Fact]
    public async Task Same_key_for_another_user_is_an_independent_operation()
    {
        var a = new Harness("user-a");
        var calls = 0;
        await a.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid(), () => calls++), CancellationToken.None);

        // New harness = new store, so share the store explicitly to prove scoping by user.
        var services = new ServiceCollection();
        services.AddSingleton(a.Provider.GetRequiredService<IIdempotencyStore>());
        services.AddSingleton<IIdempotencyContext>(a.Context);
        services.AddSingleton<IDateTimeProvider>(a.Clock);
        services.AddSingleton<IRequestContext>(new FakeRequestContext("user-b"));
        services.AddSingleton(Options.Create(new IdempotencySettings()));
        using var other = services.BuildServiceProvider();

        await new IdempotencyBehavior<PayCommand, Result<Guid>>(other)
            .HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid(), () => calls++), CancellationToken.None);

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Failures_are_not_stored_so_the_client_can_retry()
    {
        var h = new Harness();
        var calls = 0;
        Task<Result<Guid>> Fails()
        {
            calls++;
            return Task.FromResult(Result.Failure<Guid>(Error.NotFound("x.not_found", "missing")));
        }

        await h.Pay().HandleAsync(new PayCommand("o1", 5), Fails, CancellationToken.None);
        await h.Pay().HandleAsync(new PayCommand("o1", 5), Fails, CancellationToken.None);

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task An_exception_releases_the_key()
    {
        var h = new Harness();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Pay().HandleAsync(new PayCommand("o1", 5), () => throw new InvalidOperationException("boom"), CancellationToken.None));

        var result = await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid()), CancellationToken.None);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_concurrent_duplicate_gets_a_conflict_while_the_first_is_running()
    {
        var h = new Harness();
        var gate = new TaskCompletionSource<Result<Guid>>();

        var first = h.Pay().HandleAsync(new PayCommand("o1", 5), () => gate.Task, CancellationToken.None);
        var duplicate = await h.Pay().HandleAsync(new PayCommand("o1", 5), Succeeds(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ErrorCodes.Idempotency.RequestInProgress, duplicate.Error.Code);
        Assert.Equal(ErrorType.Conflict, duplicate.Error.Type);

        gate.SetResult(Result.Success(Guid.NewGuid()));
        Assert.True((await first).IsSuccess);
    }

    [Fact]
    public async Task Commands_without_a_payload_replay_too()
    {
        var h = new Harness();
        var behavior = new IdempotencyBehavior<VoidIdempotentCommand, Result>(h.Provider);
        var calls = 0;
        Task<Result> Run() { calls++; return Task.FromResult(Result.Success()); }

        await behavior.HandleAsync(new VoidIdempotentCommand(1), Run, CancellationToken.None);
        var replay = await behavior.HandleAsync(new VoidIdempotentCommand(1), Run, CancellationToken.None);

        Assert.True(replay.IsSuccess);
        Assert.Equal(1, calls);
    }
}

public class InMemoryIdempotencyStoreTests
{
    private static readonly DateTime T0 = SecurityTestData.Utc(2026, 1, 1);

    private static IdempotencyBeginRequest Req(DateTime now, string hash = "h1") =>
        new("scope", "key", hash, now, now.AddMinutes(1), now.AddHours(24));

    [Fact]
    public async Task Full_lifecycle_including_stale_lock_takeover_and_expiry()
    {
        var store = new InMemoryIdempotencyStore();
        var ct = CancellationToken.None;

        Assert.Equal(IdempotencyBeginStatus.Started, (await store.TryBeginAsync(Req(T0), ct)).Status);
        Assert.Equal(IdempotencyBeginStatus.InProgress, (await store.TryBeginAsync(Req(T0.AddSeconds(30)), ct)).Status);
        Assert.Equal(IdempotencyBeginStatus.PayloadMismatch, (await store.TryBeginAsync(Req(T0, "other"), ct)).Status);

        // Lock expired and never completed: the next retry takes over.
        Assert.Equal(IdempotencyBeginStatus.Started, (await store.TryBeginAsync(Req(T0.AddMinutes(2)), ct)).Status);

        await store.CompleteAsync("scope", "key", "\"done\"", T0.AddMinutes(2), ct);
        var replay = await store.TryBeginAsync(Req(T0.AddMinutes(3)), ct);
        Assert.Equal(IdempotencyBeginStatus.Completed, replay.Status);
        Assert.Equal("\"done\"", replay.ResponseJson);

        // After retention the key is reusable.
        Assert.Equal(IdempotencyBeginStatus.Started, (await store.TryBeginAsync(Req(T0.AddHours(25)), ct)).Status);
    }

    [Fact]
    public async Task Release_only_drops_unfinished_records_and_purge_removes_expired()
    {
        var store = new InMemoryIdempotencyStore();
        var ct = CancellationToken.None;

        await store.TryBeginAsync(Req(T0), ct);
        await store.ReleaseAsync("scope", "key", ct);
        Assert.Equal(IdempotencyBeginStatus.Started, (await store.TryBeginAsync(Req(T0), ct)).Status);

        await store.CompleteAsync("scope", "key", "1", T0, ct);
        await store.ReleaseAsync("scope", "key", ct); // completed: must stay
        Assert.Equal(IdempotencyBeginStatus.Completed, (await store.TryBeginAsync(Req(T0), ct)).Status);

        Assert.Equal(0, await store.PurgeExpiredAsync(T0.AddHours(1), ct));
        Assert.Equal(1, await store.PurgeExpiredAsync(T0.AddHours(25), ct));
    }
}
