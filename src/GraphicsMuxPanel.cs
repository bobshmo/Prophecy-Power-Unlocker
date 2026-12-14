using OmenCore.Hardware;
using System.Management;

namespace VictusPowerUnlockGui;

internal sealed record MuxState(byte Flags, HpWmiBios.GpuMode? Mode)
{
    internal bool Supported => (Flags & 12) != 0 && Mode.HasValue;
    internal HpWmiBios.GpuMode Hybrid => (Flags & 8) != 0 ? HpWmiBios.GpuMode.Optimus : HpWmiBios.GpuMode.Hybrid;
    internal bool Allows(HpWmiBios.GpuMode mode) => Supported && (mode == Hybrid || mode == HpWmiBios.GpuMode.Discrete);
}

internal static class HpGraphicsMux
{
    internal static MuxState Read()
    {
        using var query = new ManagementObjectSearcher("SELECT Manufacturer FROM Win32_ComputerSystem");
        bool hp = false;
        foreach (ManagementObject item in query.Get())
        {
            using (item) { string maker = Convert.ToString(item["Manufacturer"]) ?? "";
                hp |= maker.Equals("HP", StringComparison.OrdinalIgnoreCase) || maker.Contains("Hewlett", StringComparison.OrdinalIgnoreCase); }
        }
        if (!hp) throw new NotSupportedException("This MUX interface requires an HP laptop.");
        lock (HpPlatform.Sync)
        {
            using var bios = new HpWmiBios();
            if (!bios.IsAvailable) throw new InvalidOperationException(bios.Status);
            return new(bios.SystemDesign?.GpuModeSwitch ?? 0, bios.GetGpuMode());
        }
    }

    internal static string Apply(MuxState scanned, HpWmiBios.GpuMode requested)
    {
        lock (HpPlatform.Sync)
        {
            var live = Read();
            if (!live.Allows(requested) || live.Flags != scanned.Flags || live.Mode != scanned.Mode)
                throw new InvalidOperationException("Graphics capability or firmware mode changed. Refresh before applying.");
            using var bios = new HpWmiBios();
            if (!bios.SetGpuMode(requested)) throw new InvalidOperationException("HP firmware refused the graphics mode request.");
            var readback = bios.GetGpuMode();
            return $"HP accepted {requested}. Restart Windows to activate the MUX change. Firmware readback: {readback?.ToString() ?? "unavailable"}. Active display routing is not verified until restart.";
        }
    }

    internal static void Test()
    {
        foreach (byte flags in new byte[] { 0, 1, 2, 16, 255 })
        {
            var unknown = new MuxState(flags, null);
            if (unknown.Allows(HpWmiBios.GpuMode.Discrete)) throw new Exception("Unknown MUX mode enabled writes.");
        }
        if (new MuxState(2, HpWmiBios.GpuMode.Hybrid).Supported) throw new Exception("Unrelated capability bit enabled MUX.");
        var old = new MuxState(6, HpWmiBios.GpuMode.Hybrid);
        var modern = new MuxState(12, HpWmiBios.GpuMode.Discrete);
        if (!old.Allows(HpWmiBios.GpuMode.Hybrid) || old.Allows(HpWmiBios.GpuMode.Optimus) ||
            !modern.Allows(HpWmiBios.GpuMode.Optimus) || modern.Allows(HpWmiBios.GpuMode.Hybrid))
            throw new Exception("HP MUX generation mapping failed.");
    }
}

