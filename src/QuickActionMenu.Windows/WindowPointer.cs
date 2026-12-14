using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

public static class WindowPointer
{
    public static (int X, int Y)? GetScreenPosition() =>
        GetCursorPos(out var point) ? (point.X, point.Y) : null;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);
}
