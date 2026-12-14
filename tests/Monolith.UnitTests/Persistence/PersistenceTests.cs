using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Auth;
using Monolith.Domain.Constants;
using Monolith.Domain.Security;
using Monolith.Infrastructure;
using Monolith.Infrastructure.Idempotency;
using Monolith.Infrastructure.Persistence;
using Monolith.Infrastructure.Security;
using Monolith.UnitTests.Security;

namespace Monolith.UnitTests.Persistence;

/// <summary>
/// A real (in-memory) SQLite database shared by several contexts. The EF InMemory provider cannot run
/// ExecuteUpdate/ExecuteDelete or enforce keys, which are exactly what the stores rely on.
/// </summary>
internal sealed class SqliteDb : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteDb(MutableClock? clock = null)
    {
        Clock = clock ?? new MutableClock(SecurityTestData.Utc(2026, 1, 1));
        _connection.Open();
        using var db = Create();
        db.Database.EnsureCreated();
    }

    public MutableClock Clock { get; }

    public AppDbContext Create() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite(_connection)
        .AddInterceptors(new AuditableEntityInterceptor(Clock))
        .Options);

    public void Dispose() => _connection.Dispose();
}

public class EfRefreshTokenStoreTests
{
    private static readonly DateTime T0 = SecurityTestData.Utc(2026, 1, 1);

    private static RefreshToken Token(string hash, Guid? family = null, int days = 14) =>
        RefreshToken.Issue(Guid.NewGuid(), "user-1", family ?? Guid.NewGuid(), hash, T0, T0.AddDays(days));

    [Fact]
    public async Task Round_trip_keeps_values_and_stamps_utc_kind()
    {
        using var sqlite = new SqliteDb();
        var token = Token("hash-1");
        await using (var db = sqlite.Create())
            await new EfRefreshTokenStore(db).AddAsync(token, CancellationToken.None);

        await using var read = sqlite.Create();
        var found = await new EfRefreshTokenStore(read).FindByHashAsync("hash-1", CancellationToken.None);

        Assert.NotNull(found);
        Assert.Equal(token.Id, found.Id);
        Assert.Equal(T0.AddDays(14), found.ExpiresAtUtc);
        Assert.Equal(DateTimeKind.Utc, found.ExpiresAtUtc.Kind);
        Assert.Null(await new EfRefreshTokenStore(read).FindByHashAsync("nope", CancellationToken.None));
    }

    [Fact]
    public async Task TryRevoke_is_first_wins_across_contexts()
    {
        using var sqlite = new SqliteDb();
        var token = Token("hash-1");
        await using (var db = sqlite.Create())
            await new EfRefreshTokenStore(db).AddAsync(token, CancellationToken.None);

        var replacement = Guid.NewGuid();
        await using var a = sqlite.Create();
        await using var b = sqlite.Create();

        Assert.True(await new EfRefreshTokenStore(a).TryRevokeAsync(token.Id, T0, replacement, CancellationToken.None));
        Assert.False(await new EfRefreshTokenStore(b).TryRevokeAsync(token.Id, T0, null, CancellationToken.None));

        var stored = await new EfRefreshTokenStore(b).FindByHashAsync("hash-1", CancellationToken.None);
        Assert.True(stored!.IsRevoked);
        Assert.Equal(replacement, stored.ReplacedByTokenId);
    }

    [Fact]
    public async Task RevokeFamily_touches_only_active_tokens_of_that_family()
    {
        using var sqlite = new SqliteDb();
        var family = Guid.NewGuid();
        await using var db = sqlite.Create();
        var store = new EfRefreshTokenStore(db);
        await store.AddAsync(Token("a", family), CancellationToken.None);
        await store.AddAsync(Token("b", family), CancellationToken.None);
        await store.AddAsync(Token("other"), CancellationToken.None);

        await store.RevokeFamilyAsync(family, T0.AddHours(1), CancellationToken.None);

        Assert.True((await store.FindByHashAsync("a", CancellationToken.None))!.IsRevoked);
        Assert.True((await store.FindByHashAsync("b", CancellationToken.None))!.IsRevoked);
        Assert.False((await store.FindByHashAsync("other", CancellationToken.None))!.IsRevoked);
    }

    [Fact]
    public async Task Purge_removes_only_tokens_expired_before_the_cutoff()
    {
        using var sqlite = new SqliteDb();
        await using var db = sqlite.Create();
        var store = new EfRefreshTokenStore(db);
        await store.AddAsync(Token("old", days: 1), CancellationToken.None);
        await store.AddAsync(Token("live", days: 30), CancellationToken.None);

        var removed = await store.PurgeExpiredAsync(T0.AddDays(10), CancellationToken.None);

        Assert.Equal(1, removed);
        Assert.Null(await store.FindByHashAsync("old", CancellationToken.None));
        Assert.NotNull(await store.FindByHashAsync("live", CancellationToken.None));
    }

