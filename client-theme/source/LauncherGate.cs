using System;
using System.Diagnostics;
using System.Threading;

// The original mutex name is part of the protocol with older shortcuts.
// Keep owning it until the old UI, session and signal listeners are gone.
// A new sender waits for UI acceptance, not just a successful Event.Set().
internal sealed class LauncherGate : IDisposable
{
    internal enum Result { Owner, Delivered, Legacy, Timeout }
    const string DefaultName = @"Local\CodexDragon.Launcher";
    readonly string protocol;
    readonly int timeoutMs, legacyMs;
    Mutex instance;
    EventWaitHandle ready;
    public bool IsOwner { get; private set; }

    public LauncherGate() : this(DefaultName, 8000, 1600) { }

    // Injectable names keep regression tests entirely outside the live session.
    internal LauncherGate(string name, int timeoutMs, int legacyMs)
    {
        this.timeoutMs = timeoutMs;
        this.legacyMs = legacyMs;
        protocol = name + ".Handoff.V401";
        bool created;
        instance = new Mutex(true, name, out created);
        if (created) Claim();
    }

    void Claim()
    {
        IsOwner = true;
        // Existence distinguishes a starting/exiting current tray from a
        // legacy tray. A dead predecessor may have left a stale signalled bit.
        ready = new EventWaitHandle(false, EventResetMode.ManualReset, protocol);
        ready.Reset();
    }

    public void MarkReady() { ready.Set(); }
    public void BeginExit() { if (ready != null) ready.Reset(); }

    static bool Take(Mutex gate, int waitMs)
    {
        try { return gate.WaitOne(waitMs); }
        catch (AbandonedMutexException) { return true; }
    }

    string Receipt(string name)
    {
        return protocol + ".Accepted." + name.Substring(name.LastIndexOf('\\') + 1);
    }

    // Called on the owner's UI thread after its exiting check, immediately
    // before invoking the action. Local (non-forwarded) requests need no ack.
    public void Accept(string name)
    {
        if (!IsOwner || String.IsNullOrEmpty(name)) return;
        EventWaitHandle ack;
        if (EventWaitHandle.TryOpenExisting(Receipt(name), out ack))
            using (ack) ack.Set();
    }

    public Result Forward(string name, Action allowActivation)
    {
        if (IsOwner) return Result.Owner;
        var clock = Stopwatch.StartNew();
        // Serialize senders through delivery AND promotion. Auto-reset events
        // otherwise coalesce successive commands, and multiple launchers could
        // race to replace a shutting-down owner while a command is in flight.
        using (var handoff = new Mutex(false, protocol + ".Sender"))
        {
            if (!Take(handoff, timeoutMs)) return Result.Timeout;
            try
            {
                bool knownOwner = false;
                long entered = clock.ElapsedMilliseconds;
                using (var ack = String.IsNullOrEmpty(name) ? null :
                    new EventWaitHandle(false, EventResetMode.AutoReset, Receipt(name)))
                {
                    if (ack != null) ack.Reset();
                    while (true)
                    {
                        if (Take(instance, 0))
                        {
                            Claim();
                            return Result.Owner;
                        }
                        int remaining = timeoutMs - (int)clock.ElapsedMilliseconds;
                        if (remaining <= 0) return Result.Timeout;
                        EventWaitHandle marker;
                        if (EventWaitHandle.TryOpenExisting(protocol, out marker))
                        {
                            knownOwner = true;
                            using (marker)
                            {
                                if (marker.WaitOne(0))
                                {
                                    if (ack == null) return Result.Delivered;
                                    EventWaitHandle signal;
                                    if (EventWaitHandle.TryOpenExisting(name, out signal))
                                    {
                                        using (signal)
                                        {
                                            if (allowActivation != null) allowActivation();
                                            signal.Set();
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                        else if (!knownOwner && clock.ElapsedMilliseconds - entered >= legacyMs)
                            return Result.Legacy;
                        Thread.Sleep(Math.Min(20, remaining));
                    }
                    // The acknowledgement wins ties, so a completed command
                    // followed immediately by shutdown will not run twice.
                    int index;
                    int budget = Math.Max(0, timeoutMs - (int)clock.ElapsedMilliseconds);
                    try { index = WaitHandle.WaitAny(new WaitHandle[] { ack, instance }, budget); }
                    catch (AbandonedMutexException) { index = 1; }
                    if (index == 0) return Result.Delivered;
                    if (index == WaitHandle.WaitTimeout) return Result.Timeout;
                    Claim();
                    return Result.Owner;
                }
            }
            finally { handoff.ReleaseMutex(); }
        }
    }

    public void Dispose()
    {
        if (instance == null) return;
        if (IsOwner)
        {
            BeginExit();
            instance.ReleaseMutex();
            IsOwner = false;
        }
        if (ready != null) { ready.Dispose(); ready = null; }
        instance.Dispose();
        instance = null;
    }
}
