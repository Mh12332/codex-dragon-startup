using System;
using System.IO;
using Opt = ChatWallpaper.Options;

// An isolated end-to-end check also creates the optional portable theme set.
// Only built-in images and fresh defaults are used, never the user's settings.
static class SeasonThemeTests
{
    static readonly string[] Keys = { "bloom", "rain", "maple", "snow", "manga", "tide", "pencil", "pixel", "coast", "radio", "mint", "shuttle", "press", "kite", "white" };
    static readonly string[] Titles = { "樱下提交", "听雨终端", "枫色来信", "初雪联调", "雾樱手帐", "潮声终端", "琥珀小鸭", "雪夜像素", "海风编译", "深夜电台", "薄荷缓存", "月面漫游", "油墨工坊", "风筝信号", "云端回邮" };

    static Opt Create(int i)
    {
        var draft = new Opt { AppearanceVersion=2, IntroMode="full", AudioMode="all" };
        DragonStudio.ApplyPreset(draft, Keys[i], draft.IntroMode);
        if (i == 14) draft.Motif = "paper";
        if (i >= 4 && i < 8)
        {
            int s = i - 4;
            draft.WorkspaceStyle = "quiet";
            draft.Motif = StudioMotifs.Keys[s + 1];
            draft.CrownHue = StudioMotifs.SeasonHues[s];
            draft.Crown = new[] { "line", "aurora", "line", "lunar" }[s];
            draft.PortraitScale = new[] { 88, 94, 91, 86 }[s];
            draft.Light = new[] { 44, 49, 52, 41 }[s];
            draft.Strength = new[] { 51, 58, 54, 60 }[s];
            draft.Reading = 83;
            draft.ReadWidth = 54;
            draft.Frost = 97;
            draft.FocusFade = true;
            draft.Glint = false;
        }
        return draft;
    }

    static void Verify(Opt received, Opt expected)
    {
        if (!ThemeFile.SameAsset(received.Image, expected.Image) || received.LibraryId != null)
            throw new InvalidDataException("Theme asset or library provenance mismatch.");
        var copy = received.Copy();
        copy.Image = expected.Image;
        if (!copy.SameAs(expected)) throw new InvalidDataException("Appearance settings changed in transit.");
    }

    static void VerifyPathRecovery(string root, ChatWallpaper store)
    {
        var prefs = new DragonContext.Preferences();
        store.Save(Create(0));
        store.Save(Create(1));
        string settings = Path.Combine(root, "chat-wallpaper.json");
        var json = new System.Web.Script.Serialization.JavaScriptSerializer();
        for (int side=0; side<2; side++)
        {
            var broken = Create(1);
            if (side==0) broken.Image = "\"bad.png\"";
            else broken.Sidebar.Image = "\"bad.png\"";
            string invalid = json.Serialize(broken);
            File.WriteAllText(settings, invalid);
            var recovery = new ChatWallpaper(root, DragonContext.StillPath);
            Verify(recovery.Read(prefs), Create(0));
            if (!recovery.RecoveryPending || File.ReadAllText(settings) != invalid)
                throw new InvalidDataException("Invalid local paths should fall back without overwriting user settings.");
        }
        Console.WriteLine("PASS backup recovery for malformed chat and sidebar paths");
    }

    [STAThread]
    static void Main()
    {
        string checks = AppDomain.CurrentDomain.BaseDirectory;
        string output = Path.GetFullPath(Path.Combine(checks, "..", "themes31"));
        string root = Directory.CreateDirectory(Path.Combine(checks, "seasons-" + Guid.NewGuid().ToString("N"))).FullName;
        Directory.CreateDirectory(output);
        var store = new ChatWallpaper(root, DragonContext.StillPath);
        try
        {
            VerifyPathRecovery(root, store);
            for (int i=0; i<Keys.Length; i++)
            {
                string title = Titles[i];
                string path = Path.Combine(output, title + ".dragon");
                var draft = Create(i);
                if(i>=8 && StudioMotifs.Valid(draft.Motif)=="classic")throw new InvalidDataException("Journey motif missing.");
                ThemeFile.Write(path, draft);
                string original = File.ReadAllText(path);
                if (original.Contains(@":\\") || original.Contains("file:/"))
                    throw new InvalidDataException("Local path in portable theme.");
                var imported = ThemeFile.Read(path, store);
                Verify(imported, draft);
                var item = store.Library.Save(title, imported);
                var renamed = store.Library.Rename(item, title + "副本");
                Verify(store.Library.Load(renamed), draft);
                store.Library.Delete(renamed);
                if (store.Library.List().Length != 0 || File.ReadAllText(path) != original)
                    throw new InvalidDataException("Deleting a saved copy affected its source.");
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
        Console.WriteLine("PASS 15 portable themes, embedded artwork, import, save, rename, reload, delete and source preservation");
    }
}
