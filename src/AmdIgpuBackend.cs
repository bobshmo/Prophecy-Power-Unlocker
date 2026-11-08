using System.Diagnostics;
using System.Text.Json;

namespace VictusPowerUnlockGui;

internal sealed record AmdIgpuControl(bool Supported, int Value, int Minimum, int Maximum, int Step)
{
    public void Validate(int value)
    {
        if (!Supported || Step <= 0 || value < Minimum || value > Maximum ||
            ((long)value - Minimum) % Step != 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Value must match the AMD driver-reported range and step.");
    }
}
internal sealed record AmdIgpuAdapter(int Id, string Name, Dictionary<string, AmdIgpuControl> Controls, int? ClockMHz = null, int? VoltageMv = null, double? PowerW = null);
internal sealed record AmdIgpuScan(AmdIgpuAdapter[] Adapters);

internal static class AmdIgpuBackend
{
    private static readonly SemaphoreSlim Gate = new(1);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static async Task<string> Run(params string[] arguments)
    {
        await Gate.WaitAsync();
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "AmdIgpuBridge.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in arguments) process.StartInfo.ArgumentList.Add(argument);
            process.Start();
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            // Let a hardware write finish and report its rollback rather than killing it mid-transaction.
            await process.WaitForExitAsync();
            string result = await output;
            string error = await errors;
            if (process.ExitCode != 0)
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "AMD interface failed." : error);
            return result;
        }
        finally { Gate.Release(); }
    }

    public static async Task<AmdIgpuScan> Scan() =>
        JsonSerializer.Deserialize<AmdIgpuScan>(await Run("scan"), JsonOptions)
        ?? throw new InvalidOperationException("AMD returned an empty adapter response.");

    public static async Task<string> Apply(AmdIgpuAdapter selected, string key, int value)
    {
        var fresh = (await Scan()).Adapters.SingleOrDefault(a => a.Id == selected.Id && a.Name == selected.Name)
            ?? throw new InvalidOperationException("Selected AMD adapter changed. Refresh detection.");
        if (!fresh.Controls.TryGetValue(key, out var control))
            throw new InvalidOperationException("AMD control unavailable.");
        control.Validate(value);
        return ReadMessage(await Run("set", selected.Id.ToString(), key, value.ToString()));
    }

    public static async Task<string> Restore(AmdIgpuAdapter selected) =>
        ReadMessage(await Run("restore", selected.Id.ToString()));

    private static string ReadMessage(string text)
    {
        using var document = JsonDocument.Parse(text);
        if (!document.RootElement.GetProperty("success").GetBoolean())
            throw new InvalidOperationException("AMD rejected tuning.");
        return document.RootElement.GetProperty("message").GetString() ?? "AMD operation completed.";
    }

    public static void TestRanges()
    {
        var supported = new AmdIgpuControl(true, 100, 100, 200, 10);
        supported.Validate(100);
        supported.Validate(200);
        foreach (int invalid in new[] { 99, 105, 201 })
        {
            try { supported.Validate(invalid); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new Exception("AMD range validation accepted an invalid value.");
        }
        try { new AmdIgpuControl(false, 0, 0, 0, 0).Validate(0); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new Exception("Unsupported AMD control accepted a write.");
    }
}
