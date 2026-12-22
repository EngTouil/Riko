using System.Runtime.InteropServices;

namespace Riko.Platform;

/// <summary>
/// The names of the programs that are running, like the list in Task Manager.
/// Uses one Windows snapshot of the process list: it never opens, reads or touches
/// any other program (no process handles, no memory reading), so games and their
/// anti-cheat see nothing from Riko.
/// </summary>
public static class RunningPrograms
{
    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private static readonly IntPtr InvalidHandle = new(-1);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>
    /// The programs that have a window open right now, for "pick your game from a list" in Settings.
    /// Windows tells which program number a window belongs to; the names come from the same list as
    /// <see cref="Names"/>. No program is opened or touched. Only used when you press the button.
    /// </summary>
    public static IReadOnlyList<string> WithWindows()
    {
        var byId = new Dictionary<uint, string>();
        Visit(entry => byId[entry.th32ProcessID] = entry.szExeFile);
        var found = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd) || NativeMethods.GetWindowTextLength(hWnd) == 0) return true;
            if (GetWindowThreadProcessId(hWnd, out uint id) != 0 && byId.TryGetValue(id, out string? name) && !NotGames.Contains(name)) found.Add(name);
            return true;
        }, IntPtr.Zero);
        return found.ToList();
    }

    // Parts of Windows, and Riko itself.
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Riko.exe", "explorer.exe", "ApplicationFrameHost.exe", "TextInputHost.exe", "SystemSettings.exe", "ShellExperienceHost.exe",
        "StartMenuExperienceHost.exe", "SearchHost.exe", "SearchApp.exe", "LockApp.exe", "Taskmgr.exe", "cmd.exe", "WindowsTerminal.exe", "conhost.exe",
    };

    /// <summary>Program file names such as "explorer.exe". Empty if Windows can't give the list.</summary>
    public static List<string> Names()
    {
        var names = new List<string>(256);
        Visit(entry => names.Add(entry.szExeFile));
        return names;
    }

    private static void Visit(Action<PROCESSENTRY32W> each)
    {
        IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snapshot == InvalidHandle || snapshot == IntPtr.Zero) return;
        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(snapshot, ref entry)) return;
            do
            {
                if (!string.IsNullOrEmpty(entry.szExeFile)) each(entry);
            }
            while (Process32NextW(snapshot, ref entry));
        }
        finally
        {
            CloseHandle(snapshot);   // the snapshot itself, not another program
        }
    }
}