    [Fact]
    public async Task Auth_session_rotation_and_reuse_detection_work_on_the_real_store()
    {
        using var sqlite = new SqliteDb();
        await using var db = sqlite.Create();
        var sessions = new AuthSessionService(
            new JwtAccessTokenService(Options.Create(SecurityTestData.Jwt()), sqlite.Clock),
            new SecureTokenGenerator(),
            new EfRefreshTokenStore(db),
            new StubUserDirectory(SecurityTestData.User),
            sqlite.Clock,
            Options.Create(new RefreshTokenSettings { LifetimeDays = 14 }));

        var first = await sessions.StartSessionAsync(SecurityTestData.User, CancellationToken.None);
        var second = await sessions.RotateAsync(first.RefreshToken, CancellationToken.None);
        Assert.True(second.IsSuccess);

        var replay = await sessions.RotateAsync(first.RefreshToken, CancellationToken.None);
        Assert.Equal(ErrorCodes.Auth.RefreshTokenReused, replay.Error.Code);
        Assert.True((await sessions.RotateAsync(second.Value.RefreshToken, CancellationToken.None)).IsFailure);
    }
}

public class EfUserDirectoryTests
{
    private static readonly Pbkdf2PasswordHasher Hasher = new();

    private static async Task<SqliteDb> SeedAsync(bool active = true)
    {
        var sqlite = new SqliteDb();
        await using var db = sqlite.Create();
        var user = User.Create(Guid.NewGuid(), "Admin@Example.com", Hasher.Hash("pa55-word"), [Roles.Admin], [Permissions.Media.Upload]);
        if (!active) user.Deactivate();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return sqlite;
    }

    [Fact]
    public async Task Valid_credentials_succeed_with_case_insensitive_email_and_load_roles()
    {
        using var sqlite = await SeedAsync();
        await using var db = sqlite.Create();

        var result = await new EfUserDirectory(db, Hasher).ValidateCredentialsAsync("admin@example.COM", "pa55-word", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { Roles.Admin }, result.Value.Roles);
        Assert.Equal(new[] { Permissions.Media.Upload }, result.Value.Permissions);
    }

    [Fact]
    public async Task Wrong_password_unknown_user_and_inactive_user_fail_identically()
    {
        using var sqlite = await SeedAsync();
        using var inactive = await SeedAsync(active: false);
        await using var db = sqlite.Create();
        await using var db2 = inactive.Create();
        var sut = new EfUserDirectory(db, Hasher);

        var wrong = await sut.ValidateCredentialsAsync("admin@example.com", "nope", CancellationToken.None);
        var unknown = await sut.ValidateCredentialsAsync("ghost@example.com", "nope", CancellationToken.None);
        var off = await new EfUserDirectory(db2, Hasher).ValidateCredentialsAsync("admin@example.com", "pa55-word", CancellationToken.None);

        Assert.Equal(AuthErrors.InvalidCredentials, wrong.Error);
        Assert.Equal(wrong.Error, unknown.Error);
        Assert.Equal(wrong.Error, off.Error);
    }

