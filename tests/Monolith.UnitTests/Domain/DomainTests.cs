using Monolith.Domain.Common;
using Monolith.Domain.Constants;
using Monolith.Domain.Exceptions;
using Monolith.Domain.Results;
using Monolith.Domain.Time;

namespace Monolith.UnitTests.Domain;

public class UtcDateTimeTests
{
    [Fact]
    public void EnsureUtc_accepts_utc() =>
        Assert.Equal(DateTimeKind.Utc, UtcDateTime.EnsureUtc(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Kind);

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void EnsureUtc_rejects_non_utc(DateTimeKind kind) =>
        Assert.Throws<ArgumentException>(() => UtcDateTime.EnsureUtc(new DateTime(2026, 1, 1, 0, 0, 0, kind)));

    [Fact]
    public void SpecifyUtc_stamps_unspecified_without_shifting_ticks()
    {
        var raw = new DateTime(2026, 5, 5, 10, 0, 0, DateTimeKind.Unspecified);
        var result = UtcDateTime.SpecifyUtc(raw);

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(raw.Ticks, result.Ticks);
    }

    [Fact]
    public void SpecifyUtc_rejects_local() =>
        Assert.Throws<ArgumentException>(() => UtcDateTime.SpecifyUtc(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local)));

    [Fact]
    public void FromOffset_applies_the_offset()
    {
        var value = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2));
        Assert.Equal(new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), UtcDateTime.FromOffset(value));
    }
}

public class ResultTests
{
    private static readonly Error Sample = Error.NotFound("x.not_found", "missing");

    [Fact]
    public void Success_has_no_error()
    {
        var result = Result.Success();
        Assert.True(result.IsSuccess);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_carries_error()
    {
        var result = Result.Failure(Sample);
        Assert.True(result.IsFailure);
        Assert.Equal(Sample, result.Error);
    }

    [Fact]
    public void Failure_with_none_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => Result.Failure(Error.None));

    [Fact]
    public void Generic_success_exposes_value() => Assert.Equal(42, Result.Success(42).Value);

    [Fact]
    public void Generic_failure_value_throws() =>
        Assert.Throws<InvalidOperationException>(() => Result.Failure<int>(Sample).Value);

    [Fact]
    public void Implicit_conversions_work()
    {
        Result<int> ok = 7;
        Result<int> failed = Sample;

        Assert.True(ok.IsSuccess);
        Assert.True(failed.IsFailure);
    }

    [Fact]
    public void CreateFailure_builds_both_shapes_without_reflection()
    {
        Assert.True(Build<Result>().IsFailure);
        Assert.Equal(Sample, Build<Result<Guid>>().Error);

        static T Build<T>() where T : Result, IFailureFactory<T> => T.CreateFailure(Sample);
    }
}

public class ErrorTests
{
    [Fact]
    public void Validation_keeps_details()
    {
        var error = Error.Validation(ErrorCodes.General.Validation, "bad", [ErrorDetail.Required("Name")]);

        Assert.Equal(ErrorType.Validation, error.Type);
        var detail = Assert.Single(error.Details!);
        Assert.Equal(ErrorCodes.Validation.Required, detail.Code);
        Assert.Equal(new[] { "Name" }, detail.Arguments);
    }

    [Fact]
    public void MaxLength_formats_arguments_culture_invariantly()
    {
        var detail = ErrorDetail.MaxLength("Name", 1000);
        Assert.Equal(new[] { "Name", "1000" }, detail.Arguments);
    }

    [Fact]
    public void DomainException_exposes_error()
    {
        var error = Error.Conflict("x.conflict", "dup");
        var exception = new DomainException(error);

        Assert.Equal(error, exception.Error);
        Assert.Equal("dup", exception.Message);
    }
}

public class EventAndAuditTests
{
    private sealed record Happened(DateTime At) : DomainEvent(At);

    private sealed class Thing : AuditableEntity<Guid>;

    [Fact]
    public void DomainEvent_rejects_non_utc() =>
        Assert.Throws<ArgumentException>(() => new Happened(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local)));

    [Fact]
    public void DomainEvent_has_utc_time_and_id()
    {
        var at = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var evt = new Happened(at);

        Assert.Equal(at, evt.OccurredOnUtc);
        Assert.NotEqual(Guid.Empty, evt.EventId);
    }

    [Fact]
    public void Auditable_stamps_require_utc()
    {
        var thing = new Thing();
        thing.StampCreated(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Throws<ArgumentException>(() => thing.StampUpdated(new DateTime(2026, 1, 1)));
    }
}
