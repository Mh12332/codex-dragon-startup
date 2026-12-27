using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// NotifyIcon.Visible is the requested state. Explorer can lose the actual
// registration independently, for example while its taskbar is starting.
// This launcher owns a single WinForms notification icon on the UI thread.
internal sealed class TrayHealth
{
    [StructLayout(LayoutKind.Sequential)]
    struct IconId
    {
        internal uint Size;
        internal IntPtr Window;
        internal uint Id;
        internal Guid Guid;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Rect { internal int Left, Top, Right, Bottom; }

    delegate bool VisitWindow(IntPtr hwnd, IntPtr ignored);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, VisitWindow visit, IntPtr state);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int Shell_NotifyIconGetRect(ref IconId icon, out Rect bounds);

    const int PollMs = 15000;
    static readonly int[] RetryMs = { 2000, 8000, 30000, 120000 };
    static readonly uint IdSize = (uint)Marshal.SizeOf(typeof(IconId));
    readonly NotifyIcon tray;
    readonly Func<bool?> probe;
    readonly Action refresh;
    IntPtr knownWindow;
    long nextCheck = 1500, nextRepair, nextManual;
    int failures;
    bool checking;

    internal TrayHealth(NotifyIcon tray)
    {
        if (tray == null) throw new ArgumentNullException("tray");
        this.tray = tray;
        probe = Registered;
        refresh = Register;
    }

    // Tests use no native windows, taskbar or actual notification icons.
    internal TrayHealth(Func<bool?> probe, Action refresh)
    {
        this.probe = probe;
        this.refresh = refresh;
    }

    // S_FALSE can indicate the overflow area. Do not change the user's
    // visibility preference or try to force the icon onto the taskbar.
    internal static bool Found(int hr) { return hr >= 0; }

    static bool? HasIcon(IntPtr hwnd)
    {
        var icon = new IconId { Size = IdSize, Window = hwnd, Id = 1 };
        Rect bounds;
        // Keep exceptions inside the unmanaged enumeration callback.
        try { return Found(Shell_NotifyIconGetRect(ref icon, out bounds)); }
        catch (EntryPointNotFoundException) { return null; }
        catch (DllNotFoundException) { return null; }
        catch (ExternalException) { return null; }
    }

    bool? Registered()
    {
        if (tray.Icon == null) return null;
        if (!tray.Visible) return false;
        uint thread = GetCurrentThreadId(), pid;
        if (knownWindow != IntPtr.Zero && GetWindowThreadProcessId(knownWindow, out pid) == thread)
        {
            var current = HasIcon(knownWindow);
            if (current != false) return current;
        }
        knownWindow = IntPtr.Zero;
        bool? result = null;
        EnumThreadWindows(thread, delegate(IntPtr hwnd, IntPtr ignored) {
            result = HasIcon(hwnd);
            if (result == true) knownWindow = hwnd;
            return result == false;
        }, IntPtr.Zero);
        return result;
    }

    void Register()
    {
        knownWindow = IntPtr.Zero;
        try { tray.Visible = false; }
        finally { tray.Visible = true; }
    }

    bool? Read()
    {
        try { return probe(); }
        catch (Exception) { return null; }
    }

    internal void Tick(long now)
    {
        if (now >= nextCheck) Check(now, false);
    }

    internal string Check(long now, bool force)
    {
        if (checking) return "正在检查托盘";
        if (force && now < nextManual) return "已请求刷新，请稍候";
        checking = true;
        try
        {
            nextCheck = now + PollMs;
            if (!force)
            {
                var present = Read();
                if (present == true)
                {
                    if (failures != 0) nextRepair = 0;
                    failures = 0;
                    return "托盘已注册，可查看折叠区";
                }
                if (!present.HasValue) return "暂时无法确认托盘状态";
                if (now < nextRepair)
                {
                    nextCheck = Math.Min(nextCheck, nextRepair);
                    return "托盘暂未注册，稍后重试";
                }
            }
            else nextManual = now + 1000;

            int delay = RetryMs[failures];
            failures = Math.Min(failures + 1, RetryMs.Length - 1);
            nextRepair = now + delay;
            nextCheck = Math.Min(nextCheck, nextRepair);
            try { refresh(); }
            catch (Exception) { return "托盘刷新失败，稍后重试"; }
            var verified = Read();
            if (verified == true)
            {
                failures = 0;
                nextRepair = now + 1000;
                nextCheck = now + PollMs;
                return "托盘已重新注册，可查看折叠区";
            }
            return verified.HasValue ? "托盘暂未注册，稍后重试" : "已刷新，暂时无法确认托盘状态";
        }
        finally { checking = false; }
    }
}
