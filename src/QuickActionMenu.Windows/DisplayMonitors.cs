using System.Runtime.InteropServices;
using QuickActionMenu.Core.Placement;

namespace QuickActionMenu.Windows;

/// <summary>Lists the connected displays for window placement (spec QAM-004).</summary>
public static class DisplayMonitors
{
    private const uint PrimaryMonitor = 1; // MONITORINFOF_PRIMARY
    private const int EffectiveDpi = 0; // MDT_EFFECTIVE_DPI

    /// <summary>Every connected display with its device name, work area and scale.</summary>
    public static IReadOnlyList<DisplayInfo> GetAll()
    {
        var displays = new List<DisplayInfo>();
        bool Add(nint monitor, nint dc, nint rect, nint data)
        {
            var info = new MonitorInfoEx { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                var work = info.Work;
                var scale = GetDpiForMonitor(monitor, EffectiveDpi, out var dpiX, out _) >= 0 && dpiX > 0 ? dpiX / 96.0 : 1;
                displays.Add(new DisplayInfo(info.Device, new ScreenRect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top),
                    (info.Flags & PrimaryMonitor) != 0, scale));
            }

            return true;
        }

        MonitorEnumProcedure callback = Add;
        _ = EnumDisplayMonitors(0, 0, callback, 0);
        GC.KeepAlive(callback);
        return displays;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public uint Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Device;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorEnumProcedure(nint monitor, nint dc, nint rect, nint data);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorEnumProcedure callback, nint data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfoEx info);

    [DllImport("shcore.dll", ExactSpelling = true)]
    private static extern int GetDpiForMonitor(nint monitor, int dpiType, out uint dpiX, out uint dpiY);
}
