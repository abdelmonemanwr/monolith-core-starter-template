# Part 3 – Security, Auth & Static Files / Media Storage

Adds JWT access tokens + rotating refresh tokens, roles/permission/resource authorization, an external-identity-provider
extension point, and a validated file-storage abstraction (local disk) served through a locked-down static-files setup.
Append this section to the root `README.md` (same format as Part 2) when approved.

## First run (new required secret)

The app now **fails at startup** without a JWT signing key (by design: `ValidateOnStart`, no secret in source control).

```bash
cd src/Monolith.Api
dotnet user-secrets set "Auth:Jwt:SigningKey" "$(openssl rand -base64 48)"
# optional dev user for the placeholder user directory (hashed at startup, never stored in plain text):
dotnet user-secrets set "Auth:Dev:Users:0:Email" "admin@example.com"
dotnet user-secrets set "Auth:Dev:Users:0:Password" "<your dev password>"
dotnet user-secrets set "Auth:Dev:Users:0:Roles:0" "Admin"
dotnet user-secrets set "Auth:Dev:Users:0:Permissions:0" "media.upload"
```
Production: `Auth__Jwt__SigningKey` as an environment variable / vault reference.

## What was added

```
Domain/     Constants/{Roles,Permissions,AppClaimTypes}, Enums/MediaCategory, Security/RefreshToken (+ ErrorCodes.Auth/Storage)
Application/
  Abstractions/Security   UserIdentity, IUserDirectory, IExternalIdentityProvider, IOwnedResource,
                          IAccessTokenService, ISecureTokenGenerator, IPasswordHasher, IRefreshTokenStore
  Abstractions/Storage    IFileStorageService, KnownFileTypes (extension -> content type + magic-byte check), StorageErrors
  Common/Settings         JwtSettings, RefreshTokenSettings, DevUsersSettings, StorageSettings
  Features/Auth           AuthSessionService (issue/rotate/revoke) + Login, RefreshToken, RevokeRefreshToken, ExternalLogin commands
  Features/Media          MediaUploadPolicy + UploadMedia command
Infrastructure/
  Security                JwtAccessTokenService (HS256), Pbkdf2PasswordHasher, SecureTokenGenerator,
                          InMemoryRefreshTokenStore + InMemoryUserDirectory (placeholders until persistence)
  Storage                 LocalFileStorageService
Api/
  Authorization           [HasPermission] + dynamic policy provider, OwnerOrAdmin resource handler
  Controllers             AuthController, MediaController (SystemController now [AllowAnonymous])
  Extensions              AddApiSecurity / AddApiStorage, UseMediaStaticFiles (pipeline updated)
tests/                    Security, Storage, Api/AuthorizationTests
```

## Endpoints

| Method + route | Auth | Notes |
|---|---|---|
| `POST /api/v1/auth/login` | anonymous | `{email, password}` -> `AuthTokens` |
| `POST /api/v1/auth/refresh` | anonymous | `{refreshToken}`; rotates, returns a new pair |
| `POST /api/v1/auth/logout` | anonymous | `{refreshToken}`; ends the whole session, always succeeds |
| `POST /api/v1/auth/external/{provider}` | anonymous | `{credential}`; 400 until an `IExternalIdentityProvider` is registered |
| `GET /api/v1/auth/me` | bearer | claims view of the caller |
| `POST /api/v1/media` | bearer + `media.upload` | multipart: `file`, `category` (`Image`/`Document`) |
| `GET /media/{category}/{yyyy}/{MM}/{name}` | public | static files, uploads only |

## Key behavior

