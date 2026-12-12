using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Auth;
using Monolith.Application.Features.Auth.Commands.Login;
using Monolith.Domain.Constants;
using Monolith.Domain.Results;
using Monolith.Domain.Security;
using Monolith.Infrastructure;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Security;
using Monolith.UnitTests.Support;

namespace Monolith.UnitTests.Security;

internal sealed class MutableClock(DateTime utcNow) : IDateTimeProvider
{
    public DateTime UtcNow { get; private set; } = utcNow;
    public DateOnly UtcToday => DateOnly.FromDateTime(UtcNow);
    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}

internal sealed class StubUserDirectory(UserIdentity? user) : IUserDirectory
{
    public Task<Result<UserIdentity>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken) =>
        Task.FromResult(user is null ? Result.Failure<UserIdentity>(AuthErrors.InvalidCredentials) : Result.Success(user));

    public Task<UserIdentity?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult(user);

    public Task<Result<UserIdentity>> ResolveExternalAsync(ExternalIdentity identity, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<UserIdentity>(AuthErrors.ExternalAccountNotLinked));
}

internal static class SecurityTestData
{
    public static readonly UserIdentity User = new("user-1", "user@example.com", [Roles.User, Roles.Admin], [Permissions.Media.Upload]);

    public static JwtSettings Jwt() => new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = new string('k', 48),
        AccessTokenMinutes = 15,
        ClockSkewSeconds = 0
    };

    public static DateTime Utc(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);
}

public class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _sut = new();

    [Fact]
    public void Hash_verifies_only_the_right_password()
    {
        var hash = _sut.Hash("correct horse");

        Assert.True(_sut.Verify("correct horse", hash));
        Assert.False(_sut.Verify("wrong", hash));
    }

    [Fact]
    public void Same_password_gets_different_hashes_because_of_the_salt() =>
        Assert.NotEqual(_sut.Hash("same"), _sut.Hash("same"));

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v1.notanumber.AAAA.AAAA")]
    [InlineData("v1.600000.%%%.%%%")]
    [InlineData("v9.600000.AAAA.AAAA")]
    [InlineData("v1.999999999.AAAA.AAAA")]
    public void Malformed_hash_is_rejected_without_throwing(string hash) =>
        Assert.False(_sut.Verify("x", hash));
}

public class SecureTokenGeneratorTests
{
    private readonly SecureTokenGenerator _sut = new();

    [Fact]
    public void Generated_token_hashes_to_its_stored_hash_and_is_url_safe()
    {
        var token = _sut.Generate();

        Assert.Equal(token.Hash, _sut.Hash(token.Value));
        Assert.DoesNotContain(token.Value, c => c is '+' or '/' or '=');
        Assert.NotEqual(token.Value, token.Hash);
    }

    [Fact]
    public void Tokens_are_unique() => Assert.NotEqual(_sut.Generate().Value, _sut.Generate().Value);
}

public class JwtAccessTokenServiceTests
{
    private static TokenValidationParameters Parameters(byte[] key) => new()
    {
        ValidIssuer = "test-issuer",
        ValidAudience = "test-audience",
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero
    };

