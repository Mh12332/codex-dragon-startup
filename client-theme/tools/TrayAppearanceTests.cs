using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// No NotifyIcon or client process. Exercise the isolated TOML transaction and
// invoke the same menu item callbacks that keyboard and pointer input share.
static class TrayAppearanceTests
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Refused<T>(Action save,string message) where T:Exception{
        try{save();}catch(T){return;}
        throw new Exception(message);
    }

    static void CheckConfig(string file){
        var state=new TrayAppearance(file);
        Check(state.Read()=="system"&&!state.Save("system",false)&&!File.Exists(file),"implicit system remains implicit");
        const string raw="# kept\r\n[desktop]\r\nappearanceTheme = 'light'  # local\r\nother = true\r\n"+
            "[desktop.appearanceDarkChromeTheme]\r\naccent = '#5252ab'\r\n[extra]\r\np = 1\r\n";
        File.WriteAllText(file,raw);
        Check(state.Read()=="light","fresh on open");
        string intervening=raw.Replace("p = 1","p = 2").Replace("#5252ab","#1212cb");
        File.WriteAllText(file,intervening);
        Refused<InvalidOperationException>(()=>state.Save("dark",true),"unsaved draft");
        Check(File.ReadAllText(file)==intervening,"blocked action made no edits");
        Check(state.Save("dark",false)&&state.Read()=="dark","dark readback");
        string dark=intervening.Replace("'light'","'dark'");
        Check(File.ReadAllText(file)==dark,"only desktop.appearanceTheme changed");
        Check(!state.Save("dark",false),"no duplicate commit or saved notification");
        File.WriteAllText(file,intervening);
        Refused<IOException>(()=>state.Save("system",false),"conflicting external edit");
        Check(File.ReadAllText(file)==intervening,"new Codex preference retained");
        Check(state.Read()=="light"&&state.Save("system",false),"follow system");
        Check(File.ReadAllText(file)==intervening.Replace("'light'","'system'"),"explicit system round trip");
        const string broken="[desktop]\nappearanceTheme = '???'\n";
        File.WriteAllText(file,broken);
        Check(state.Read()==null,"do not claim system on invalid data");
        Refused<InvalidDataException>(()=>state.Save("light",false),"invalid TOML refused");
        Check(File.ReadAllText(file)==broken,"bad config not overwritten");
        File.Delete(file);
        Check(state.Read()==null,"missing profile not treated as first launch");
        Refused<IOException>(()=>state.Save("light",false),"missing file not recreated");
        Check(!File.Exists(file),"no unintended configuration");
        File.WriteAllText(file,dark);
        Check(state.Read()=="dark"&&state.Save("light",false),"recovered mode");
        Check(File.ReadAllText(file)==intervening,"recovered profile intact");
    }

    static void CheckMenu(){
        using(var menu=new DragonMenu(()=>{},page=>{},()=>{},()=>{},()=>{})){
            var entry=menu.Items.OfType<ToolStripMenuItem>().Single(item=>item.AccessibleName!=null&&item.AccessibleName.StartsWith("Codex 外观"));
            var modes=entry.DropDownItems.OfType<ToolStripMenuItem>().ToArray();
            Check(modes.Length==3&&modes.Select(item=>item.Text).SequenceEqual(new[]{"浅色","深色","跟随系统"}),"native submenu");
            string request=null;
            menu.ClientModeAction=key=>request=key;
            foreach(bool dark in new[]{false,true}){
                menu.UpdateState(dark,false,"short");
                foreach(string key in new[]{"light","dark","system"}){
                    menu.SetClientMode(null);
                    var option=modes.Single(item=>item.Name==key);
                    option.PerformClick();
                    Check(request==key&&modes.All(item=>!item.Checked),"request before verification");
                    menu.SetClientMode(key);
                    Check(modes.Single(item=>item.Checked)==option&&entry.AccessibleName.Contains(option.Text),
                        "one verified mode, accessible label");
                }
            }
        }
    }

    [STAThread] static int Main(string[] args){
        string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"tray-appearance-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            CheckConfig(Path.Combine(root,"sample.toml"));
            Console.WriteLine("PASS tray appearance transaction, stale edits, draft guard and readback");
            if(!args.Contains("--config-only")){
                CheckMenu();
                Console.WriteLine("PASS tray appearance menu commands and checked state");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
