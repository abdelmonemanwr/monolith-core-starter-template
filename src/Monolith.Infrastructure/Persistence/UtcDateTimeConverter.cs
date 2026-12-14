using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Monolith.Domain.Time;

namespace Monolith.Infrastructure.Persistence;

/// <summary>
/// Write: unchanged (the domain already enforced UTC via <c>UtcDateTime.EnsureUtc</c>). Read: stamps Kind=Utc on the
/// Unspecified value the provider returns, without shifting ticks. This is the persistence-boundary use of
/// <c>UtcDateTime.SpecifyUtc</c> that Part 1 reserved; it is valid because every column here stores UTC.
/// </summary>
public sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(value => value, value => UtcDateTime.SpecifyUtc(value));
