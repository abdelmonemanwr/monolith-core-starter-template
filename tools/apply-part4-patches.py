#!/usr/bin/env python3
"""Applies the small additive edits Part 4 needs to existing Part 1-3 files. Run from the repo root, after copying the new files.
Idempotent (skips an edit whose marker is already present) and strict (aborts if an anchor is missing, so nothing is half-edited silently)."""
import sys, pathlib

def patch(path, anchor, new, marker):
    p = pathlib.Path(path)
    text = p.read_bytes().decode("utf-8")
    nl = "\r\n" if "\r\n" in text else "\n"
    fix = lambda s: s.replace("\r\n", "\n").replace("\n", nl)
    if marker in text:
        print(f"skip   {path} ({marker!r} already present)")
        return
    a = fix(anchor)
    if text.count(a) != 1:
        sys.exit(f"ABORT  {path}: anchor found {text.count(a)} times (expected 1):\n{anchor}")
    p.write_bytes(text.replace(a, fix(new)).encode("utf-8"))
    print(f"patched {path}")

patch("src/Monolith.Domain/Constants/ErrorCodes.cs",
'''        public const string InvalidPath = "storage.invalid_path";
    }
''',
'''        public const string InvalidPath = "storage.invalid_path";
    }

    public static class Idempotency
    {
        public const string KeyRequired = "idempotency.key_required";
        public const string KeyInvalid = "idempotency.key_invalid";
        public const string PayloadMismatch = "idempotency.payload_mismatch";
        public const string RequestInProgress = "idempotency.request_in_progress";
    }

    public static class Payment
    {
        public const string InvalidAmount = "payment.invalid_amount";
        public const string InvalidCurrency = "payment.invalid_currency";
        public const string InvalidStatusTransition = "payment.invalid_status_transition";
        public const string GatewayRejected = "payment.gateway_rejected";
        public const string GatewayUnavailable = "payment.gateway_unavailable";
    }
''', "class Idempotency")

patch("src/Monolith.Application/Common/Constants/SettingsSections.cs",
'    public const string Storage = "Storage";',
'''    public const string Storage = "Storage";
    public const string Persistence = "Persistence";
    public const string Idempotency = "Idempotency";
    public const string BackgroundJobs = "BackgroundJobs";''', "BackgroundJobs")

patch("src/Monolith.Application/Common/Constants/LogProperties.cs",
'    public const string TenantId = "TenantId";',
'''    public const string TenantId = "TenantId";
    public const string JobId = "JobId";
    public const string JobName = "JobName";''', "JobName")

patch("src/Monolith.Api/Constants/CustomHeaderNames.cs",
'    public const string IdempotencyKey = "Idempotency-Key";',
'''    public const string IdempotencyKey = "Idempotency-Key";

    /// <summary>Set to <see cref="ReplayedValue"/> on responses served from a stored outcome instead of a fresh execution.</summary>
    public const string IdempotencyReplayed = "Idempotency-Replayed";
    public const string ReplayedValue = "true";''', "IdempotencyReplayed")

patch("src/Monolith.Application/DependencyInjection.cs",
'''        typeof(ValidationBehavior<,>)
    ];''',
'''        typeof(ValidationBehavior<,>),
        typeof(IdempotencyBehavior<,>)
    ];''', "IdempotencyBehavior<,>")
patch("src/Monolith.Application/DependencyInjection.cs",
'validation -> [idempotency, Part 4 slots in here] -> handler.',
'validation -> idempotency (opt-in via IIdempotentCommand) -> handler.', "idempotency (opt-in")

f = "src/Monolith.Infrastructure/DependencyInjection.cs"
patch(f, 'using Monolith.Infrastructure.Localization;',
'''using Monolith.Infrastructure.Jobs;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Persistence;''', "Infrastructure.Persistence")
patch(f, '''        AddSettings(services, configuration);
        AddSecurity(services);''',
'''        AddSettings(services, configuration);

        // Before AddSecurity: the SQL provider registers EF stores that the TryAdd placeholders below must not replace.
        services.AddPersistence(configuration);
        AddSecurity(services);''', "AddPersistence(")
patch(f, '        services.TryAddSingleton<IFileStorageService, LocalFileStorageService>();',
'''        services.TryAddSingleton<IFileStorageService, LocalFileStorageService>();

        services.AddBackgroundJobs(configuration);''', "AddBackgroundJobs(")

f = "src/Monolith.Api/Extensions/ServiceCollectionExtensions.cs"
patch(f, 'using Monolith.Application.Abstractions.Context;',
'''using Monolith.Application.Abstractions.Context;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Infrastructure.Persistence;''', "Abstractions.Idempotency")
patch(f, '        services.AddScoped<IRequestContext, HttpRequestContext>();',
'''        services.AddScoped<IRequestContext, HttpRequestContext>();
        services.AddScoped<IIdempotencyContext, HttpIdempotencyContext>();''', "HttpIdempotencyContext")
