using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Monolith.Application.Abstractions.Localization;
using Monolith.Application.Abstractions.Time;
using Monolith.Domain.Constants;
using Monolith.Infrastructure;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Time;

namespace Monolith.UnitTests.Infrastructure;

// NOTE: zone tests need tzdata (+ICU) on Linux/containers; Windows and full dev machines have it.
public class TimeZoneServiceTests
{
    private readonly TimeZoneService _sut = new();

    [Theory]
    [InlineData("")]
    [InlineData("../../etc/passwd")]
    [InlineData("Not/AZone")]
    public void Unknown_or_hostile_ids_fail_without_throwing(string id)
    {
        var result = _sut.Resolve(id);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.Time.UnknownTimeZone, result.Error.Code);
    }

    [Fact]
    public void Overlong_id_is_rejected() =>
        Assert.True(_sut.Resolve(new string('a', 200)).IsFailure);

    [Fact]
    public void Utc_resolves_and_has_zero_offset()
    {
        var local = _sut.ToLocal(new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc), "UTC");
        Assert.Equal(TimeSpan.Zero, local.Value.Offset);
    }

    [Fact]
    public void Iana_and_windows_ids_agree()
    {
        var utc = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

        var iana = _sut.ToLocal(utc, "Africa/Cairo").Value;
        var windows = _sut.ToLocal(utc, "Egypt Standard Time").Value;

        Assert.Equal(iana, windows);
        Assert.Equal(TimeSpan.FromHours(2), iana.Offset); // January: standard time
    }

    [Fact]
    public void ToLocal_rejects_non_utc_input() =>
        Assert.Throws<ArgumentException>(() => _sut.ToLocal(new DateTime(2026, 1, 1), "UTC"));

    [Fact]
    public void ToUtc_rejects_non_unspecified_input() =>
        Assert.Throws<ArgumentException>(() =>
            _sut.ToUtc(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "UTC"));

    [Fact]
    public void ToUtc_fails_for_dst_gap()
    {
        // US DST began 2026-03-08 02:00 -> 03:00; 02:30 never happened in New York.
        var result = _sut.ToUtc(new DateTime(2026, 3, 8, 2, 30, 0), "America/New_York");

        Assert.Equal(ErrorCodes.Time.InvalidLocalTime, result.Error.Code);
    }

    [Fact]
    public void ToUtc_resolves_ambiguous_time_to_standard_time()
    {
        // 2026-11-01 01:30 happens twice in New York; .NET picks standard time (UTC-5).
        var result = _sut.ToUtc(new DateTime(2026, 11, 1, 1, 30, 0), "America/New_York");

        Assert.Equal(new DateTime(2026, 11, 1, 6, 30, 0, DateTimeKind.Utc), result.Value);
        Assert.Equal(DateTimeKind.Utc, result.Value.Kind);
    }
}

public class LocalizationTests
{
    private readonly ResourceMessageLocalizer _sut = new();

    private string InCulture(string culture, string key, string fallback, params string[] args)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            return _sut.Localize(key, fallback, args);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void English_is_the_neutral_resource() =>
        Assert.Equal("The requested resource was not found.", InCulture("en", ErrorCodes.General.NotFound, "fb"));

    [Fact]
    public void Arabic_is_returned_for_ar_and_regional_variants()
    {
        var ar = InCulture("ar", ErrorCodes.General.NotFound, "fb");

        Assert.NotEqual("fb", ar);
        Assert.NotEqual(InCulture("en", ErrorCodes.General.NotFound, "fb"), ar);
        Assert.Equal(ar, InCulture("ar-EG", ErrorCodes.General.NotFound, "fb"));
    }

    [Fact]
    public void Unsupported_culture_falls_back_to_english() =>
        Assert.Equal(InCulture("en", ErrorCodes.General.NotFound, "fb"), InCulture("fr", ErrorCodes.General.NotFound, "fb"));

    [Fact]
    public void Unknown_key_returns_fallback() =>
        Assert.Equal("fallback text", InCulture("en", "product.not_found", "fallback text"));

    [Fact]
    public void Arguments_are_formatted() =>
        Assert.Equal("'Name' must be at most 5 characters.", InCulture("en", ErrorCodes.Validation.MaxLength, "fb", "Name", "5"));
}

public class InfrastructureRegistrationTests
{
    [Fact]
    public void Registers_localizer_and_time_zone_service()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        Assert.IsType<ResourceMessageLocalizer>(provider.GetRequiredService<IMessageLocalizer>());
        Assert.IsType<TimeZoneService>(provider.GetRequiredService<ITimeZoneService>());
        Assert.Equal(DateTimeKind.Utc, provider.GetRequiredService<IDateTimeProvider>().UtcNow.Kind);
    }
}
