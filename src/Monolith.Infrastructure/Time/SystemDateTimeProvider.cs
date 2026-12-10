using Monolith.Application.Abstractions.Time;

namespace Monolith.Infrastructure.Time;

/// <summary>
/// Production clock. Delegates to <see cref="TimeProvider"/> (built into .NET) so tests can swap in
/// <c>FakeTimeProvider</c> and advance time without a custom fake.
/// </summary>
internal sealed class SystemDateTimeProvider(TimeProvider timeProvider) : IDateTimeProvider
{
    // GetUtcNow().UtcDateTime yields Kind=Utc, which the domain's UtcDateTime.EnsureUtc guard requires.
    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly UtcToday => DateOnly.FromDateTime(UtcNow);
}
