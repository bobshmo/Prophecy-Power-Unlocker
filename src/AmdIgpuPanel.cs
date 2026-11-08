namespace VictusPowerUnlockGui;

internal sealed class AmdIgpuPanel : UserControl
{
    private readonly ComboBox _adapters = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440 };
    private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(900, 0) };
    private readonly FlowLayoutPanel _rows = new() { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
    private readonly Label _metrics = new() { AutoSize = true };
    private readonly FlowLayoutPanel _smuControls = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown };
    private readonly Button _refresh = new() { Text = "Detect AMD iGPUs", AutoSize = true };
    private readonly Button _restore = new() { Text = "Restore AMD factory tuning", AutoSize = true };
    private AmdIgpuAdapter[] _detected = [];
    public bool Busy { get; private set; }
    private AmdIgpuAdapter? Selected => _adapters.SelectedIndex >= 0 ? _detected[_adapters.SelectedIndex] : null;

    public AmdIgpuPanel()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(19, 23, 30);
        ForeColor = Color.White;
        AutoScroll = true;
        foreach (var button in new[] { _refresh, _restore })
        {
            button.BackColor = Color.FromArgb(48, 56, 70);
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
        }
        _adapters.BackColor = Color.FromArgb(32, 37, 47);
        _adapters.ForeColor = Color.White;
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(20)
        };
        content.Controls.Add(new Label { Text = "AMD integrated GPU tuning", AutoSize = true, Font = new Font("Segoe UI", 18) });
        content.Controls.Add(new Label
        {
            Text = "Controls and ranges come from the installed AMD driver. Integrated graphics share the APU power budget.",
            AutoSize = true, MaximumSize = new Size(900, 0), Margin = new Padding(3, 12, 3, 16)
        });
        content.Controls.Add(_refresh);
        content.Controls.Add(_adapters);
        content.Controls.Add(_metrics);
        content.Controls.Add(_rows);
        content.Controls.Add(_restore);
        content.Controls.Add(_status);
        content.Controls.Add(_smuControls);
        Controls.Add(content);
        _restore.Enabled = false;
        _refresh.Click += async (_, _) => await Run(async () => await RefreshAdapters());
        _adapters.SelectedIndexChanged += (_, _) => Populate();
        _restore.Click += async (_, _) =>
        {
            var selected = Selected;
            if (selected == null) return;
            if (MessageBox.Show(this, "Restore all AMD driver tuning for " + selected.Name +
                "? This includes its clocks, voltage, power and any other AMD tuning on that adapter.",
                "Restore AMD tuning", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await Run(async () =>
            {
                _status.Text = await AmdIgpuBackend.Restore(selected);
                await RefreshAdapters();
            });
        };
        CreateSmuControls();
        _status.Text = "Reading AMD adapter capabilities…";
        Load += async (_, _) => await Run(RefreshAdapters);
    }

    private void CreateSmuControls()
    {
        if (!KrackanIgpuControl.IsKrackan()) return;
        _smuControls.Controls.Add(new Label
        {
            Text = "Experimental Krackan SMU graphics clock",
            ForeColor = Color.White, Font = new Font("Segoe UI", 12), AutoSize = true, Margin = new Padding(3, 24, 3, 8)
        });
        _smuControls.Controls.Add(new Label
        {
            Text = "Independent of ADLX manual tuning. 800 MHz was observed working on this laptop. " +
                "400–1600 MHz are application test bounds. Factory clock restoration requires a Windows restart. " +
                "The iGPU Curve Optimizer neutral request was rejected on the tested firmware.",
            ForeColor = Color.White,
            AutoSize = true, MaximumSize = new Size(900, 0)
        });
        var frequency = new NumericUpDown
        {
            Minimum = 400, Maximum = 1600, Increment = 25, Value = 800, Width = 120,
            BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White
        };
        var apply = new Button { Text = "Apply GFX request", AutoSize = true };
        var zero = new Button { Text = "Restart Windows for factory clocks", AutoSize = true, Enabled = false };
        foreach (var button in new[] { apply, zero })
        {
            button.BackColor = Color.FromArgb(48, 56, 70);
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
        }
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.AddRange([frequency, apply, zero]);
        _smuControls.Controls.Add(row);
        async Task Send(int value)
        {
            await Run(async () =>
            {
                string result = await Task.Run(() => KrackanIgpuControl.Apply(value));
                await Task.Delay(1200);
                await RefreshAdapters();
                _status.Text = result;
            });
        }
        apply.Click += async (_, _) => await Send((int)frequency.Value);
        // Zero is not exposed as a reset: loaded telemetry did not return to the factory baseline.
    }
    private async Task Run(Func<Task> operation)
    {
        if (Busy) return;
        Busy = true;
        _refresh.Enabled = _adapters.Enabled = _rows.Enabled = _restore.Enabled = _smuControls.Enabled = false;
        try { await operation(); }
        catch (Exception error) { _status.Text = SafeError.Describe(error); }
        finally
        {
            Busy = false;
            _refresh.Enabled = _adapters.Enabled = _rows.Enabled = _smuControls.Enabled = true;
            _restore.Enabled = Selected?.Controls.Values.Any(c => c.Supported) == true;
        }
    }

    private async Task RefreshAdapters()
    {
        int? previous = Selected?.Id;
        _detected = (await AmdIgpuBackend.Scan()).Adapters;
        _adapters.Items.Clear();
        foreach (var adapter in _detected) _adapters.Items.Add(adapter.Name);
        _adapters.SelectedIndex = _detected.Length == 0 ? -1 :
            Math.Max(0, Array.FindIndex(_detected, a => a.Id == previous));
        Populate();
        _status.Text = _detected.Length == 0 ? "No AMD integrated GPU detected." :
            Selected!.Controls.Values.Any(c => c.Supported) ? "AMD driver ranges loaded." :
            "This AMD driver exposes no manual tuning for this iGPU.";
    }

    private void Populate()
    {
        while (_rows.Controls.Count > 0) _rows.Controls[0].Dispose();
        var selected = Selected;
        if (selected == null) return;
        _metrics.Text = selected.ClockMHz.HasValue ? "Live AMD graphics clock " + selected.ClockMHz + " MHz" : "AMD clock telemetry unavailable.";
        var labels = new[] {
            ("minClock", "Minimum graphics clock", "MHz"),
            ("maxClock", "Maximum graphics clock", "MHz"),
            ("voltage", "Graphics voltage", "mV"),
            ("power", "Power limit adjustment", "%")
        };
        foreach (var (key, label, units) in labels)
        {
            if (!selected.Controls.TryGetValue(key, out var range)) continue;
            bool supported = range.Supported && range.Step > 0 && range.Minimum <= range.Maximum &&
                range.Value >= range.Minimum && range.Value <= range.Maximum;
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(3, 8, 3, 8) };
            row.Controls.Add(new Label { Text = label, Width = 220, Padding = new Padding(0, 6, 0, 0) });
            var input = new NumericUpDown { Width = 120, Enabled = supported, BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White };
            if (supported)
            {
                input.Minimum = Math.Min(0, range.Minimum);
                input.Maximum = range.Maximum;
                input.Minimum = range.Minimum;
                input.Increment = range.Step;
                input.Value = range.Value;
            }
            var apply = new Button { Text = "Apply", Enabled = supported, AutoSize = true, BackColor = Color.FromArgb(48, 56, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            row.Controls.Add(input);
            row.Controls.Add(new Label
            {
                Text = supported ? units + "  (" + range.Minimum + "–" + range.Maximum + ", step " + range.Step + ")" :
                    "Unsupported by AMD driver", AutoSize = true, Padding = new Padding(0, 6, 0, 0)
            });
            row.Controls.Add(apply);
            apply.Click += async (_, _) => await Run(async () =>
            {
                string message = await AmdIgpuBackend.Apply(selected, key, (int)input.Value);
                await RefreshAdapters();
                _status.Text = message;
            });
            _rows.Controls.Add(row);
        }
    }
}
