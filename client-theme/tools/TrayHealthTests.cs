using System;

// Exercise the schedule with a fake shell and deterministic elapsed time.
// Do not create an icon, access Explorer or alter notification preferences.
internal static class TrayHealthTests
{
    static int checks;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++;
    }

    static void HealthyAndFolded()
    {
        Check(TrayHealth.Found(0), "S_OK visible");
        Check(TrayHealth.Found(1), "S_FALSE folded");
        Check(!TrayHealth.Found(unchecked((int)0x80004005)), "negative HRESULT");
        int reads = 0, writes = 0;
        var health = new TrayHealth(() => { reads++; return TrayHealth.Found(1); }, () => writes++);
        health.Tick(0);
        health.Tick(1499);
        Check(reads == 0, "let shell settle");
        health.Tick(1500);
        health.Tick(3000);
        health.Tick(16499);
        Check(reads == 1, "normal poll rate");
        health.Tick(16500);
        Check(reads == 2 && writes == 0, "never touch a folded icon");
        Check(health.Check(16600, false).Contains("已注册") && writes == 0, "explicit check");
        Check(health.Check(16700, true).Contains("重新注册") && writes == 1, "manual repair");
        health.Check(16800, true);
        Check(writes == 1, "debounce");
        health.Check(17700, true);
        Check(writes == 2, "next manual repair");
    }

    static void RecoverAndThrottle()
    {
        int writes = 0;
        bool missing = true;
        var health = new TrayHealth(() => !missing, () => writes++);
        health.Tick(1500);
        Check(writes == 1, "first missing icon");
        for (int i = 1501; i < 3500; i += 50) health.Check(i, false);
        Check(writes == 1, "explicit checks respect cooldown");
        health.Tick(3500);
        Check(writes == 2, "second attempt");
        health.Tick(11499);
        Check(writes == 2, "longer cooldown");
        health.Tick(11500);
        Check(writes == 3, "third attempt");
        health.Tick(26500);
        Check(writes == 3, "health probe without refresh");
        health.Tick(41500);
        Check(writes == 4, "backoff");
        for (int i = 41501; i < 161500; i += 100) health.Tick(i);
        Check(writes == 4, "persistent failure has bounded retry rate");
        missing = false;
        health.Check(162000, false);
        missing = true;
        health.Check(162100, false);
        Check(writes == 5, "new loss after shell recovery");
        health.Check(162200, true);
        Check(writes == 6, "manual overrides automatic cooldown");
    }

    static void ErrorPaths()
    {
        int writes = 0;
        var health = new TrayHealth(() => null, () => writes++);
        Check(health.Check(0, false).Contains("无法确认") && writes == 0, "indeterminate is not missing");
        Check(health.Check(100, true).Contains("无法确认") && writes == 1, "no false claim");
        var unavailable = new TrayHealth(() => { throw new EntryPointNotFoundException(); }, () => writes++);
        unavailable.Tick(2000);
        Check(writes == 1, "unsupported shell");
        bool present = false;
        TrayHealth broken = null;
        broken = new TrayHealth(() => present, () => {
            writes++;
            broken.Check(3000, false);
            if (writes == 2) throw new InvalidOperationException();
            present = true;
        });
        Check(broken.Check(3000, false).Contains("失败") && writes == 2, "failure contained");
        Check(broken.Check(5000, false).Contains("重新注册") && writes == 3, "retry and verify");
        Check(broken.Check(5001, false).Contains("已注册") && writes == 3, "no extra registration");
    }

    [STAThread] static void Main()
    {
        HealthyAndFolded();
        RecoverAndThrottle();
        ErrorPaths();
        Console.WriteLine("PASS {0} isolated tray health checks", checks);
    }
}
