# Monolith Starter Template

ASP.NET Core Web API monolith using **Onion Architecture** + **CQRS**, targeting `net10.0`.
Built one part at a time: **Part 1 – Scaffold & Foundations**, **Part 2 – Middlewares, Logging, Time & Localization** (below).

## Structure

```
global.json                 SDK pin (10.0.100, rollForward latestFeature)
Directory.Build.props       Shared TFM, nullable, warnings-as-errors, XML docs
Directory.Packages.props    Central Package Management (all versions live here, incl. the Microsoft.OpenApi security pin)
Monolith.slnx
src/
  Monolith.Domain           Entities, Result/Error/ErrorDetail, DomainException, domain events, UTC guard. No references.
  Monolith.Application      CQRS contracts + pipeline behaviors, validators, IDateTimeProvider/ITimeZoneService/IMessageLocalizer/IRequestContext -> Domain
  Monolith.Infrastructure   Clock, TimeZoneService, resx localizer -> Application
  Monolith.Api              Controllers, envelope, middlewares, Program.cs (composition root) -> Application + Infrastructure
tests/
  Monolith.UnitTests        xUnit: Domain guards, Result<T>, pipeline, time zones, localization, middlewares
Templates/                  Copy-ready CQRS (now incl. validator) / Endpoint / Notification starters
```

Dependency direction is enforced by the project-reference graph: Domain has none; Application cannot see Infrastructure; only Api references both.

## Part 1 conventions (unchanged)

- **UTC only.** `IDateTimeProvider.UtcNow` is the sole clock; `UtcDateTime.EnsureUtc` rejects `Unspecified`/`Local`; `SpecifyUtc` is the persistence-boundary escape hatch.
- **No magic strings.** `ErrorCodes`, `PaginationDefaults`, `ApiRoutes`, `CustomHeaderNames`, enums serialized as strings.
- **Expected failures are values.** Handlers return `Result`/`Result<T>`.
- **Envelope.** `ApiResponse<T>`: `success, message, data, errors[], traceId, timestampUtc`; lists use `PagedResult<T>`.
- **CQRS.** `ICommand`, `ICommand<T>`, `IQuery<T>` + handlers, auto-registered by `AddApplication()`; no MediatR.

---

# Part 2 – Middlewares, Exception Handling, Logging, Time & Localization

## Request pipeline (documented in `WebApplicationExtensions.UseApiPipeline`)

| # | Component | Why here |
|---|---|---|
| 1 | `CorrelationIdMiddleware` | first, so every log line/response has the id |
| 2 | `RequestLoggingMiddleware` | wraps the rest: scope enrichment + one summary line with the final status |
| 3 | `UseRequestLocalization` | before exception handling so errors are already in the caller's language |
| 4 | `GlobalExceptionMiddleware` | any exception -> envelope + trace id |
| 5 | `UseStatusCodePages` | bodiless 401/403/404/405/415 -> envelope |
| 6 | HTTPS redirection, then endpoints | Part 3 inserts authN/authZ before endpoints |

All errors share one path (`ApiResponseFactory`): exceptions, `Result` failures, `[ApiController]` automatic 400s (per-field errors), and routing/auth status codes.
Exception mapping: `DomainException` -> status from its `ErrorType`; `BadHttpRequestException` -> its own 4xx; client abort -> 499, no body; anything else -> generic 500 (message never leaked). Domain failures log at Warning without stack trace; only 5xx log at Error.

## CQRS pipeline (no dispatcher, no reflection at call time)

Behaviors are applied as **decorators** around the existing handler interfaces, so controllers/templates still inject `ICommandHandler<,>`/`IQueryHandler<,>` unchanged.
Order (first = outermost), set in `Application/DependencyInjection.cs`:
`Telemetry -> Logging -> Validation -> (Idempotency, Part 4) -> handler`.
`IPipelineBehavior<TRequest,TResult>` + `IFailureFactory<TResult>` (static abstract) let a behavior short-circuit with a typed failure without reflection.
Validators: implement `IValidator<T>` (async, returns `ErrorDetail`s); auto-registered; see `Templates/CqrsFeature/*.Validator.cs.template`.