- **Access token**: HS256, 15 min, claims `sub, email, jti, role*, permission*`; validation pins issuer, audience, algorithm, lifetime, key. `MapInboundClaims=false`, so claim names stay as issued.
- **Refresh token**: 256-bit random, only its SHA-256 is stored, 14 days. Each refresh retires the presented token and issues a new one in the same family. Presenting a retired token (or losing a concurrent-refresh race) revokes the family. Roles/permissions are reloaded from `IUserDirectory` on every refresh.
- **Authorization**: secure by default (fallback policy = authenticated). Opt out with `[AllowAnonymous]`; health probes and OpenAPI are explicitly anonymous. `AdminOnly` policy, `[HasPermission(Permissions.X)]` (no policy registration needed), and `ResourceOwnerOrAdmin` for `IAuthorizationService.AuthorizeAsync(User, resource, AuthPolicies.ResourceOwnerOrAdmin)` on anything implementing `IOwnedResource`.
- **External providers**: implement `IExternalIdentityProvider` (validate the provider token yourself), register it, done. Linking to a local user is `IUserDirectory.ResolveExternalAsync`; the placeholder only links verified emails.
- **Uploads**: the policy checks extension in category allow-list, Content-Type matches the extension, real size, and the file's magic bytes. Stored name is server-generated (`{guid}.{ext}`), folder is `{category}/{yyyy}/{MM}`. SVG/HTML are not supported on purpose.
- **Static files**: only the storage root under `/media`; no wwwroot, no directory browsing, unknown extensions 404, `nosniff`, `default-src 'none'; sandbox`, `Cache-Control: public`.
- Time: all token/refresh timestamps come from `IDateTimeProvider` (UTC). JwtBearer's own lifetime check uses the system clock.

## Configuration keys

| Key | Default | Notes |
|---|---|---|
| `Auth:Jwt:SigningKey` | *(none, required)* | >= 32 bytes; secret |
| `Auth:Jwt:Issuer` / `Audience` | `Monolith.Api` / `Monolith.Clients` | required |
| `Auth:Jwt:AccessTokenMinutes` | `15` | 1-60 |
| `Auth:Jwt:ClockSkewSeconds` | `30` | 0-300 |
| `Auth:RefreshToken:LifetimeDays` | `14` | 1-90 |
| `Auth:Dev:Users` | `[]` | dev seed for the placeholder directory (user-secrets) |
| `Storage:Local:RootPath` | `storage` | relative to content root |
| `Storage:Local:RequestPath` / `CacheSeconds` | `/media` / `3600` | |
| `Storage:Categories:{Image,Document}:MaxSizeBytes` / `AllowedExtensions` | see `appsettings.json` | all categories required; size <= 12 MB ceiling; extensions from `KnownFileTypes` |

## Packages

`Microsoft.AspNetCore.Authentication.JwtBearer 10.0.0` (Api, Infrastructure), `Microsoft.Extensions.Options 10.0.0` (Application). Baseline pins; bump to the latest 10.0.x and run `dotnet list package --vulnerable --include-transitive` (if a `Microsoft.IdentityModel.*` advisory shows up, add a pin in the "Security pins" group).
Infrastructure now has `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, so its explicit `Microsoft.Extensions.Configuration.Abstractions` reference was removed (NU1510).

## Decisions to confirm at review

1. **Secure-by-default fallback policy** (changes Part 2 only by adding explicit anonymous markers to ping/health/openapi).
2. **In-memory `IRefreshTokenStore` / `IUserDirectory`** are placeholders; the persistence part swaps them. Dev users come from user-secrets, not source.
3. **HS256 symmetric key** (single issuer/validator). Move to RS256/ES256 + JWKS if other services must validate tokens.
4. **Reuse = revoke whole family.** A client that retries a refresh after a timeout gets signed out; Part 4 idempotency or a short grace window could soften this.
5. **Uploads are public by URL** (unguessable names). Private files: don't serve them statically; add an authenticated endpoint on `IFileStorageService.OpenReadAsync`.
6. **12 MB request ceiling** is a constant (`StorageLimits`), because `[RequestSizeLimit]` needs one; per-category limits are configurable below it.
7. **Not included**: login rate limiting / lockout (use `AddRateLimiter` or the gateway), MFA, password reset, email confirmation, claims-based tenant policies.
8. Use-case validators live in the same file as their command/handler (less file noise); say if you prefer the Part 1 template split.

## Not yet

Persistence, payments, idempotency store, background jobs (refresh-token purge hooks into `IRefreshTokenStore.PurgeExpiredAsync`), integration tests.
