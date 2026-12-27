using System;
using System.Linq;

internal enum StartupAction { Launch, Tray, Settings, Toggle }

internal static class Startup
{
    internal static StartupAction Parse(string[] args)
    {
        if (args.Contains("--settings") || args.Contains("--titlebar") || args.Contains("--workspace")) return StartupAction.Settings;
        if (args.Contains("--toggle")) return StartupAction.Toggle;
        if (args.Contains("--tray")) return StartupAction.Tray;
        return args.Length == 0 || args.Contains("--launch") ? StartupAction.Launch : StartupAction.Tray;
    }

    internal static string LoginCommand(string path) { return "\"" + path + "\" --tray"; }

    internal static bool OwnLogin(string command, string path)
    {
        return LegacyLogin(command,path) ||
            String.Equals((command ?? "").Trim(),LoginCommand(path),StringComparison.OrdinalIgnoreCase);
    }

    internal static bool OtherDragonLogin(string command)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(command ?? "",
            @"^\s*""[A-Za-z]:\\[^""]*\\CodexDragon\.exe""(?:\s+--tray)?\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    internal static bool LegacyLogin(string command, string path)
    {
        var value = (command ?? "").Trim();
        return String.Equals(value, path, StringComparison.OrdinalIgnoreCase) ||
               String.Equals(value, "\"" + path + "\"", StringComparison.OrdinalIgnoreCase);
    }
}

// All timeouts use elapsed milliseconds. Process timestamps are only used for
// identifying new workspaces, never as deadlines for a slow client startup.
internal sealed class IntroSchedule
{
    readonly DateTime baseline;
    DateTime latest;
    long requestAt = -10000, deadline, stableSince, restoreUntil, lastFull = -1;
    IntPtr candidate;
    bool retry;
    public bool Pending { get; private set; }
    public bool Expired { get; private set; }
    public string Origin { get; private set; }

    public IntroSchedule(DateTime startedUtc) { baseline = startedUtc.AddSeconds(-10); }

    void Arm(long now, string origin, int timeout, bool allowRetry = true)
    {
        Origin = origin;
        deadline = now + timeout;
        restoreUntil = 0;
        candidate = IntPtr.Zero;
        Pending = true;
        retry = allowRetry;
    }

    public void Cancel() { Pending = false; retry = false; }

    public bool Request(long now, bool enabled, bool playing, DateTime? running = null)
    {
        // Only the Dragon launcher calls Request. A second click can already
        // see the process created by the first one. Never cancel its pending
        // intro or reset its focus timer just because the host now exists.
        if (running.HasValue && running.Value > latest) latest = running.Value;
        if (!enabled) Cancel();
        if (playing || now - requestAt < 1500) return false;
        requestAt = now;
        if (enabled)
        {
            Arm(now, running.HasValue ? "龙娘唤回" : "龙娘启动", 90000);
            // ShowWindowAsync may return before the client has restored.
            if (running.HasValue) restoreUntil = now + 5000;
        }
        return true;
    }

    public void Completed(long now, string mode)
    {
        retry = false;
        if (mode == "full") lastFull = now;
    }

    public void OwnerReplaced(long now)
    {
        if (!retry) return;
        Arm(now, "窗口重建", 12000, false);
    }

    // Minimized windows still count as present. Alt-Tab, a second workspace
    // and a normal taskbar restore must not cause unsolicited replays.
    public string Observe(long now, DateTime started, IntPtr window, bool minimized, bool foreground,
                          bool playing, ChatWallpaper.Options settings)
    {
        Expired = false;
        bool visible = window != IntPtr.Zero;
        if (visible || minimized)
        {
            bool fresh = started > latest && started >= baseline;
            if (started > latest) latest = started;
            if (minimized)
            {
                if (Pending && restoreUntil != 0) deadline = Math.Min(deadline, restoreUntil);
                else Cancel();
            }
            else
            {
                // A later minimize is a user action, not part of the restore.
                restoreUntil = 0;
                if (!Pending && !playing && fresh) Arm(now, "客户端启动", 45000);
            }
        }
        if (settings.IntroMode == "off") Cancel();
        if (!Pending) return null;
        if (now >= deadline) { Cancel(); Expired = true; return null; }
        if (minimized || !visible || !foreground || playing) { candidate = IntPtr.Zero; return null; }
        if (candidate != window) { candidate = window; stableSince = now; return null; }
        if (now - stableSince < 150) return null;
        Pending = false;
        if (settings.IntroMode == "full" && settings.ShortenRepeats && lastFull >= 0 &&
            now - lastFull < settings.RepeatMinutes * 60000L) return "short";
        return settings.IntroMode;
    }
}
