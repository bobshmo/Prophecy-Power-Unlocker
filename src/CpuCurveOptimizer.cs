using OmenCore.Hardware;

namespace VictusPowerUnlockGui;

internal static class CpuCurveOptimizer
{
    internal static bool RequestAccepted { get; private set; }
    internal static uint Encode(int steps)
    {
        if (steps < -30 || steps > 30)
            throw new ArgumentOutOfRangeException(nameof(steps), "CPU CO must be between -30 and +30 steps.");
        return steps < 0 ? checked((uint)(0x100000 + steps)) : checked((uint)steps);
    }

    internal static string Apply(int steps)
    {
        uint encoded = Encode(steps);
        if (!KrackanIgpuControl.IsKrackan())
            throw new NotSupportedException("CPU Curve Optimizer currently supports AMD Krackan family 26 model 96 only.");
        using var smu = new RyzenSmu();
        if (!smu.Initialize()) throw new InvalidOperationException(smu.UnavailableReason);
        smu.Mp1AddrMsg = 0x3B10928;
        smu.Mp1AddrRsp = 0x3B10978;
        smu.Mp1AddrArg = 0x3B10998;
        smu.PsmuAddrMsg = 0x3B10A20;
        smu.PsmuAddrRsp = 0x3B10A80;
        smu.PsmuAddrArg = 0x3B10A88;
        uint[] arguments = [encoded, 0, 0, 0, 0, 0];
        var status = smu.SendMp1(0x4C, ref arguments);
        var mp1Status = status;
        if (status != RyzenSmu.SmuStatus.Ok)
        {
            uint[] fallbackArguments = [encoded, 0, 0, 0, 0, 0];
            status = smu.SendPsmu(0x5D, ref fallbackArguments);
        }
        if (status != RyzenSmu.SmuStatus.Ok)
            throw new InvalidOperationException("CPU Curve Optimizer request rejected. MP1: " + mp1Status + "; PSMU: " + status);
        RequestAccepted = true;
        string message = "CPU all-core CO " + steps + " steps accepted by SMU. " +
            "Firmware CO readback is unavailable. This setting is not saved for startup.";
        NvpwrControlBlackwell.AppLog.Write(message);
        return message;
    }

    internal static void Test()
    {
        if (Encode(-30) != 0xFFFE2 || Encode(-1) != 0xFFFFF || Encode(0) != 0 || Encode(30) != 30)
            throw new Exception("CPU CO signed encoding regressed.");
        foreach (int invalid in new[] { -31, 31, int.MinValue, int.MaxValue })
        {
            try { Encode(invalid); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new Exception("CPU CO accepted an invalid offset.");
        }
    }
}
