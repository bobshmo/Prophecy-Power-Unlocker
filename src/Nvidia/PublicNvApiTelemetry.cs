using System.Runtime.InteropServices;

namespace NvpwrControlBlackwell;

// Read-only public NVAPI fallback. Layouts and IDs follow NVIDIA/nvapi's
// nvapi.h and nvapi_interface.h. No internal RM transport or setter is used.
internal static class PublicNvApiTelemetry
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ThermalDelegate(IntPtr gpu, uint sensorIndex, IntPtr data);

    private static byte[]? Read(NvApiSession nv, uint id, int size, uint version)
    {
        var fn = nv.GetGpuBuffer(id);
        if (fn == null) return null;
        var b = new byte[size]; BitConverter.GetBytes(version).CopyTo(b, 0);
        IntPtr p = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.Copy(b, 0, p, size);
            if (fn(nv.Gpu, p) != 0) return null;
            Marshal.Copy(p, b, 0, size); return b;
        }
        finally { Marshal.FreeHGlobal(p); }
    }

    internal static double? Utilization(byte[] b)
    {
        if (b.Length != 72 || (BitConverter.ToUInt32(b, 8) & 1) == 0) return null;
        double v = BitConverter.ToUInt32(b, 12);
        return TelemetryValidation.InRange(v, 0, 100) ? v : null;
    }

    internal static double? Clock(byte[] b, int domain)
    {
        if (b.Length != 264 || domain < 0 || domain >= 32) return null;
        int offset = 8 + domain * 8;
        if ((BitConverter.ToUInt32(b, offset) & 1) == 0) return null;
        double mhz = BitConverter.ToUInt32(b, offset + 4) / 1000.0;
        return TelemetryValidation.InRange(mhz, 0, domain == 0 ? 20000 : 100000) ? mhz : null;
    }

    internal static double? Temperature(byte[] b)
    {
        if (b.Length != 68) return null;
        uint count = BitConverter.ToUInt32(b, 4);
        if (count > 3) return null;
        for (int i = 0; i < count; ++i)
        {
            int offset = 8 + i * 20;
            if (BitConverter.ToUInt32(b, offset + 16) != 1) continue; // GPU target only
            double c = BitConverter.ToInt32(b, offset + 12);
            if (TelemetryValidation.InRange(c, -40, 150)) return c;
        }
        return null;
    }

    private static void Attempt(TelemetryState t, Action read)
    {
        try { read(); }
        catch (Exception ex) { t.Error += "Public NVAPI: " + SafeError.Describe(ex) + "; "; }
    }

    internal static void Fill(NvApiSession nv, TelemetryState t)
    {
        if (!t.UtilizationPct.HasValue) Attempt(t, () => {
            var b = Read(nv, 0x60DED2ED, 72, 0x10048);
            if (b != null) t.UtilizationPct = Utilization(b);
        });
        if (!t.CoreClockMHz.HasValue || !t.MemoryClockMHz.HasValue) Attempt(t, () => {
            var b = Read(nv, 0xDCB616C3, 264, 0x30108) ?? Read(nv, 0xDCB616C3, 264, 0x20108);
            if (b == null) return;
            t.CoreClockMHz ??= Clock(b, 0);
            t.MemoryClockMHz ??= Clock(b, 4);
        });
        if (!t.GpuTempC.HasValue) Attempt(t, () => {
            IntPtr address = nv.QI(0xE3640A56);
            if (address == IntPtr.Zero) return;
            var fn = Marshal.GetDelegateForFunctionPointer<ThermalDelegate>(address);
            var b = new byte[68]; BitConverter.GetBytes(0x20044u).CopyTo(b, 0);
            IntPtr p = Marshal.AllocHGlobal(b.Length);
            try
            {
                Marshal.Copy(b, 0, p, b.Length);
                if (fn(nv.Gpu, 15, p) != 0) return;
                Marshal.Copy(p, b, 0, b.Length); t.GpuTempC = Temperature(b);
            }
            finally { Marshal.FreeHGlobal(p); }
        });
    }

    internal static void Test()
    {
        var util = new byte[72]; BitConverter.GetBytes(1u).CopyTo(util, 8);
        BitConverter.GetBytes(3997768u).CopyTo(util, 12);
        if (Utilization(util) != null) throw new Exception("Corrupt NVAPI utilization accepted.");
        BitConverter.GetBytes(7u).CopyTo(util, 12);
        if (Utilization(util) != 7 || Utilization(new byte[72]) != null || Utilization(new byte[1]) != null)
            throw new Exception("NVAPI utilization layout/presence checks failed.");
        var clock = new byte[264]; BitConverter.GetBytes(1u).CopyTo(clock, 8);
        BitConverter.GetBytes(2400000u).CopyTo(clock, 12);
        if (Clock(clock, 0) != 2400 || Clock(clock, 4) != null || Clock(clock, 32) != null)
            throw new Exception("NVAPI clock units/domain checks failed.");
        var temp = new byte[68]; BitConverter.GetBytes(1u).CopyTo(temp, 4);
        BitConverter.GetBytes(53).CopyTo(temp, 20); BitConverter.GetBytes(1u).CopyTo(temp, 24);
        if (Temperature(temp) != 53) throw new Exception("NVAPI thermal layout failed.");
        BitConverter.GetBytes(4u).CopyTo(temp, 4);
        if (Temperature(temp) != null) throw new Exception("Invalid thermal count accepted.");
    }
}