    [Fact]
    public async Task Issued_token_validates_and_carries_subject_roles_and_permissions()
    {
        var settings = SecurityTestData.Jwt();
        var clock = new FixedClock(DateTime.UtcNow);
        var token = new JwtAccessTokenService(Options.Create(settings), clock).Issue(SecurityTestData.User);

        var result = await new JsonWebTokenHandler { MapInboundClaims = false }
            .ValidateTokenAsync(token.Value, Parameters(settings.GetSigningKeyBytes()));

        Assert.True(result.IsValid);
        Assert.Equal("user-1", result.ClaimsIdentity.FindFirst(AppClaimTypes.Subject)?.Value);
        Assert.Equal(2, result.ClaimsIdentity.FindAll(AppClaimTypes.Role).Count());
        Assert.Contains(result.ClaimsIdentity.Claims, c => c.Type == AppClaimTypes.Permission && c.Value == Permissions.Media.Upload);
        Assert.Equal(clock.UtcNow.AddMinutes(15), token.ExpiresAtUtc);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var token = new JwtAccessTokenService(Options.Create(SecurityTestData.Jwt()), new FixedClock(DateTime.UtcNow))
            .Issue(SecurityTestData.User);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, Parameters(new byte[48]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var settings = SecurityTestData.Jwt();
        var longAgo = new FixedClock(DateTime.UtcNow.AddHours(-2));
        var token = new JwtAccessTokenService(Options.Create(settings), longAgo).Issue(SecurityTestData.User);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, Parameters(settings.GetSigningKeyBytes()));

        Assert.False(result.IsValid);
    }
}

public class AuthSessionServiceTests
{
    private static (AuthSessionService Sut, MutableClock Clock) Create(UserIdentity? directoryUser)
    {
        var clock = new MutableClock(SecurityTestData.Utc(2026, 1, 1));
        var sut = new AuthSessionService(
            new JwtAccessTokenService(Options.Create(SecurityTestData.Jwt()), clock),
            new SecureTokenGenerator(),
            new InMemoryRefreshTokenStore(),
            new StubUserDirectory(directoryUser),
            clock,
            Options.Create(new RefreshTokenSettings { LifetimeDays = 14 }));
        return (sut, clock);
    }

    [Fact]
    public async Task Rotation_issues_a_new_token_and_replaying_the_old_one_revokes_the_whole_session()
    {
        var (sut, _) = Create(SecurityTestData.User);
        var first = await sut.StartSessionAsync(SecurityTestData.User, CancellationToken.None);

        var second = await sut.RotateAsync(first.RefreshToken, CancellationToken.None);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.RefreshToken, second.Value.RefreshToken);

        var replay = await sut.RotateAsync(first.RefreshToken, CancellationToken.None);
        Assert.Equal(ErrorCodes.Auth.RefreshTokenReused, replay.Error.Code);

        // The legitimately rotated token died with the family.
        Assert.True((await sut.RotateAsync(second.Value.RefreshToken, CancellationToken.None)).IsFailure);
    }

    [Fact]
    public async Task Unknown_token_is_invalid()
    {
        var (sut, _) = Create(SecurityTestData.User);

        var result = await sut.RotateAsync("nope", CancellationToken.None);

        Assert.Equal(ErrorCodes.Auth.InvalidRefreshToken, result.Error.Code);
    }

    [Fact]
    public async Task Expired_token_is_invalid()
    {
        var (sut, clock) = Create(SecurityTestData.User);
        var tokens = await sut.StartSessionAsync(SecurityTestData.User, CancellationToken.None);

        clock.Advance(TimeSpan.FromDays(15));

        var result = await sut.RotateAsync(tokens.RefreshToken, CancellationToken.None);
        Assert.Equal(ErrorCodes.Auth.InvalidRefreshToken, result.Error.Code);
    }

    [Fact]
    public async Task Logout_revokes_the_session_and_is_silent_for_unknown_tokens()
    {
        var (sut, _) = Create(SecurityTestData.User);
        var tokens = await sut.StartSessionAsync(SecurityTestData.User, CancellationToken.None);

        Assert.True((await sut.RevokeAsync(tokens.RefreshToken, CancellationToken.None)).IsSuccess);
        Assert.True((await sut.RevokeAsync("unknown", CancellationToken.None)).IsSuccess);
        Assert.True((await sut.RotateAsync(tokens.RefreshToken, CancellationToken.None)).IsFailure);
    }

    [Fact]
    public async Task Deleted_user_cannot_refresh()
    {
        var (sut, _) = Create(directoryUser: null);
        var tokens = await sut.StartSessionAsync(SecurityTestData.User, CancellationToken.None);

        var result = await sut.RotateAsync(tokens.RefreshToken, CancellationToken.None);

        Assert.Equal(ErrorCodes.Auth.InvalidRefreshToken, result.Error.Code);
    }
}

