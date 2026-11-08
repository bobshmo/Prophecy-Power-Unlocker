using System.Runtime.Intrinsics.X86;
using OmenCore.Hardware;

namespace VictusPowerUnlockGui;

internal static class KrackanIgpuControl
{
    private static readonly object Sync = new();

    internal static bool IsKrackan()
    {
        if (!X86Base.IsSupported) return false;
        var vendor = X86Base.CpuId(0, 0);
        if (vendor.Ebx != 0x68747541 || vendor.Edx != 0x69746E65 || vendor.Ecx != 0x444D4163) return false;
        int eax = X86Base.CpuId(1, 0).Eax;
        int family = (eax >> 8) & 15;
        if (family == 15) family += (eax >> 20) & 255;
        int model = ((eax >> 4) & 15) | ((eax >> 12) & 240);
        return family == 26 && model == 96;
    }

    internal static void ValidateRequest(int megahertz)
    {
        // Application test bounds, not a discovered firmware range.
        if (megahertz != 0 && (megahertz < 400 || megahertz > 1600 || megahertz % 25 != 0))
            throw new ArgumentOutOfRangeException(nameof(megahertz), "Use 400–1600 MHz in 25 MHz steps, or the separate zero request.");
    }

    internal static string Apply(int megahertz)
    {
        ValidateRequest(megahertz);
        if (!IsKrackan()) throw new NotSupportedException("This SMU path is restricted to family 26 model 96 Krackan Point.");
        lock (Sync)
        {
            using var smu = new RyzenSmu();
            if (!smu.Initialize()) throw new InvalidOperationException(smu.UnavailableReason);
            // Krackan mapping shared by current UXTU and RyzenAdj.
            smu.Mp1AddrMsg = 0x3B10928;
            smu.Mp1AddrRsp = 0x3B10978;
            smu.Mp1AddrArg = 0x3B10998;
            smu.PsmuAddrMsg = 0x3B10A20;
            smu.PsmuAddrRsp = 0x3B10A80;
            smu.PsmuAddrArg = 0x3B10A88;
            uint[] arguments = [checked((uint)megahertz), 0, 0, 0, 0, 0];
            var status = smu.SendPsmu(0x89, ref arguments);
            if (status != RyzenSmu.SmuStatus.Ok)
                throw new InvalidOperationException("Krackan GFX request rejected: " + status);
            string message = megahertz == 0 ?
                "Zero GFX request accepted. Dynamic clocks were observed locally after this request. Restart Windows to guarantee a fresh firmware policy." :
                "SMU accepted a " + megahertz + " MHz GFX request. Check the live AMD clock reading. This request is not saved for startup.";
            NvpwrControlBlackwell.AppLog.Write(message);
            return message;
        }
    }

    internal static void Test()
    {
        ValidateRequest(0);
        ValidateRequest(400);
        ValidateRequest(800);
        ValidateRequest(1600);
        foreach (int invalid in new[] { -1, 399, 801, 1601 })
        {
            try { ValidateRequest(invalid); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new Exception("Krackan GFX bounds accepted an invalid value.");
        }
    }
}
