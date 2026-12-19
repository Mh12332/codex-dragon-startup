using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// The window's taskbar ID is not a substitute for the Windows package identity.
internal static class ClientEntry
{
    internal const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    internal const string MainId = Family + "!App", SkyId = Family + "!Skydive";
    internal const string Product = "ms-windows-store://pdp/?ProductId=9PLM9XGG6VKS";
    [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager
    {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,
            [MarshalAs(UnmanagedType.LPWStr)]string args,uint options,out uint pid);
    }
    static readonly Guid Manager = new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C");
    internal static void Activate(bool skydive)
    {
        object broker=Activator.CreateInstance(Type.GetTypeFromCLSID(Manager,true));
        try {
            var api=(IApplicationActivationManager)broker;
            uint pid;
            int code=api.ActivateApplication(skydive?SkyId:MainId,null,0,out pid);
            if(code<0 && skydive) code=api.ActivateApplication(MainId,"--open-skydive",0,out pid);
            if(code<0)throw new IOException((skydive?"无法打开 Skydive":"无法打开客户端")+"。请在 Microsoft Store 检查更新。 (0x"+code.ToString("X8")+")");
        } finally {Marshal.ReleaseComObject(broker);}
    }
    static void Fallback(string id)
    {
        var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        using(Process.Start(new ProcessStartInfo(explorer,@"shell:AppsFolder\"+id){UseShellExecute=false})){}
    }
    internal static void OpenSky()
    {
        try { Activate(true); }
        catch(COMException){Fallback(SkyId);}
        catch(IOException){Fallback(SkyId);}
    }
    internal static void OpenNative()
    {
        try { Activate(false); }
        catch(COMException){Fallback(MainId);}
        catch(IOException){Fallback(MainId);}
    }
    static void OpenUri(string uri)
    {
        using(Process.Start(new ProcessStartInfo(uri){UseShellExecute=true})){}
    }
    internal static void Updates()
    {
        try{ OpenUri(Product); }
        catch (System.ComponentModel.Win32Exception){ OpenUri("https://apps.microsoft.com/detail/9plm9xgg6vks"); }
    }
    internal static string AliasPath(string name)
    {
        if(name!="chatgpt-desktop.exe" && name!="codex-desktop.exe")throw new IOException("客户端未注册支持的启动别名");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WindowsApps",Family,name);
    }
    internal static bool HasAlias(string file)
    {
        return File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0;
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern int GetPackageFamilyName(IntPtr handle,ref int length,StringBuilder name);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern int GetApplicationUserModelId(IntPtr handle,ref int length,StringBuilder name);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool QueryFullProcessImageName(IntPtr handle,uint flags,StringBuilder path,ref int size);
    internal static bool Identified(IntPtr handle,string expected)
    {
        var path=new StringBuilder(32768);int size=path.Capacity;
        var family=new StringBuilder(256);int count=family.Capacity;
        var app=new StringBuilder(256);int n=app.Capacity;
        return QueryFullProcessImageName(handle,0,path,ref size) &&
            String.Equals(path.ToString(),expected,StringComparison.OrdinalIgnoreCase) &&
            GetPackageFamilyName(handle,ref count,family)==0 && family.ToString()==Family &&
            GetApplicationUserModelId(handle,ref n,app)==0 && app.ToString()==MainId;
    }
    internal static string Describe(NativeWindowApi.Host host)
    {
        if(host==null)return "客户端未运行";
        try {
            using(var p=Process.GetProcessById(host.Pid)){
                var family=new StringBuilder(256);int n=family.Capacity;
                int code=GetPackageFamilyName(p.Handle,ref n,family);
                if(code==15700)return "当前进程缺少商店身份。保存工作后从客户端托盘完全退出，再用龙娘启动一次。";
                if(code==0 && family.ToString()==Family)return "已识别商店身份  ·  "+p.MainModule.FileVersionInfo.ProductVersion;
            }
        }catch(Exception){}
        return "暂时无法识别应用身份";
    }
}
