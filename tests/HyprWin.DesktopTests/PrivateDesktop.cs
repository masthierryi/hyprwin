using System.ComponentModel;
using System.Runtime.InteropServices;
using static HyprWin.Win32.Native;

namespace HyprWin.DesktopTests;

// Launch the fixture on a separate, invisible Win32 desktop. This scopes enumeration, hooks and
// every worker thread to the fixture. Never switch the interactive desktop or send global input.
internal static unsafe partial class PrivateDesktop
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size;
        public nint Reserved;
        public char* Desktop;
        public nint Title;
        public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
        public short Show, ReservedSize;
        public nint ReservedData, Stdin, Stdout, Stderr;
    }

    private struct Child { public nint Process, Thread; public uint ProcessId, ThreadId; }

    [LibraryImport("user32.dll", EntryPoint = "CreateDesktopW", SetLastError = true)]
    private static partial nint CreateDesktop(char* name, nint device, nint mode, uint flags, uint access, nint security);

    [LibraryImport("user32.dll")]
    private static partial int CloseDesktop(nint desktop);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true)]
    private static partial int CreateProcess(nint application, char* command, nint processSecurity, nint threadSecurity,
        int inherit, uint flags, nint environment, nint directory, in Startup startup, out Child child);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(nint handle, uint timeout);

    [LibraryImport("kernel32.dll")]
    private static partial int GetExitCodeProcess(nint process, out int code);

    public static System.Diagnostics.Process OpenClient(string name)
    {
        string command = $"\"{Environment.ProcessPath}\" --client {name}";
        fixed (char* desktopName = name, line = (command + '\0').ToCharArray())
        {
            var startup = new Startup { Size = sizeof(Startup), Desktop = desktopName };
            if (CreateProcess(0, line, 0, 0, 0, 0, 0, 0, startup, out var child) == 0)
                throw new Win32Exception();
            try { return System.Diagnostics.Process.GetProcessById((int)child.ProcessId); }
            finally
            {
                CloseHandle(child.Thread);
                CloseHandle(child.Process);
            }
        }
    }

    public static int Run()
    {
        string name = $"HyprWin-{Guid.NewGuid():N}";
        string command = $"\"{Environment.ProcessPath}\" --fixture {name}";
        fixed (char* desktopName = name, line = (command + '\0').ToCharArray())
        {
            nint desktop = CreateDesktop(desktopName, 0, 0, 0, 0x000F01FF, 0);
            if (desktop == 0) throw new Win32Exception();
            try
            {
                var startup = new Startup { Size = sizeof(Startup), Desktop = desktopName };
                if (CreateProcess(0, line, 0, 0, 1, 0, 0, 0, startup, out var child) == 0)
                    throw new Win32Exception();
                try
                {
                    if (WaitForSingleObject(child.Process, 60000) != 0)
                    {
                        using var process = System.Diagnostics.Process.GetProcessById((int)child.ProcessId);
                        process.Kill();
                        throw new TimeoutException("Private desktop test timed out");
                    }
                    if (GetExitCodeProcess(child.Process, out int code) == 0) throw new Win32Exception();
                    return code;
                }
                finally
                {
                    CloseHandle(child.Thread);
                    CloseHandle(child.Process);
                }
            }
            finally { CloseDesktop(desktop); }
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetThreadDesktop(uint id);

    [LibraryImport("user32.dll", EntryPoint = "GetUserObjectInformationW")]
    private static partial int GetUserObjectInformation(nint handle, int index, char* name, int size, out int needed);

    public static void Verify(string name)
    {
        char* buffer = stackalloc char[256];
        if (!name.StartsWith("HyprWin-", StringComparison.Ordinal) ||
            GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, buffer, 512, out _) == 0 ||
            new string(buffer) != name)
            throw new InvalidOperationException("Refusing to run outside the private desktop");
    }
}
