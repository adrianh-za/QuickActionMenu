using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuickActionMenu.Windows;

public sealed record InstalledApp(string Id, string Name);

/// <summary>Reads and opens items in the Windows Apps folder, including desktop and packaged apps.</summary>
public static class InstalledApps
{
    private const string AppsFolder = "shell:::{4234d49b-0245-4df3-b780-3893943456e1}";
    private const uint InvokeIdList = 0x0000000C;
    private const uint NoAsync = 0x00000100;
    private const uint NoUi = 0x00000400;
    private static readonly StaWorker Worker = new(1, "QAM installed apps");

    public static Task<IReadOnlyList<InstalledApp>> ReadAsync() => Worker.RunAsync(Read);

    public static string ShellPath(string id) => $"shell:AppsFolder\\{id}";

    public static bool IsValidId(string id) => !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl);

    private static IReadOnlyList<InstalledApp> Read()
    {
        var shellType = Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!;
        var shell = Activator.CreateInstance(shellType)!;
        object? folder = null;
        object? items = null;
        try
        {
            folder = ((dynamic)shell).NameSpace(AppsFolder);
            if (folder is null)
            {
                return [];
            }

            items = ((dynamic)folder).Items();
            var apps = new List<InstalledApp>();
            int count = ((dynamic)items!).Count;
            for (var index = 0; index < count; index++)
            {
                dynamic item = ((dynamic)items).Item(index);
                try
                {
                    string? id = item.Path;
                    string? name = item.Name;
                    if (id is not null && IsValidId(id) && !string.IsNullOrWhiteSpace(name))
                    {
                        apps.Add(new InstalledApp(id, name));
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(item);
                }
            }

            return apps.DistinctBy(app => app.Id, StringComparer.OrdinalIgnoreCase)
                .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        finally
        {
            if (items is not null)
            {
                Marshal.ReleaseComObject(items);
            }

            if (folder is not null)
            {
                Marshal.ReleaseComObject(folder);
            }

            Marshal.ReleaseComObject(shell);
        }
    }

    /// <summary>Opens the exact Apps folder item through its shell verb. Shell operations run on an STA worker.</summary>
    internal static void Launch(string id, int showCommand)
    {
        if (!IsValidId(id))
        {
            throw new InvalidDataException("Choose an installed Windows app.");
        }

        Worker.RunAsync(() =>
        {
            if (SHParseDisplayName(ShellPath(id), 0, out var item, 0, out _) < 0)
            {
                throw new InvalidDataException("The selected Windows app is unavailable.");
            }

            try
            {
                var execution = new ShellExecuteInfo
                {
                    Size = Marshal.SizeOf<ShellExecuteInfo>(),
                    Mask = InvokeIdList | NoAsync | NoUi,
                    IdList = item,
                    Show = showCommand,
                };
                return ShellExecuteEx(ref execution)
                    ? true
                    : throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
            finally
            {
                Marshal.FreeCoTaskMem(item);
            }
        }).GetAwaiter().GetResult();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellExecuteInfo
    {
        public int Size;
        public uint Mask;
        public nint Window;
        public nint Verb;
        public nint File;
        public nint Parameters;
        public nint Directory;
        public int Show;
        public nint Instance;
        public nint IdList;
        public nint Class;
        public nint ClassKey;
        public uint HotKey;
        public nint IconOrMonitor;
        public nint Process;
    }

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, nint bindContext, out nint idList, uint flags, out uint attributes);

    [DllImport("shell32.dll", EntryPoint = "ShellExecuteExW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);
}
