using System.Reflection;
using NvAPIWrapper.GPU;
using OmenCore.Hardware;
using OmenCore.Models;

namespace VictusPowerUnlockGui;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--probe-pawnio")
        {
            try
            {
                using var smu = new RyzenSmu();
                bool initialized = smu.Initialize();
                var info = new Dictionary<string, object?> { ["Initialized"] = initialized, ["BaseDirectory"] = AppContext.BaseDirectory };
                foreach (var property in typeof(RyzenSmu).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (property.CanRead && property.GetIndexParameters().Length == 0)
                        try { info[property.Name] = Convert.ToString(property.GetValue(smu)); } catch { }
                File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(info, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) { File.WriteAllText(args[1], ex.ToString()); }
            return;
        }
        if (args.Length == 3 && args[0] == "--restart-nvidia-helper")
        {
            NvpwrControlBlackwell.DriverRestartHelper.Run(args[1], args[2]);
            return;
        }
        if (args.Length == 1 && args[0] == "--self-test")
        {
            NvpwrControlBlackwell.NvApiSession.TestImplementationSelection();
            NvpwrControlBlackwell.TelemetryValidation.Test();
            NvpwrControlBlackwell.NvmlTelemetry.TestAbi();
            NvpwrControlBlackwell.PublicNvApiTelemetry.Test();
            NvpwrControlBlackwell.ReadOnlyTransportValidation.Test();
            NvpwrControlBlackwell.DriverRestartHelper.Test(); NvpwrControlBlackwell.SystemProbe.TestRestartResults(); HpGraphicsMux.Test(); Ada4050RomTests.Run();
            NvpwrControlBlackwell.ScheduledTaskRemoval.Test();
            NvpwrControlBlackwell.DriverValidationGuard.Test();
            NvpwrControlBlackwell.F7ContributionReadback.Test(); NvpwrControlBlackwell.NvApiTuner.TestCurveControlMapping(); CpuCurveOptimizer.Test(); KrackanIgpuControl.Test(); AmdIgpuBackend.TestRanges(); SafeErrorTests.Run(); CurrentGpuPower.TestRouting(); HpPlatform.TestCurrentGuard(); GpuDetectionTests.Run(); Omen115RomTests.Run(); PcfRange.Test(); FirmwareTests.Run(); TppCalibrationTests.Run(); PcfGpuTesterTests.Run(); PcfBaselineTests.Run(); PcfControllerDiscoveryTests.Run(); PlatformPowerTransactionTests.Run(); GpuLoadVerificationTests.Run(); NvpwrControlBlackwell.MainForm.TestPowerTargetRetention();
            var good = new CpuSettings(54, 71, 54, 54, 54, 95);
            good.Validate();
            new CpuSettings(45, 45, 45, 45, 45, 100).Validate();
            new CpuSettings(71, 71, 71, 71, 71, 75).Validate();
            new CpuSettings(80, 80, 80, 80, 80, 99).Validate();
            for (int field = 0; field < 6; field++)
            {
                foreach (int bad in field == 5 ? new[] { 74, 101 } : new[] { 44, 81 })
                {
                    int[] values = { 54, 71, 54, 54, 54, 95 }; values[field] = bad;
                    bool rejected = false;
                    try { new CpuSettings(values[0], values[1], values[2], values[3], values[4], values[5]).Validate(); }
                    catch (ArgumentOutOfRangeException) { rejected = true; }
                    if (!rejected) throw new Exception($"Invalid CPU field {field} was accepted.");
                }
            }
            if (good.Fast != 71 || good.Stapm != 54) throw new Exception("Independent settings were lost.");
            return;
        }
        if (args.Length == 2 && args[0] == "--read-tuning")
        {
            File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(
                NvpwrControlBlackwell.NvApiTuner.Probe(false),
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
            return;
        }
        if (args.Length == 2 && args[0] == "--read-telemetry")
        {
            File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(
                NvpwrControlBlackwell.SystemProbe.GetTelemetry(),
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
            return;
        }
        if (args.Length == 2 && args[0] == "--probe-transport-readonly")
        {
            File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(
                new NvpwrControlBlackwell.PowerBackend().ValidateDriverResolver(false),
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
            return;
        }
        if (args.Length == 2 && args[0] == "--read-platform-policy") { File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(NvpwrControlBlackwell.PlatformPolicyEvidence.Read(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); return; }
        if (args.Length == 2 && args[0] == "--read-vf-curve") { File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(NvpwrControlBlackwell.VfCurveEvidence.Read(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); return; }
        if (args.Length == 2 && args[0] == "--read-board-power") { File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(NvpwrControlBlackwell.ClientPowerReadback.ReadBoard(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); return; }
        if (args.Length == 2 && args[0] == "--read-client-power") { File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(NvpwrControlBlackwell.ClientPowerReadback.ReadSources(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); return; }
        if (args.Length == 2 && args[0] == "--read-pcf-discovery")
        {
            File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(PcfControllerDiscovery.ReadMetadata(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        if (args.Any(a => a == "--silent" || a == "--tray" || a == "--background" || a == "--minimized")) { NvpwrControlBlackwell.Program.Main(args); return; }
        if (args.Length == 2 && args[0] == "--read-fans") { File.WriteAllText(args[1], HpPlatform.ReadFanMax()?.ToString() ?? "Unavailable"); return; }
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] == "--capture-suite") { Application.Run(new SuiteForm(args[1])); return; }
        string? capturePath = args.Length == 2 && args[0].Equals("--capture", StringComparison.OrdinalIgnoreCase)
            ? args[1]
            : null;
        Application.Run(capturePath == null ? new SuiteForm() : new MainForm(capturePath));
    }
}

internal sealed class SmuPowerController : IDisposable
{
    private readonly AmdUndervoltProvider _provider;
    private readonly RyzenSmu _smu;

    public string CpuName => RyzenControl.CpuName.Trim();

    public SmuPowerController()
    {
        RyzenControl.Init();
        if (!RyzenControl.CpuName.Contains("Ryzen AI 7 350", StringComparison.OrdinalIgnoreCase) ||
            !RyzenControl.CpuModel.Contains("Family 26", StringComparison.OrdinalIgnoreCase) ||
            !RyzenControl.CpuModel.Contains("Model 96", StringComparison.OrdinalIgnoreCase) ||
            RyzenControl.Family != RyzenFamily.Unknown)
        {
            throw new NotSupportedException(
                $"Safety gate refused this CPU: {RyzenControl.CpuName.Trim()} / {RyzenControl.CpuModel}. " +
                "This build is restricted to Ryzen AI 7 350, Family 26 Model 96.");
        }

        var familyField = typeof(RyzenControl).GetField(
            "<Family>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("RyzenControl family backing field was not found.");
        familyField.SetValue(null, RyzenFamily.StrixPoint);

        _provider = new AmdUndervoltProvider();
        if (_provider.ActiveBackend == "None")
            throw new InvalidOperationException("PawnIO SMU backend is unavailable. Install PawnIO and reboot.");

        var smuField = typeof(AmdUndervoltProvider).GetField(
            "_smu", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("AMD SMU field was not found.");
        _smu = (RyzenSmu)(smuField.GetValue(_provider)
            ?? throw new InvalidOperationException("AMD SMU instance was null."));
    }

    public string ApplyCpuPower(CpuSettings settings)
    {
        int watts = settings.Stapm;
        int fastWatts = settings.Fast;
        settings.Validate();
        if (watts is < 45 or > 80)
            throw new ArgumentOutOfRangeException(nameof(watts), "CPU power must be 45–80 W.");
        if (fastWatts is < 45 or > 80)
            throw new ArgumentOutOfRangeException(nameof(fastWatts), "Fast PPT must be 45–80 W.");

        uint milliwatts = checked((uint)watts * 1000u);
        uint fastMilliwatts = checked((uint)fastWatts * 1000u);
        var report = _provider.ApplyPowerLimits(new RyzenPowerLimits
        {
            StapmLimit = milliwatts,
            FastLimit = fastMilliwatts,
            SlowLimit = checked((uint)settings.Slow * 1000u),
            ApuSlowLimit = checked((uint)settings.ApuSlow * 1000u)
        });

        uint[] arguments = new uint[6];
        arguments[0] = checked((uint)settings.Skin * 1000u);
        var skinPower = _smu.SendMp1(0x4A, ref arguments);
        uint tempC = (uint)settings.Temperature;
        var tempStatus = _provider.SetTctlTemp(tempC);
        if (!report.AllAccepted || skinPower != RyzenSmu.SmuStatus.Ok || tempStatus != RyzenSmu.SmuStatus.Ok)
            throw new InvalidOperationException($"SMU refused a limit. {report}; 0x4A={skinPower}; Tctl={tempStatus}");

        return $"CPU commands accepted: {settings}. Mailbox acceptance is not power-limit readback.";
    }

    public void Dispose() => _provider.Dispose();
}

internal sealed record CpuSettings(int Stapm, int Fast, int Slow, int ApuSlow, int Skin, int Temperature)
{
    public void Validate()
    {
        if (new[] { Stapm, Fast, Slow, ApuSlow, Skin }.Any(w => w is < 45 or > 80) || Temperature is < 75 or > 100)
            throw new ArgumentOutOfRangeException(nameof(CpuSettings), "CPU limits must be 45–80 W and temperature 75–100 C.");
    }
    public override string ToString() => $"STAPM {Stapm}, Fast {Fast}, Slow {Slow}, APU {ApuSlow}, Skin {Skin} W; {Temperature} C";
}

internal sealed class MainForm : Form { public bool OperationBusy => _busy;
    public event Action? OpenNvidiaRequested;
    private readonly CurrentGpuPower _currentGpu = new();
    private readonly NumericUpDown[] _cpu = Enumerable.Range(0, 6).Select(_ => new NumericUpDown()).ToArray();
    private readonly NumericUpDown _gpu = new(), _plgpu = new(), _nvpWatts = new();
    private readonly CheckBox _keep = new() { Text = "Keep all CPU settings active (every second)", Checked = true, AutoSize = true };
    private readonly CheckBox _hpPl = new() { Text = "Apply HP PLGPU", Checked = true, AutoSize = true };
    private readonly CheckBox _hpcm = new() { Text = "HPCM performance mode", Checked = true, AutoSize = true };
    private readonly CheckBox _useNvp = new() { Text = "Apply NVIDIA power target with GPU settings", AutoSize = true };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private SmuPowerController? _smu;
    private CpuSettings? _held;
    private bool _busy;
    private readonly List<Button> _buttons = new();

    private bool _preview;

    public MainForm(string? capturePath = null, bool quietPreview = false)
    {
        _preview = capturePath != null || quietPreview;
        Text = "Prophecy Power Unlocker — CPU + HP + NVIDIA";
        ClientSize = new Size(960, 690);
        MinimumSize = Size;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(20, 23, 30);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        LabelAt(this, "Prophecy Power Unlocker", 24, 16, 900, 40, 23);
        LabelAt(this, "Ryzen AI 7 350 · HP platform · NVIDIA power control 2.4.2", 26, 64, 900, 26);
        var cpuPanel = Card("CPU LIMITS", 24, 105, 438, 310);
        string[] labels = { "STAPM sustained (W)", "Fast PPT boost (W)", "Slow PPT (W)", "APU Slow (W)", "Skin power / 0x4A (W)", "Temperature limit (°C)" };
        int[] defaults = { 54, 71, 54, 54, 54, 95 };
        for (int i = 0; i < 6; i++) Field(cpuPanel, labels[i], _cpu[i], 50 + i * 36, i == 5 ? 75 : 45, i == 5 ? 100 : 80, defaults[i]);
        LabelAt(cpuPanel, "Each limit is independent; lower limits can bind first.", 16, 270, 410, 28, 9);
        var gpuPanel = Card("GPU / PLATFORM", 486, 105, 450, 310);
        LabelAt(gpuPanel,"ACTargetTPPLimit is on Compatibility",16,50,410,27);
        gpuPanel.Controls.Add(new Label{Text="ACMaxGPULimit is on Compatibility",AutoSize=true,Location=new Point(16,86)});
        _gpu.Enabled = false;
        Field(gpuPanel, "HP PLGPU (W)", _plgpu, 122, 35, 71, 71);
        Field(gpuPanel, "NVIDIA laptop target (W)", _nvpWatts, 158, 0, 0, 0);
        _nvpWatts.Enabled = false; _useNvp.Enabled = false;
        _nvpWatts.Increment = 5;
        _hpPl.Location = new Point(18, 200); _hpcm.Location = new Point(210, 200);
        _useNvp.Location = new Point(18, 231);
        gpuPanel.Controls.AddRange([_hpPl, _hpcm, _useNvp]);
        LabelAt(gpuPanel, "Higher MAX: save, reboot, then apply CURRENT.", 16, 270, 415, 30, 9);
        _keep.Location = new Point(26, 427); Controls.Add(_keep);
        ButtonAt("Apply CPU", 24, 469, 140, async () => await Run(ApplyCpu));
        ButtonAt("Apply GPU", 176, 469, 140, async () => await Run(ApplyGpu));
        ButtonAt("Apply Both", 328, 469, 140, async () => await Run(async () => { await ApplyCpu(); await ApplyGpu(); }));
        ButtonAt("Read GPU", 480, 469, 140, async () => await Run(ReadGpu));
        ButtonAt("Restore Defaults", 632, 469, 150, async () => await Run(Restore));
        ButtonAt("Advanced GPU…", 794, 469, 142, async () => await Run(OpenAdvanced));
        _log.SetBounds(24, 526, 912, 138);
        _log.BackColor = Color.FromArgb(12, 14, 19); _log.ForeColor = Color.Gainsboro;
        _log.Font = new Font("Consolas", 9); _log.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Controls.Add(_log);
        AutoScroll = true;
        AutoScrollMinSize = new Size(960, 1090);
        var coPanel = Card("CPU CURVE OPTIMIZER", 24, 690, 912, 170);
        var co = new NumericUpDown
        {
            Minimum = -30, Maximum = 30, Value = 0, Increment = 1,
            Location = new Point(250, 48), Width = 100,
            BackColor = Color.FromArgb(18, 21, 28), ForeColor = Color.White
        };
        LabelAt(coPanel, "All-core CPU CO (steps)", 16, 50, 225, 28);
        var applyCo = new Button { Text = "Apply CPU CO", Location = new Point(370, 44), Width = 150, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White };
        var resetCo = new Button { Text = "Test / restore CPU CO (0)", Location = new Point(535, 44), Width = 230, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White };
        bool coSupported = KrackanIgpuControl.IsKrackan();
        co.Enabled = applyCo.Enabled = coSupported;
        resetCo.Enabled = coSupported;
        coPanel.Controls.AddRange([co, applyCo, resetCo]);
        applyCo.Tag = coSupported;
        resetCo.Tag = coSupported;
        _buttons.Add(applyCo); _buttons.Add(resetCo);
        LabelAt(coPanel, coSupported ?
            "Negative values shift the CPU curve down. CO steps are not millivolts. Stability requires workload testing." :
            "CPU CO is currently restricted to AMD Krackan family 26 model 96.", 16, 90, 870, 28, 9);
        var coStatus = new Label { Text = "Enter a requested CO offset. Firmware acceptance and stability must be checked. Current firmware offset is unknown.",
            ForeColor = Color.Gainsboro, AutoSize = false, Bounds = new Rectangle(16, 120, 870, 40) };
        coPanel.Controls.Add(coStatus);
        async Task SendCo(int value)
        {
            if (_preview) return;
            await Run(async () =>
            {
                try
                {
                    string result = await Task.Run(() => CpuCurveOptimizer.Apply(value));
                    coStatus.Text = result;
                    co.Enabled = true;
                    applyCo.Tag = true;
                    Log(result);
                }
                catch (Exception error)
                {
                    coStatus.Text = SafeError.Describe(error);
                    // A rejected neutral request must not disable testing other offsets.
                    throw;
                }
            });
        }
        applyCo.Click += async (_, _) => await SendCo((int)co.Value);
        resetCo.Click += async (_, _) => { await SendCo(0); co.Value = 0; };
        // Keep CO visible above the power controls in the embedded CPU page.
        foreach (Control control in Controls)
            if (control != coPanel && control.Top >= 105) control.Top += 190;
        coPanel.Location = new Point(24, 105);
        _keep.CheckedChanged += (_, _) => { if (!_keep.Checked) { _timer.Stop(); _held = null; Log("CPU reapply stopped."); } };
        _timer.Tick += async (_, _) =>
        {
            if (_busy || _held is null || _smu is null || !_keep.Checked) return;
            var settings = _held;
            await Run(async () => { try { await Task.Run(() => _smu.ApplyCpuPower(settings)); } catch { _timer.Stop(); _held = null; throw; } });
        };
        Shown += async (_, _) =>
        {
            if (quietPreview) return;
            if (_preview)
            {
                Log("Preview — hardware is not initialized or modified.");
                using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
                DrawToBitmap(bitmap, ClientRectangle); bitmap.Save(capturePath!); Close(); return;
            }
            await Run(async () => {
                await ScanPcf();
                var profile = await Task.Run(() => new NvpwrControlBlackwell.PowerBackend().CheckCompatibility().Profile);
                if (profile == null) { Log("No supported NVIDIA laptop profile detected."); return; }
                _nvpWatts.Maximum = profile.MaxPowerW; _nvpWatts.Minimum = 1;
                _nvpWatts.Value = Math.Clamp(profile.StockPowerW, profile.MinW, profile.MaxPowerW);
                _nvpWatts.Enabled = true; _useNvp.Enabled = true;
                Log("GPU target range: " + profile);
            });
            await Run(async () => { _smu = await Task.Run(() => new SmuPowerController()); Log("CPU ready. Settings apply only when you press Apply."); });
        };
        FormClosing += (_, e) => { if (_busy) { e.Cancel = true; return; } _timer.Stop(); _smu?.Dispose(); };
    }

    private CpuSettings CpuValues() => new((int)_cpu[0].Value, (int)_cpu[1].Value, (int)_cpu[2].Value, (int)_cpu[3].Value, (int)_cpu[4].Value, (int)_cpu[5].Value);
    private async Task ApplyCpu()
    {
        var controller = _smu ?? throw new InvalidOperationException("CPU unavailable. PawnIO and the supported Ryzen AI 7 350 are required.");
        var settings = CpuValues(); settings.Validate();
        _timer.Stop(); _held = null;
        Log(await Task.Run(() => controller.ApplyCpuPower(settings)));
        _held = settings; if (_keep.Checked) _timer.Start();
    }
    private async Task ScanPcf()
    {
        var profile = await Task.Run(() => new NvpwrControlBlackwell.PowerBackend().GetProfile());
        int ceiling = profile?.StockTgpMaxW ?? 0;
        _gpu.Enabled = ceiling > 0;
        if (ceiling <= 0) { Log("PCF unavailable: no supported laptop GPU identity was detected."); return; }
        _gpu.Maximum = ceiling;
        Log($"PCF scan: {profile!.DisplayName}; 1–{ceiling} W including Dynamic Boost. No settings applied.");
    }
    private async Task ApplyGpu()
    {
        int? pl = _hpPl.Checked ? (int)_plgpu.Value : null; bool hpcm = _hpcm.Checked;
        int nvp = (int)_nvpWatts.Value; bool useNvp = _useNvp.Checked;

        await Task.Run(() =>
        {
            var profile = new NvpwrControlBlackwell.PowerBackend().GetProfile();

            PlatformPowerTransaction.ApplyHpSettings(() => ApplyHpState(pl, hpcm));
        });
        Log($"HP settings applied with the existing PCF budget, Dynamic Boost and NVIDIA CURRENT/MAX retained; PLGPU {(pl?.ToString() ?? "preserved")}; HPCM {hpcm}.");
        if (useNvp) Log(await Task.Run(() => _currentGpu.Apply(nvp)));
    }
    private async Task ReadGpu()
    {
        await ScanPcf();
        try
        {
            var result = await Task.Run(() => { using var pcf = VictusPowerUnlockGui.PcfControllerDiscovery.Open(); var v = pcf.GetPowerValues(); return $"PCF TPP {FormatWatts(v.ACTargetTPPLimitInMilliwatts)}; GPU max {FormatWatts(v.ACMaxGPULimitInMilliwatts)}"; });
            Log(result);
        }
        catch (Exception ex) { Log("PCF read unavailable: " + SafeError.Describe(ex)); }
        Log(await Task.Run(() => _currentGpu.Read()));
    }
    private async Task Restore()
    {
        _timer.Stop(); _held = null;
        var failures = new List<string>();
        try { Log(await Task.Run(() => _currentGpu.Restore())); } catch (Exception ex) { failures.Add("NVIDIA power restore: " + SafeError.Describe(ex)); }
        int[] defaults = { 45, 45, 45, 45, 45, 100 };
        for (int i = 0; i < 6; i++) _cpu[i].Value = defaults[i];
        try { await ApplyCpu(); } catch (Exception ex) { failures.Add("CPU restore: " + SafeError.Describe(ex)); }
        if (CpuCurveOptimizer.RequestAccepted)
        {
            try { Log(await Task.Run(() => CpuCurveOptimizer.Apply(0))); }
            catch (Exception ex) { failures.Add("CPU CO restore: " + SafeError.Describe(ex)); }
        }
        _gpu.Value = 100; _plgpu.Value = 35; _hpPl.Checked = true; _hpcm.Checked = false; _useNvp.Checked = false;
        try { Log(await Task.Run(() => PlatformPowerTransaction.RestoreHpDefaults(() => ApplyHpState(35, false)))); }
        catch (Exception ex) { failures.Add("HP/PCF restore: " + SafeError.Describe(ex)); }
        if (failures.Count > 0) throw new InvalidOperationException("Restore incomplete:\n" + string.Join("\n", failures));
        Log("Tested runtime defaults restored. Advanced NvAPI tuning must be restored in Advanced GPU.");
    }
    private Task OpenAdvanced()
    {
        OpenNvidiaRequested?.Invoke();
        return Task.CompletedTask;
    }
    private async Task Run(Func<Task> action)
    {
        if (_busy || _preview) return;
        _busy = true; UseWaitCursor = true;
        foreach (var button in _buttons) button.Enabled = false;
        try { await action(); }
        catch (Exception ex) { Log("ERROR: " + SafeError.Describe(ex)); }
        finally { _busy = false; UseWaitCursor = false; foreach (var button in _buttons) button.Enabled = button.Tag is not false; }
    }
    private void Log(string text) => _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
    private Panel Card(string title, int x, int y, int width, int height)
    {
        var panel = new NvpwrControlBlackwell.CardPanel { Location = new Point(x, y), Size = new Size(width, height), BackColor = Color.FromArgb(32, 37, 47) };
        Controls.Add(panel); LabelAt(panel, title, 16, 12, width - 32, 28, 12); return panel;
    }
    private void Field(Control parent, string label, NumericUpDown input, int y, int min, int max, int value)
    {
        LabelAt(parent, label, 16, y + 3, 290, 27);
        input.Minimum = min; input.Maximum = max; input.Value = value; input.SetBounds(parent.Width - 124, y, 105, 28);
        input.BackColor = Color.FromArgb(18, 21, 28); input.ForeColor = Color.White; parent.Controls.Add(input);
    }
    private static void LabelAt(Control parent, string text, int x, int y, int width, int height, float size = 10)
        => parent.Controls.Add(new Label { Text = text, Location = new Point(x, y), Size = new Size(width, height), Font = new Font("Segoe UI", size), ForeColor = Color.Gainsboro });
    private void ButtonAt(string text, int x, int y, int width, Func<Task> action)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, 38), BackColor = Color.FromArgb(49, 99, 176), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9) };
        button.Click += async (_, _) => await action(); Controls.Add(button); _buttons.Add(button);
    }
        private static string FormatWatts(uint milliwatts) =>
        milliwatts == uint.MaxValue ? "released" : $"{milliwatts / 1000.0:F1} W";

    private static void ApplyHpState(int? plGpuWatts, bool hpcmEnabled)
    {
        lock (HpPlatform.Sync) ApplyHpStateLocked(plGpuWatts, hpcmEnabled);
    }
    private static void ApplyHpStateLocked(int? plGpuWatts, bool hpcmEnabled)
    {
        using var hp = new HpWmiBios();
        if (!hp.IsAvailable)
            throw new InvalidOperationException("HP WMI BIOS interface is unavailable: " + hp.Status);
        byte gpsTarget = HpPlatform.GetGpuGpsTarget(hp);
        RequireHpCommand(hp, 0x1A, [0xFF, hpcmEnabled ? (byte)0x01 : (byte)0x00]);
        HpPlatform.ConfigureGpuMaximum(hp, gpsTarget);
        if (plGpuWatts.HasValue)
            RequireHpCommand(hp, 0x29, [0xFF, 0xFF, 0xFF, checked((byte)plGpuWatts.Value)]);
    }

    private static void RequireHpCommand(HpWmiBios hp, uint command, byte[] payload)
    {
        var send = typeof(HpWmiBios).GetMethod(
            "SendBiosCommand", BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(HpWmiBios.BiosCmd), typeof(uint), typeof(byte[]), typeof(byte)],
            modifiers: null)
            ?? throw new MissingMethodException("HP WMI command transport was not found.");
        var result = send.Invoke(hp, [HpWmiBios.BiosCmd.Default, command, payload, (byte)0]);
        if (result is null)
            throw new InvalidOperationException($"HP WMI command 0x{command:X2} failed.");
    }


}
