using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

sealed class IntroReadiness : IDisposable
{
    readonly IntPtr owner;
    readonly Timer timer;
    readonly Condition composer = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
        new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
        new OrCondition(
            new PropertyCondition(AutomationElement.ClassNameProperty, "ProseMirror"),
            new OrCondition(Array.ConvertAll(new[] {
                "消息", "随心输入", "询问 ChatGPT", "开始新聊天", "和 Codex 一起工作",
                "Message", "Ask ChatGPT", "Start a new chat", "Type anything", "Work with Codex", "Ask anything"
            }, name => (Condition)new PropertyCondition(AutomationElement.NameProperty, name,
                PropertyConditionFlags.IgnoreCase)))));
    volatile bool ready;
    volatile bool disposed;
    bool previousMatch;

    public bool IsReady { get { return ready; } }

    public IntroReadiness(IntPtr owner)
    {
        this.owner = owner;
        timer = new Timer(Probe, null, Timeout.Infinite, Timeout.Infinite);
        timer.Change(0, Timeout.Infinite);
    }

    void Probe(object unused)
    {
        if (disposed || !NativeWindowApi.IsWindowVisible(owner)) return;
        bool found = false;
        try
        {
            // Match the visible, enabled composer by its role and label. No content or input is read.
            var root = AutomationElement.FromHandle(owner);
            var input = root.FindFirst(TreeScope.Descendants, composer);
            if (input != null) {
                var box = input.Current.BoundingRectangle;
                found = !box.IsEmpty && box.Width>0 && box.Height>0;
            }
        }
        catch (ElementNotAvailableException) { }
        catch (ArgumentException) { } // The native host closed before FromHandle.
        catch (InvalidOperationException) { }
        catch (COMException) { }
        ready = found && previousMatch;
        previousMatch = found;
        if (disposed || ready) return;
        try { timer.Change(found ? 80 : 180, Timeout.Infinite); }
        catch (ObjectDisposedException) { }
    }

    public void Dispose() { disposed = true; timer.Dispose(); }
}