internal sealed class GraphicsMuxPanel : UserControl
{
    private readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly Button _refresh = new() { Text = "Detect / refresh MUX", AutoSize = true };
    private readonly Button _apply = new() { Text = "Apply graphics mode", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { Text = "Detecting HP graphics switching…", AutoSize = true, MaximumSize = new Size(880, 0) };
    private readonly bool _preview;
    private readonly Func<bool> _otherBusy;
    private MuxState? _state;
    private bool _pending;
    internal bool Busy { get; private set; }

    internal GraphicsMuxPanel(bool preview, Func<bool> otherBusy)
    {
        _preview = preview; _otherBusy = otherBusy;
        Dock = DockStyle.Fill; AutoScroll = true; BackColor = Color.FromArgb(19, 23, 30); ForeColor = Color.White;
        var body = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24) };
        body.Controls.Add(new Label { Text = "Graphics / MUX switch", Font = new Font("Segoe UI", 18), AutoSize = true });
        body.Controls.Add(new Label { Text = "Hybrid uses integrated graphics for the display. Discrete connects the display to the NVIDIA GPU.\nHP firmware switching requires a Windows restart. Save your work before restarting.", AutoSize = true, Margin = new Padding(3, 16, 3, 20) });
        foreach (var button in new[] { _refresh, _apply }) { button.BackColor = Color.FromArgb(48, 56, 70); button.ForeColor = Color.White; button.FlatStyle = FlatStyle.Flat; }
        _mode.BackColor = Color.FromArgb(32, 37, 47); _mode.ForeColor = Color.White;
        body.Controls.Add(_refresh); body.Controls.Add(_mode); body.Controls.Add(_apply); body.Controls.Add(_status); Controls.Add(body);
        _mode.SelectedIndexChanged += (_, _) => UpdateApply();
        _refresh.Click += async (_, _) => await RefreshMode();
        _apply.Click += async (_, _) =>
        {
            if (_state == null || _otherBusy() || Busy || _pending || _mode.SelectedIndex < 0) return;
            var requested = _mode.SelectedIndex == 0 ? _state.Hybrid : HpWmiBios.GpuMode.Discrete;
            if (MessageBox.Show(this, $"Request {requested} graphics mode? A Windows restart is required afterward. PPU will not restart automatically.", "Change HP MUX mode", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Busy = true; _apply.Enabled = _refresh.Enabled = _mode.Enabled = false;
            try { _status.Text = await Task.Run(() => HpGraphicsMux.Apply(_state, requested)); _pending = true; }
            catch (Exception ex) { _state = null; _status.Text = SafeError.Describe(ex) + " Refresh before retrying."; }
            finally { Busy = false; _refresh.Enabled = true; _mode.Enabled = !_pending; UpdateApply(); }
        };
        Load += async (_, _) => await RefreshMode();
    }

    private void UpdateApply() => _apply.Enabled = !_preview && !Busy && !_pending && _state?.Supported == true && _mode.SelectedIndex >= 0 &&
        (_mode.SelectedIndex == 0 ? _state.Hybrid : HpWmiBios.GpuMode.Discrete) != _state.Mode;

    private async Task RefreshMode()
    {
        if (Busy || _otherBusy()) return;
        Busy = true; _apply.Enabled = _refresh.Enabled = false;
        try
        {
            _state = _preview ? new MuxState(6, HpWmiBios.GpuMode.Hybrid) : await Task.Run(HpGraphicsMux.Read);
            _mode.Items.Clear(); _mode.Items.AddRange(new object[] { _state.Hybrid == HpWmiBios.GpuMode.Optimus ? "Hybrid (Optimus)" : "Hybrid", "Discrete (NVIDIA GPU only)" });
            _mode.SelectedIndex = _state.Mode == HpWmiBios.GpuMode.Discrete ? 1 : 0;
            _status.Text = _pending ? "A graphics mode request is pending. Restart Windows to activate it." :
                $"Firmware mode: {_state.Mode?.ToString() ?? "unavailable"}. Capability flags: 0x{_state.Flags:X2}. " +
                (_state.Supported ? "HP MUX switching available. Firmware mode does not prove active display routing." : "HP firmware does not advertise a supported MUX interface; adjustment unavailable.");
            _mode.Enabled = _state.Supported && !_pending;
        }
        catch (Exception ex) { _state = null; _mode.Enabled = false; _status.Text = SafeError.Describe(ex); }
        finally { Busy = false; _refresh.Enabled = true; UpdateApply(); }
    }
}