## Logging & observability

- Abstraction = `Microsoft.Extensions.Logging` (`ILogger<T>`); swap in Serilog etc. in `Program.cs` without touching layers.
- Scope on every request: `CorrelationId, TraceId, UserId, TenantId` (values read lazily, so UserId is right after Part 3 auth). `Logging:Console:IncludeScopes` is on in `appsettings.json`.
- Redaction by omission: bodies/headers/command payloads are never logged; query-string secrets are masked (`SensitiveDataRedactor`, extendable via config).
- Tracing/metrics hooks are BCL-only (`ActivitySource`, `Meter`) named in `TelemetryNames`. Export with e.g. `AddSource(TelemetryNames.ActivitySource)` / `AddMeter(TelemetryNames.Meter)` in the composition root.
- Health: `GET /health/live` (self), `GET /health/ready` (empty until later parts add `HealthTags.Ready` checks). Plain status codes, outside the envelope.

## Time zones

`ITimeZoneService`: `Resolve`, `ToLocal(utc, zoneId) -> DateTimeOffset`, `ToUtc(localUnspecified, zoneId)`. IANA and Windows ids both work (needs tzdata+ICU on Linux). Unknown id / DST-gap time are failed `Result`s; wrong `DateTimeKind` throws (it is a bug). Ambiguous times resolve to standard time. Failed lookups are not cached and ids are length/charset-checked.

## Localization

Culture from `X-Language` header, then `Accept-Language`, else default. `IMessageLocalizer` resolves **error code = resource key** from `Infrastructure/Localization/Resources/Messages[.ar].resx`; codes with no entry keep their default description (so feature errors work without translations). Add a language = add `Messages.{culture}.resx` + list it in config.
Keep `validation.invalid` out of the resx on purpose (it carries framework-specific messages).

## Configuration keys

| Key | Default | Notes |
|---|---|---|
| `Localization:DefaultCulture` | `en` | must be in `SupportedCultures` (validated on start) |
| `Localization:SupportedCultures` | `["en","ar"]` | no code default (binder appends to arrays) |
| `RequestLogging:SlowRequestThresholdMs` | `1000` | slower requests log at Warning |
| `RequestLogging:SensitiveQueryKeys` | `[]` | added to built-in list |
| `Logging:Console:IncludeScopes` | `true` | show enrichment scope in console |

## Security fix

`Microsoft.OpenApi` pinned to `2.7.5` in `Directory.Packages.props` (GHSA-v5pm-xwqc-g5wc / CVE-2026-49451; fixed in 2.7.5 and 3.5.4). Stays on 2.x because `Microsoft.AspNetCore.OpenApi` 10.x targets 2.x. Transitive pinning (already enabled) forces the version. Remove the pin when the OpenApi package raises its own floor.

## Decisions to confirm at review

1. **Decorator pipeline instead of a dispatcher/`ISender`.** Typed, no reflection at call time, no controller changes. Say if you want a mediator-style `ISender` on top.
2. **`Error` gained optional `Details`** (`ErrorDetail`) and `Result` implements `IFailureFactory<>`: additive, existing call sites compile unchanged. `ApiResponse.message` is now populated on failures.
3. **Custom exception middleware** instead of `UseExceptionHandler`/`IExceptionHandler`, for log-level control.
4. **Idempotency** is only a reserved pipeline slot here; implementation stays in Part 4.
5. Test package versions (`xunit 2.9.3`, `Test.Sdk 17.14.1`, `runner 3.1.0`) are baseline pins; bump after `dotnet list package --outdated`. No FluentAssertions on purpose (commercial from v8).

## Not yet

Persistence, auth/security, static files/storage, payments, idempotency store, background jobs, integration tests.