    [Fact]
    public async Task FindById_and_external_linking()
    {
        using var sqlite = await SeedAsync();
        await using var db = sqlite.Create();
        var sut = new EfUserDirectory(db, Hasher);
        var id = (await db.Users.SingleAsync()).Id.ToString("D");

        Assert.NotNull(await sut.FindByIdAsync(id, CancellationToken.None));
        Assert.Null(await sut.FindByIdAsync("not-a-guid", CancellationToken.None));
        Assert.Null(await sut.FindByIdAsync(Guid.NewGuid().ToString(), CancellationToken.None));

        var verified = new ExternalIdentity("google", "sub-1", "admin@example.com", EmailVerified: true);
        var unverified = verified with { EmailVerified = false };
        Assert.True((await sut.ResolveExternalAsync(verified, CancellationToken.None)).IsSuccess);
        Assert.Equal(ErrorCodes.Auth.ExternalAccountNotLinked, (await sut.ResolveExternalAsync(unverified, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task Interceptor_stamps_created_then_updated_with_one_clock_reading_per_save()
    {
        using var sqlite = await SeedAsync();
        await using var db = sqlite.Create();
        var user = await db.Users.SingleAsync();
        Assert.Equal(SecurityTestData.Utc(2026, 1, 1), user.CreatedAtUtc);
        Assert.Null(user.UpdatedAtUtc);

        sqlite.Clock.Advance(TimeSpan.FromHours(3));
        user.Deactivate();
        await db.SaveChangesAsync();

        Assert.Equal(SecurityTestData.Utc(2026, 1, 1).AddHours(3), user.UpdatedAtUtc);
    }
}

public class EfIdempotencyStoreTests
{
    private static readonly DateTime T0 = SecurityTestData.Utc(2026, 1, 1);

    private static IdempotencyBeginRequest Req(DateTime now, string hash = "h1") =>
        new("scope", "key", hash, now, now.AddMinutes(1), now.AddHours(24));

    [Fact]
    public async Task Duplicate_insert_from_another_context_is_resolved_not_thrown()
    {
        using var sqlite = new SqliteDb();
        await using var a = sqlite.Create();
        await using var b = sqlite.Create();
        var ct = CancellationToken.None;

        Assert.Equal(IdempotencyBeginStatus.Started, (await new EfIdempotencyStore(a).TryBeginAsync(Req(T0), ct)).Status);
        Assert.Equal(IdempotencyBeginStatus.InProgress, (await new EfIdempotencyStore(b).TryBeginAsync(Req(T0.AddSeconds(5)), ct)).Status);
        Assert.Equal(IdempotencyBeginStatus.PayloadMismatch, (await new EfIdempotencyStore(b).TryBeginAsync(Req(T0, "other"), ct)).Status);
    }

    [Fact]
    public async Task Complete_then_replay_then_expiry_reuse()
    {
        using var sqlite = new SqliteDb();
        await using var a = sqlite.Create();
        await using var b = sqlite.Create();
        var ct = CancellationToken.None;

        await new EfIdempotencyStore(a).TryBeginAsync(Req(T0), ct);
        await new EfIdempotencyStore(a).CompleteAsync("scope", "key", "{\"ok\":1}", T0, ct);

        var replay = await new EfIdempotencyStore(b).TryBeginAsync(Req(T0.AddMinutes(5)), ct);
        Assert.Equal(IdempotencyBeginStatus.Completed, replay.Status);
        Assert.Equal("{\"ok\":1}", replay.ResponseJson);

        Assert.Equal(IdempotencyBeginStatus.Started, (await new EfIdempotencyStore(b).TryBeginAsync(Req(T0.AddHours(25)), ct)).Status);
    }

    [Fact]
    public async Task Stale_lock_is_taken_over_and_release_allows_a_fresh_start()
    {
        using var sqlite = new SqliteDb();
        await using var a = sqlite.Create();
        await using var b = sqlite.Create();
        var ct = CancellationToken.None;

        await new EfIdempotencyStore(a).TryBeginAsync(Req(T0), ct);
        Assert.Equal(IdempotencyBeginStatus.Started, (await new EfIdempotencyStore(b).TryBeginAsync(Req(T0.AddMinutes(2)), ct)).Status);

        await new EfIdempotencyStore(b).ReleaseAsync("scope", "key", ct);
        Assert.Equal(IdempotencyBeginStatus.Started, (await new EfIdempotencyStore(b).TryBeginAsync(Req(T0.AddMinutes(3)), ct)).Status);
    }

    [Fact]
    public async Task Purge_removes_expired_records()
    {
        using var sqlite = new SqliteDb();
        await using var db = sqlite.Create();
        var store = new EfIdempotencyStore(db);
        await store.TryBeginAsync(Req(T0), CancellationToken.None);

        Assert.Equal(0, await store.PurgeExpiredAsync(T0.AddHours(1), CancellationToken.None));
        Assert.Equal(1, await store.PurgeExpiredAsync(T0.AddHours(25), CancellationToken.None));
    }
}

public class PersistenceRegistrationTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value)).Build();

    [Fact]
    public void Default_provider_keeps_the_in_memory_placeholders_and_registers_an_idempotency_store()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(Config());
        using var provider = services.BuildServiceProvider();

        Assert.IsType<InMemoryRefreshTokenStore>(provider.GetRequiredService<IRefreshTokenStore>());
        Assert.IsType<InMemoryUserDirectory>(provider.GetRequiredService<IUserDirectory>());
        Assert.IsType<InMemoryIdempotencyStore>(provider.GetRequiredService<IIdempotencyStore>());
    }

    [Fact]
    public void SqlServer_provider_replaces_the_placeholders_with_EF_stores()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(Config(
            ("Persistence:Provider", "SqlServer"),
            ("ConnectionStrings:Default", "Server=.;Database=Unused;Trusted_Connection=True;TrustServerCertificate=True")));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<EfRefreshTokenStore>(scope.ServiceProvider.GetRequiredService<IRefreshTokenStore>());
        Assert.IsType<EfUserDirectory>(scope.ServiceProvider.GetRequiredService<IUserDirectory>());
        Assert.IsType<EfIdempotencyStore>(scope.ServiceProvider.GetRequiredService<IIdempotencyStore>());
    }

    [Fact]
    public void SqlServer_without_a_connection_string_fails_at_startup_with_a_clear_message()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddInfrastructure(Config(("Persistence:Provider", "SqlServer"))));

        Assert.Contains("ConnectionStrings:Default", ex.Message);
    }

    [Fact]
    public void Settings_validation()
    {
        Assert.True(PersistenceSettings.IsValid(new PersistenceSettings()));
        Assert.False(PersistenceSettings.IsValid(new PersistenceSettings { CommandTimeoutSeconds = 0 }));
        Assert.True(IdempotencySettings.IsValid(new IdempotencySettings()));
        Assert.False(IdempotencySettings.IsValid(new IdempotencySettings { LockTimeoutSeconds = 1 }));
        Assert.True(BackgroundJobSettings.IsValid(new BackgroundJobSettings()));
        Assert.False(BackgroundJobSettings.IsValid(new BackgroundJobSettings { WorkerCount = 0 }));
    }
}
