using System;
using System.Threading;
using Outcome = LauncherGate.Result;

// Standalone regression: no tray, real launcher events, settings or client.
internal static class LauncherGateTests
{
    static int checks;
    static string Scope() { return @"Local\DragonHandoffTest." + Guid.NewGuid().ToString("N"); }
    static EventWaitHandle Signal(string name)
    {
        return new EventWaitHandle(false, EventResetMode.AutoReset, name);
    }
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        checks++;
    }

    sealed class Sender : IDisposable
    {
        readonly Thread worker;
        readonly ManualResetEvent entered = new ManualResetEvent(false);
        public Outcome Result;
        public int Activations;
        Exception error;

        public Sender(string scope, string command, int timeout = 3000, Action<LauncherGate> promoted = null)
        {
            worker = new Thread(() => {
                try
                {
                    using (var gate = new LauncherGate(scope, timeout, 75))
                    {
                        entered.Set();
                        Result = gate.Forward(command, () => Activations++);
                        if (gate.IsOwner != (Result == Outcome.Owner))
                            throw new Exception("ownership mismatch");
                        if (gate.IsOwner && promoted != null) promoted(gate);
                    }
                }
                catch (Exception e) { error = e; }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            Check(entered.WaitOne(3000), "sender did not start");
        }

        public void Pending() { Check(!worker.Join(120), "sender returned before UI accepted"); }
        public void ExpectHandoff()
        {
            Check(worker.Join(6000), "concurrent handoff hung");
            bool winner = Result == Outcome.Owner;
            Expect(winner ? Outcome.Owner : Outcome.Delivered, winner ? 0 : 1);
        }
        public void Expect(Outcome expected, int activations)
        {
            Check(worker.Join(4000), "sender did not finish");
            if (error != null) throw error;
            Check(Result == expected, "expected " + expected + ", received " + Result);
            Check(Activations == activations, "unexpected activation count");
        }
        public void Dispose() { entered.Dispose(); }
    }

    static void Starting()
    {
        string scope = Scope(), name = scope + ".Launch";
        using (var owner = new LauncherGate(scope, 3000, 75))
        using (var signal = Signal(name))
        using (var send = new Sender(scope, name))
        {
            Check(owner.IsOwner, "first instance");
            send.Pending();
            Check(!signal.WaitOne(0), "not ready yet");
            owner.MarkReady();
            Check(signal.WaitOne(2000), "first command");
            owner.Accept(scope + ".AnotherCommand");
            send.Pending();
            owner.Accept(name);
            send.Expect(Outcome.Delivered, 1);
            using (var tray = new Sender(scope, null)) tray.Expect(Outcome.Delivered, 0);
        }
    }

    static void ImmediateRestart(bool inFlight)
    {
        string scope = Scope(), name = scope + ".Launch";
        using (var owner = new LauncherGate(scope, 3000, 75))
        using (var signal = Signal(name))
        {
            owner.MarkReady();
            if (!inFlight) owner.BeginExit();
            using (var send = new Sender(scope, name))
            {
                if (inFlight) Check(signal.WaitOne(2000), "close while command is enqueued");
                owner.BeginExit();
                send.Pending();
                Check(!signal.WaitOne(0), "must not send to dying tray");
                owner.Dispose();
                send.Expect(Outcome.Owner, inFlight ? 1 : 0);
            }
        }
    }

    static void ConcurrentRestart()
    {
        string scope = Scope(), name = scope + ".Toggle";
        using (var owner = new LauncherGate(scope, 3000, 75))
        using (var signal = Signal(name))
        {
            owner.MarkReady();
            owner.BeginExit();
            int promoted = 0, actions = 0;
            Action<LauncherGate> receive = gate => {
                Interlocked.Increment(ref promoted);
                gate.MarkReady();
                for (int i = 0; i < 3; i++)
                {
                    if (!signal.WaitOne(2000)) throw new Exception("lost command on handoff");
                    Interlocked.Increment(ref actions);
                    gate.Accept(name);
                }
            };
            using (var a = new Sender(scope, name, 5000, receive))
            using (var b = new Sender(scope, name, 5000, receive))
            using (var c = new Sender(scope, name, 5000, receive))
            using (var d = new Sender(scope, name, 5000, receive))
            {
                owner.Dispose();
                foreach (var sender in new[] { a, b, c, d }) sender.ExpectHandoff();
                Check(promoted == 1 && actions == 3, "one tray and three distinct forwards");
            }
        }
    }

    static void MissingAndLegacy()
    {
        string scope = Scope(), name = scope + ".Launch";
        using (var owner = new LauncherGate(scope, 3000, 75))
        {
            using (var slow = new Sender(scope, name, 250)) slow.Expect(Outcome.Timeout, 0);
            owner.MarkReady();
            using (var missing = new Sender(scope, name, 250)) missing.Expect(Outcome.Timeout, 0);
            using (var signal = Signal(name))
            using (var blocked = new Sender(scope, name, 250)) blocked.Expect(Outcome.Timeout, 1);
        }
        using (var legacy = new Mutex(true, scope))
        {
            using (var send = new Sender(scope, name)) send.Expect(Outcome.Legacy, 0);
            legacy.ReleaseMutex();
            using (var next = new Sender(scope, name)) next.Expect(Outcome.Owner, 0);
        }
        Mutex orphan = null;
        var thread = new Thread(() => { orphan = new Mutex(true, scope); });
        thread.Start();
        thread.Join();
        using (orphan)
        using (var send = new Sender(scope, name)) send.Expect(Outcome.Owner, 0);
    }

    [STAThread] static void Main()
    {
        Starting();
        ImmediateRestart(false);
        ImmediateRestart(true);
        ConcurrentRestart();
        MissingAndLegacy();
        Console.WriteLine("PASS {0} isolated launcher handoff checks", checks);
    }

}
