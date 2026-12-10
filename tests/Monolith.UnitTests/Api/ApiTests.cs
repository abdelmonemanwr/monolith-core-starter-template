using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging.Abstractions;
using Monolith.Api.Constants;
using Monolith.Api.Contracts.Responses;
using Monolith.Api.Errors;
using Monolith.Api.Extensions;
using Monolith.Api.Logging;
using Monolith.Api.Middleware;
using Monolith.Application.Abstractions.Localization;
using Monolith.Domain.Constants;
using Monolith.Domain.Exceptions;
using Monolith.Domain.Results;
using Monolith.UnitTests.Support;

namespace Monolith.UnitTests.Api;

public class ApiResponseFactoryTests
{
    private static ApiResponseFactory Create(IMessageLocalizer? localizer = null) =>
        new(new FixedClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)), localizer ?? new FallbackLocalizer());

    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.Forbidden, 403)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    [InlineData(ErrorType.Failure, 500)]
    public void Maps_error_type_to_status(ErrorType type, int status) =>
        Assert.Equal(status, ApiResponseFactory.StatusCodeFor(type));

    [Fact]
    public void Failure_without_details_has_single_localized_error_and_message()
    {
        var response = Create(new MarkerLocalizer()).Failure(Error.NotFound("x.not_found", "missing"), "trace");

        Assert.False(response.Success);
        Assert.Equal("loc:x.not_found[]", response.Message);
        Assert.Equal("x.not_found", Assert.Single(response.Errors).Code);
        Assert.Equal("trace", response.TraceId);
    }

    [Fact]
    public void Failure_with_details_localizes_each_with_arguments_and_camel_cases_fields()
    {
        var error = Error.Validation(ErrorCodes.General.Validation, "bad",
            [ErrorDetail.MaxLength("Address.Street", 10)]);

        var response = Create(new MarkerLocalizer()).Failure(error, "t");

        var item = Assert.Single(response.Errors);
        Assert.Equal("address.street", item.Field); // every path segment is camel-cased
        Assert.Equal("loc:validation.max_length[Address.Street,10]", item.Message);
    }
}

public class ExceptionMapperTests
{
    [Fact]
    public void DomainException_uses_its_error_type_for_status()
    {
        var mapping = ExceptionMapper.Map(new DomainException(Error.Conflict("x.dup", "dup")));

        Assert.Equal(409, mapping.StatusCode);
        Assert.Equal("x.dup", mapping.Error.Code);
    }

    [Fact]
    public void Unknown_exception_is_500_and_never_leaks_its_message()
    {
        var mapping = ExceptionMapper.Map(new InvalidOperationException("secret connection string"));

        Assert.Equal(500, mapping.StatusCode);
        Assert.Equal(ErrorCodes.General.Unexpected, mapping.Error.Code);
        Assert.DoesNotContain("secret", mapping.Error.Description);
    }

    [Fact]
    public void BadHttpRequest_keeps_its_own_status()
    {
        var mapping = ExceptionMapper.Map(new BadHttpRequestException("too big", StatusCodes.Status413PayloadTooLarge));
        Assert.Equal(413, mapping.StatusCode);
    }

    [Theory]
    [InlineData(401, ErrorCodes.General.Unauthorized)]
    [InlineData(404, ErrorCodes.General.NotFound)]
    [InlineData(405, ErrorCodes.General.MethodNotAllowed)]
    [InlineData(422, ErrorCodes.General.MalformedRequest)]
    [InlineData(503, ErrorCodes.General.Unexpected)]
    public void HttpErrors_maps_status_to_code(int status, string code) =>
        Assert.Equal(code, HttpErrors.FromStatusCode(status).Code);
}

public class ModelStateErrorsTests
{
    [Fact]
    public void Converts_entries_and_hides_exception_details()
    {
        var state = new ModelStateDictionary();
        state.AddModelError("Name", "The Name field is required.");
        state.AddModelError("$.age", "placeholder");
        var entry = state["$.age"]!;
        entry.Errors.Clear();
        entry.Errors.Add(new InvalidOperationException("System.Int32 internals")); // binder/serializer failure shape

        var error = ModelStateErrors.ToError(state);

        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal(2, error.Details!.Count);
        Assert.Contains(error.Details, d => d is { Field: "Name", Description: "The Name field is required." });
        Assert.Contains(error.Details, d => d is { Field: "age", Description: "The value is invalid." });
    }
}

public class MiddlewareTests
{
    private static ApiResponseFactory Responses() =>
        new(new FixedClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)), new FallbackLocalizer());

    [Fact]
    public async Task CorrelationId_honours_well_formed_inbound_header()
    {
        var context = TestHttp.CreateContext();
        context.Request.Headers[CustomHeaderNames.CorrelationId] = "abc-123";

        await new CorrelationIdMiddleware(_ => Task.CompletedTask).InvokeAsync(context);

        Assert.Equal("abc-123", context.GetCorrelationId());
        Assert.Equal("abc-123", context.Response.Headers[CustomHeaderNames.CorrelationId].ToString());
    }

    [Fact]
    public async Task CorrelationId_replaces_malformed_header_with_trace_id()
    {
        var context = TestHttp.CreateContext();
        context.Request.Headers[CustomHeaderNames.CorrelationId] = "bad value\r\ninjected";

        await new CorrelationIdMiddleware(_ => Task.CompletedTask).InvokeAsync(context);

        Assert.Equal(context.GetTraceId(), context.GetCorrelationId());
    }

    [Fact]
    public async Task DomainException_becomes_enveloped_404()
    {
        var context = TestHttp.CreateContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new DomainException(Error.NotFound("product.not_found", "Product missing")),
            Responses(), NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(404, context.Response.StatusCode);
        using var json = await TestHttp.ReadJsonAsync(context);
        Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("product.not_found", json.RootElement.GetProperty("errors")[0].GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Unexpected_exception_becomes_generic_500()
    {
        var context = TestHttp.CreateContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("db password is hunter2"),
            Responses(), NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(500, context.Response.StatusCode);
        using var json = await TestHttp.ReadJsonAsync(context);
        Assert.DoesNotContain("hunter2", json.RootElement.GetRawText());
    }

    [Fact]
    public async Task Client_cancellation_yields_499_without_body()
    {
        using var cts = new CancellationTokenSource();
        var context = TestHttp.CreateContext();
        context.RequestAborted = cts.Token;
        cts.Cancel();

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(cts.Token),
            Responses(), NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(HttpStatus.ClientClosedRequest, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }
}

public class SensitiveDataRedactorTests
{
    [Fact]
    public void Masks_sensitive_keys_case_insensitively_and_keeps_others()
    {
        var keys = SensitiveDataRedactor.BuildKeySet(["custom"]);

        var result = SensitiveDataRedactor.RedactQuery(new QueryString("?page=2&Token=abc&custom=1"), keys);

        Assert.Equal("?page=2&Token=[REDACTED]&custom=[REDACTED]", result);
    }

    [Fact]
    public void Empty_query_yields_empty_string() =>
        Assert.Equal(string.Empty, SensitiveDataRedactor.RedactQuery(QueryString.Empty, SensitiveDataRedactor.BuildKeySet([])));
}