patch(f, '.AddCheck("self", () => HealthCheckResult.Healthy(), tags: [HealthTags.Live]);',
'''.AddCheck("self", () => HealthCheckResult.Healthy(), tags: [HealthTags.Live])
            .AddPersistenceHealthCheck(HealthTags.Ready);''', "AddPersistenceHealthCheck")

en = '''  <data name="idempotency.key_required" xml:space="preserve"><value>The Idempotency-Key header is required for this operation.</value></data>
  <data name="idempotency.key_invalid" xml:space="preserve"><value>The Idempotency-Key is invalid.</value></data>
  <data name="idempotency.payload_mismatch" xml:space="preserve"><value>This Idempotency-Key was already used with a different request.</value></data>
  <data name="idempotency.request_in_progress" xml:space="preserve"><value>A request with this Idempotency-Key is still being processed.</value></data>
  <data name="payment.invalid_amount" xml:space="preserve"><value>The amount is invalid.</value></data>
  <data name="payment.invalid_currency" xml:space="preserve"><value>The currency must be a 3-letter ISO 4217 code.</value></data>
  <data name="payment.invalid_status_transition" xml:space="preserve"><value>The payment status change is not allowed.</value></data>
  <data name="payment.gateway_rejected" xml:space="preserve"><value>The payment was rejected by the payment provider.</value></data>
  <data name="payment.gateway_unavailable" xml:space="preserve"><value>The payment provider is currently unavailable. Please try again.</value></data>
</root>'''
ar = '''  <data name="idempotency.key_required" xml:space="preserve"><value>رأس Idempotency-Key مطلوب لهذه العملية.</value></data>
  <data name="idempotency.key_invalid" xml:space="preserve"><value>قيمة Idempotency-Key غير صالحة.</value></data>
  <data name="idempotency.payload_mismatch" xml:space="preserve"><value>تم استخدام هذا المفتاح من قبل مع طلب مختلف.</value></data>
  <data name="idempotency.request_in_progress" xml:space="preserve"><value>لا يزال طلب بنفس المفتاح قيد المعالجة.</value></data>
  <data name="payment.invalid_amount" xml:space="preserve"><value>المبلغ غير صالح.</value></data>
  <data name="payment.invalid_currency" xml:space="preserve"><value>يجب أن تكون العملة رمزاً من 3 أحرف وفق معيار ISO 4217.</value></data>
  <data name="payment.invalid_status_transition" xml:space="preserve"><value>لا يُسمح بتغيير حالة الدفع هذا.</value></data>
  <data name="payment.gateway_rejected" xml:space="preserve"><value>تم رفض عملية الدفع من قبل مزود الدفع.</value></data>
  <data name="payment.gateway_unavailable" xml:space="preserve"><value>مزود الدفع غير متاح حالياً. يرجى المحاولة مرة أخرى.</value></data>
</root>'''
patch("src/Monolith.Infrastructure/Localization/Resources/Messages.resx", "</root>", en, "idempotency.key_required")
patch("src/Monolith.Infrastructure/Localization/Resources/Messages.ar.resx", "</root>", ar, "idempotency.key_required")

patch("src/Monolith.Api/appsettings.json", '  "AllowedHosts": "*",',
'''  "AllowedHosts": "*",
  "ConnectionStrings": {
    "Default": ""
  },
  "Persistence": {
    "Provider": "SqlServer",
    "CommandTimeoutSeconds": 30,
    "ApplyMigrationsOnStartup": false
  },
  "Idempotency": {
    "RetentionHours": 24,
    "LockTimeoutSeconds": 60
  },
  "BackgroundJobs": {
    "Enabled": true,
    "WorkerCount": 2,
    "QueueCapacity": 1000,
    "SchedulerPollSeconds": 5,
    "RefreshTokenPurgeIntervalMinutes": 60,
    "RefreshTokenRetentionDays": 7,
    "IdempotencyPurgeIntervalMinutes": 60
  },''', '"Persistence"')

# Directory.Packages.props ships as a full file in the zip (EF + security pins); nothing to patch here.

patch("src/Monolith.Infrastructure/Monolith.Infrastructure.csproj",
'    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />',
'''    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" />''', "EntityFrameworkCore.SqlServer")

patch("src/Monolith.Api/Monolith.Api.csproj",
'    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />',
'''    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />
    <!-- Design-time only (dotnet ef uses the Api as startup project); never flows to consumers or the published output. -->
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers</IncludeAssets>
    </PackageReference>''', "EntityFrameworkCore.Design")

patch("tests/Monolith.UnitTests/Monolith.UnitTests.csproj",
'    <PackageReference Include="xunit" />',
'''    <PackageReference Include="xunit" />
    <!-- Real SQL engine in memory: ExecuteUpdate/ExecuteDelete and unique-key behavior are not supported by the EF InMemory provider. -->
    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" />''', "EntityFrameworkCore.Sqlite")
print("all patches applied")
