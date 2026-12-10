using System.Diagnostics;
using System.Diagnostics.Metrics;
using Monolith.Application.Common.Constants;

namespace Monolith.Application.Common.Behaviors;

/// <summary>BCL-only tracing/metrics primitives (no vendor SDK). They cost ~nothing until an exporter subscribes.</summary>
public static class ApplicationTelemetry
{
    public static readonly ActivitySource Source = new(TelemetryNames.ActivitySource);

    private static readonly Meter AppMeter = new(TelemetryNames.Meter);

    public static readonly Histogram<double> RequestDuration =
        AppMeter.CreateHistogram<double>(TelemetryNames.RequestDurationMetric, unit: "ms",
            description: "Duration of command/query handling, including pipeline behaviors.");
}