public class LoginTests
{
    private static LoginCommandHandler CreateHandler()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var directory = new InMemoryUserDirectory(
            Options.Create(new DevUsersSettings
            {
                Users = [new DevUserSeed { Email = "Admin@Example.com", Password = "pa55-word-test", Roles = [Roles.Admin] }]
            }),
            hasher);

        var clock = new MutableClock(SecurityTestData.Utc(2026, 1, 1));
        var sessions = new AuthSessionService(
            new JwtAccessTokenService(Options.Create(SecurityTestData.Jwt()), clock),
            new SecureTokenGenerator(), new InMemoryRefreshTokenStore(), directory, clock,
            Options.Create(new RefreshTokenSettings()));

        return new LoginCommandHandler(directory, sessions);
    }

    [Fact]
    public async Task Valid_credentials_return_tokens_email_is_case_insensitive()
    {
        var result = await CreateHandler().HandleAsync(new LoginCommand("admin@example.com", "pa55-word-test"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrEmpty(result.Value.AccessToken));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_fail_identically()
    {
        var handler = CreateHandler();

        var wrongPassword = await handler.HandleAsync(new LoginCommand("admin@example.com", "nope"), CancellationToken.None);
        var unknownUser = await handler.HandleAsync(new LoginCommand("ghost@example.com", "nope"), CancellationToken.None);

        Assert.Equal(ErrorCodes.Auth.InvalidCredentials, wrongPassword.Error.Code);
        Assert.Equal(wrongPassword.Error, unknownUser.Error);
    }

    [Fact]
    public async Task Validator_requires_both_fields()
    {
        var errors = await new LoginCommandValidator().ValidateAsync(new LoginCommand("", ""), CancellationToken.None);

        Assert.Equal(2, errors.Count);
    }
}

public class SecuritySettingsAndDomainTests
{
    [Fact]
    public void Jwt_settings_reject_a_short_key_and_accept_a_good_one()
    {
        var settings = SecurityTestData.Jwt();
        Assert.True(JwtSettings.IsValid(settings));

        settings.SigningKey = "too-short";
        Assert.False(JwtSettings.IsValid(settings));
    }

    [Fact]
    public void Refresh_token_requires_utc_and_a_future_expiry()
    {
        var now = SecurityTestData.Utc(2026, 1, 1);

        Assert.Throws<ArgumentException>(() =>
            RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "h", new DateTime(2026, 1, 1), now.AddDays(1)));
        Assert.Throws<ArgumentException>(() =>
            RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "h", now, now));
    }

    [Fact]
    public void Revoke_is_first_wins()
    {
        var now = SecurityTestData.Utc(2026, 1, 1);
        var token = RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "h", now, now.AddDays(1));

        Assert.True(token.Revoke(now));
        Assert.False(token.Revoke(now.AddHours(1)));
        Assert.Equal(now, token.RevokedAtUtc);
        Assert.False(token.IsActive(now));
    }

    [Fact]
    public void Infrastructure_registers_the_security_services()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        Assert.IsType<Pbkdf2PasswordHasher>(provider.GetRequiredService<IPasswordHasher>());
        Assert.IsType<SecureTokenGenerator>(provider.GetRequiredService<ISecureTokenGenerator>());
        Assert.IsType<InMemoryRefreshTokenStore>(provider.GetRequiredService<IRefreshTokenStore>());
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void Every_auth_and_storage_error_code_has_a_translation(string culture)
    {
        var codes = new[] { typeof(ErrorCodes.Auth), typeof(ErrorCodes.Storage) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();
        Assert.NotEmpty(codes);

        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            var localizer = new ResourceMessageLocalizer();
            foreach (var code in codes)
                Assert.NotEqual("missing", localizer.Localize(code, "missing"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
