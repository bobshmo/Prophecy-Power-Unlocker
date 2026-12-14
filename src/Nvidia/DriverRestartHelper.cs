using System.Diagnostics;

namespace NvpwrControlBlackwell;

// This entry point must run before forms or NVIDIA sessions are constructed.
internal static class DriverRestartHelper
{
    internal static ProcessStartInfo StartOptions(int parent, string deviceId)
    {
        if (!deviceId.StartsWith(@"PCI\VEN_10DE&", StringComparison.OrdinalIgnoreCase) || deviceId.Contains('"') || deviceId.Contains('\n'))
            throw new ArgumentException("Restart requires the exact NVIDIA PCI device instance ID.");
        string host = Environment.ProcessPath ?? throw new InvalidOperationException("Application host unavailable.");
        var options = new ProcessStartInfo(host) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            options.ArgumentList.Add(typeof(DriverRestartHelper).Assembly.Location);
        options.ArgumentList.Add("--restart-nvidia-helper");
        options.ArgumentList.Add(parent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        options.ArgumentList.Add(deviceId);
        return options;
    }

    internal static void Run(string parentId, string deviceId)
    {
        OperationResult result;
        try
        {
            if (!int.TryParse(parentId, out int parent) || parent <= 0 || parent == Environment.ProcessId)
                throw new ArgumentException("Invalid restart parent.");
            _ = StartOptions(parent, deviceId); // Validate identity before invoking any utility.
            try
            {
                using var process = Process.GetProcessById(parent);
                if (!process.WaitForExit(30000)) throw new TimeoutException("PPU did not exit. NVIDIA was not restarted.");
            }
            catch (ArgumentException) { /* Parent already exited. */ }
            string utility = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe");
            string output = SystemProbe.RunProcess(utility, "/restart-device \"" + deviceId + "\"", 60000, out int code);
            result = SystemProbe.InterpretRestartResult(code, output);
            AppLog.Write($"Isolated NVIDIA restart: code={code}; device={deviceId}; {output.Trim()}");
        }
        catch (Exception ex) { result = OperationResult.Fail(SafeError.Describe(ex)); AppLog.Write("Isolated NVIDIA restart: " + result.Message); }
        MessageBox.Show(result.Message + (result.Success && !result.RebootRequired ? "\n\nWait for the display to recover, then reopen PPU. Saved settings have not been reapplied by this helper." : ""),
            "Prophecy — NVIDIA restart", MessageBoxButtons.OK, result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
    }

    internal static void Test()
    {
        const string id = @"PCI\VEN_10DE&DEV_2D19\TEST";
        var options = StartOptions(123, id);
        if (options.UseShellExecute || !options.CreateNoWindow || options.ArgumentList.Last() != id || !options.ArgumentList.Contains("--restart-nvidia-helper"))
            throw new Exception("Restart helper arguments are unsafe.");
        bool rejected = false;
        try { StartOptions(123, @"PCI\VEN_1002&DEV_TEST"); } catch (ArgumentException) { rejected = true; }
        if (!rejected) throw new Exception("Non-NVIDIA restart accepted.");
    }
}

