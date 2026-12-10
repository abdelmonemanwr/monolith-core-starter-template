namespace Monolith.Application.Common.Constants;

/// <summary>
/// Vendor-neutral telemetry names. Any exporter subscribes by name, e.g. with OpenTelemetry in the composition root:
/// <c>.WithTracing(t =&gt; t.AddSource(TelemetryNames.ActivitySource))</c> / <c>.WithMetrics(m =&gt; m.AddMeter(TelemetryNames.Meter))</c>.
/// </summary>
public static class TelemetryNames
{
    public const string ActivitySource = "Monolith.Application";
    public const string Meter = "Monolith.Application";
    public const string RequestDurationMetric = "monolith.request.duration";

    public static class Tags
    {
        public const string RequestName = "app.request.name";
        public const string Outcome = "app.request.outcome";
        public const string ErrorCode = "app.error.code";
    }

    public static class Outcomes
    {
        public const string Success = "success";
        public const string Failure = "failure";
        public const string Exception = "exception";
    }
}
