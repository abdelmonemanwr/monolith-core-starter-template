# Monolith Starter Template

ASP.NET Core Web API monolith using **Onion Architecture** + **CQRS**, targeting `net10.0`.
This README covers **Part 1 – Scaffold & Foundations**. Later parts add their own sections/READMEs.

## Structure

```
global.json                 SDK pin (10.0.100, rollForward latestFeature)
Directory.Build.props       Shared TFM, nullable, warnings-as-errors, XML docs
Directory.Packages.props    Central Package Management (all versions live here)
Monolith.slnx
src/
  Monolith.Domain           Entities, Result/Error, domain events, UTC guard. No references.
  Monolith.Application      CQRS contracts, IDateTimeProvider, paging models, handler registration -> Domain
  Monolith.Infrastructure   SystemDateTimeProvider (TimeProvider-backed) -> Application
  Monolith.Api              Controllers, ApiResponse envelope, Program.cs (composition root) -> Application + Infrastructure
Templates/                  Copy-ready CQRS / Endpoint / Notification starters (see Templates/README.md)
```

Dependency direction is enforced by the project-reference graph: Domain has none; Application cannot see Infrastructure; only Api references both.

## Conventions established

- **UTC only.** `IDateTimeProvider.UtcNow` is the sole clock (backed by `TimeProvider`, so tests can use `FakeTimeProvider`). `UtcDateTime.EnsureUtc` rejects `Unspecified`/`Local` values entering the domain; `SpecifyUtc` is the explicit persistence-boundary escape hatch. Time zone conversion is deferred to Part 2 (`ITimeZoneService`).
- **No magic strings.** `ErrorCodes` (Domain), `PaginationDefaults` (Application), `ApiRoutes` / `CustomHeaderNames` (Api); enums for `ErrorType`, `ServiceStatus`, serialized as strings.
- **Expected failures are values.** Handlers return `Result` / `Result<T>`; `ApiControllerBase` maps `ErrorType` -> HTTP status in one place.
- **Envelope.** Every response is `ApiResponse<T>`: `success, message, data, errors[], traceId, timestampUtc`. Lists use `PagedResult<T>` (`items, pageNumber, pageSize, totalCount, totalPages, hasPreviousPage, hasNextPage`); `PaginationRequest` clamps caller input.
- **CQRS.** `ICommand`, `ICommand<T>`, `IQuery<T>` plus matching handlers. Handlers are auto-registered (scoped) by `AddApplication()`; controllers inject handlers directly for now.

## Configuration keys

None introduced in Part 1 (only the default `Logging` / `AllowedHosts`). `AddInfrastructure(IConfiguration)` is already in place for later parts to bind options.

## Usage

```bash
dotnet build
dotnet run --project src/Monolith.Api
# GET https://localhost:<port>/api/v1/system/ping  -> ApiResponse<PingResponse>
```

New feature: copy from `Templates/`, replace `{{Feature}}`, `{{Entity}}`, `{{entity}}`, drop the `.template` suffix.

## Decisions to confirm at review

1. **No MediatR.** Own minimal CQRS interfaces (MediatR is commercial from v13; keeps Part 1 dependency-free). Pipeline behaviors would be decorators or a small dispatcher added with validation/logging/idempotency. Say if you prefer a library.
2. **Envelope lives in Api**, `PagedResult<T>` in Application (it is a query return type and is nested inside the envelope's `data`).
3. **`TreatWarningsAsErrors=true`** from day one; relax per-rule in `.editorconfig` if an analyzer is too noisy.
4. **Package versions** (`10.0.0`) are baseline pins; bump to the latest 10.0.x patch.
5. `[ApiController]` automatic 400s and unhandled exceptions are **not yet** wrapped in the envelope; that is Part 2 (global exception handling).

## Not in Part 1

Persistence, middlewares/exception handling, logging, localization, auth, storage, payments, idempotency, background jobs, tests project.
