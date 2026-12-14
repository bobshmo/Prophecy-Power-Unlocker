using System.Globalization;
using System.Text;

namespace NvpwrControlBlackwell;

internal static class TelemetryValidation
{
    internal static bool InRange(double? value, double min, double max) =>
        value.HasValue && double.IsFinite(value.Value) && value >= min && value <= max;

    private static void Clean(ref double? value, double min, double max, string name, string source, StringBuilder errors)
    {
        if (!value.HasValue || InRange(value, min, max)) return;
        errors.Append(source).Append(": rejected ").Append(name).Append('=')
            .Append(value.Value.ToString("R", CultureInfo.InvariantCulture)).Append("; ");
        value = null;
    }

    internal static void Normalize(TelemetryState t, string source, StringBuilder errors)
    {
        Clean(ref t.UtilizationPct, 0, 100, "GPU utilization", source, errors);
        Clean(ref t.PowerW, 0, 2000, "GPU power", source, errors);
        Clean(ref t.GpuTempC, -40, 150, "GPU temperature", source, errors);
        Clean(ref t.HotspotTempC, -40, 150, "hotspot", source, errors);
        Clean(ref t.MemoryTempC, -40, 150, "memory temperature", source, errors);
        Clean(ref t.CoreClockMHz, 0, 20000, "graphics clock", source, errors);
        Clean(ref t.MemoryClockMHz, 0, 100000, "memory clock", source, errors);
        Clean(ref t.VoltageV, 0, 3, "voltage", source, errors);
        if (t.Power != null)
        {
            Clean(ref t.Power.CurrentW, 0.001, 2000, "CURRENT", source, errors);
            Clean(ref t.Power.MaxW, 0.001, 2000, "MAX", source, errors);
            Clean(ref t.Power.RequestedW, 0.001, 2000, "requested power", source, errors);
        }
    }

    internal static string? IdleError(double? load, double threshold, string operation)
    {
        if (!InRange(load, 0, 100))
            return "GPU utilization is unavailable or invalid; " + operation + " requires a valid idle reading. Enable telemetry and export a diagnostic report.";
        if (load >= threshold)
            return $"Close GPU workloads before {operation}. GPU utilization is {load:0.#}% (must be below {threshold:0.#}%).";
        return null;
    }

    internal static void Test()
    {
        var t = new TelemetryState { UtilizationPct = 3997768, PowerW = double.NaN, GpuTempC = 43, CoreClockMHz = 0 };
        var errors = new StringBuilder(); Normalize(t, "NVML", errors);
        if (t.UtilizationPct != null || t.PowerW != null || t.GpuTempC != 43 || t.CoreClockMHz != 0 || !errors.ToString().Contains("3997768"))
            throw new Exception("Invalid telemetry did not become eligible for per-field fallback.");
        foreach (double? v in new double?[] { null, -1, 101, double.NaN, double.PositiveInfinity, 3997768 })
            if (IdleError(v, 10, "test") == null) throw new Exception("Unknown/corrupt load bypassed idle protection.");
        if (IdleError(0, 10, "test") != null || IdleError(9.9, 10, "test") != null || IdleError(10, 10, "test") == null)
            throw new Exception("Idle threshold boundary failed.");
    }
}
