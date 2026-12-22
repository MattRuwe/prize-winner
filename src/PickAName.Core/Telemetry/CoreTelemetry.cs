using System.Diagnostics;

namespace PickAName.Core.Telemetry;

/// <summary>
/// Core's trace source. Circuit events and the expiry timer run with no request, so no
/// <see cref="Activity"/> is current; the activity recorder starts one from here so every event still
/// carries a trace id (CAP-03 plan A14, NF-ACT-02). ServiceDefaults adds this name to tracing.
/// </summary>
public static class CoreTelemetry
{
    public const string ActivitySourceName = "PickAName.Core";

    public static readonly ActivitySource Source = new(ActivitySourceName);
}
