using System;
using System.Runtime.InteropServices;

namespace NvpwrControlBlackwell;

internal static class ScheduledTaskRemoval
{
    internal static OperationResult Delete(Action delete)
    {
        try { delete(); return OperationResult.Ok("Autostart removed."); }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070002))
        { return OperationResult.Ok("Autostart task was already absent."); }
        catch (Exception ex) { return OperationResult.Fail("Autostart task removal failed: " + SafeError.Describe(ex)); }
    }

    internal static OperationResult Run(string name)
    {
        object? service = null, folder = null;
        try
        {
            service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!);
            dynamic scheduler = service!;
            scheduler.Connect();
            folder = scheduler.GetFolder("\\");
            dynamic root = folder;
            return Delete(() => root.DeleteTask(name, 0));
        }
        catch (Exception ex) { return OperationResult.Fail("Task Scheduler connection failed: " + SafeError.Describe(ex)); }
        finally
        {
            if (folder != null && Marshal.IsComObject(folder)) Marshal.FinalReleaseComObject(folder);
            if (service != null && Marshal.IsComObject(service)) Marshal.FinalReleaseComObject(service);
        }
    }

    internal static void Test()
    {
        if (!Delete(() => { }).Success ||
            !Delete(() => throw new COMException("Localized missing task", unchecked((int)0x80070002))).Success ||
            Delete(() => throw new COMException("Access denied", unchecked((int)0x80070005))).Success ||
            Delete(() => throw new InvalidOperationException("Other failure")).Success)
            throw new InvalidOperationException("Task deletion status checks failed.");
    }
}
