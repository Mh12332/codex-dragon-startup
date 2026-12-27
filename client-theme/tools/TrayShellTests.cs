// Optional Windows desktop integration test. Uses only this process's
// temporary icon; never sends a command to a user's active instance.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class TrayShellTests
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Notice
    {
        internal uint Size;
        internal IntPtr Window;
        internal uint Id, Flags, Message;
        internal IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Tip;
        internal uint State, Mask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] internal string Info;
        internal uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] internal string Title;
        internal uint InfoFlags;
        internal Guid Key;
        internal IntPtr Balloon;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Identifier {internal uint Size;internal IntPtr Window;internal uint Id;internal Guid Key;}
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {internal int Left,Top,Right,Bottom;}
    delegate bool Visit(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,Visit callback,IntPtr data);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier id,out Bounds rect);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint op,ref Notice icon);
    static IntPtr OwnIcon(){
        IntPtr result=IntPtr.Zero;
        EnumThreadWindows(GetCurrentThreadId(),delegate(IntPtr h,IntPtr data){
            var key=new Identifier{Size=(uint)Marshal.SizeOf(typeof(Identifier)),Window=h,Id=1};
            Bounds rect;
            if(Shell_NotifyIconGetRect(ref key,out rect)<0)return true;
            result=h;return false;
        },IntPtr.Zero);
        return result;
    }
    static void Require(bool ok,string text){if(!ok)throw new Exception(text);}
    [STAThread] static int Main(string[] args){
        if(Array.IndexOf(args,"--isolated-icon")<0)return 2;
        try{
            Application.EnableVisualStyles();
            using(var icon=DragonBrand.Status(DragonBrand.LightTaskbar(),SystemInformation.SmallIconSize.Width,Color.MediumSpringGreen))
            using(var test=new NotifyIcon{Text="Codex Dragon · 临时自检",Icon=icon,Visible=true}){
                var health=new TrayHealth(test);
                health.Tick(2000);
                IntPtr hwnd=OwnIcon();uint pid;
                Require(hwnd!=IntPtr.Zero && GetWindowThreadProcessId(hwnd,out pid)==GetCurrentThreadId()
                    && pid==(uint)System.Diagnostics.Process.GetCurrentProcess().Id,"No own icon");
                var id=new Notice{Size=(uint)Marshal.SizeOf(typeof(Notice)),Window=hwnd,Id=1};
                Require(Shell_NotifyIcon(2,ref id),"Could not simulate missing icon");
                Require(test.Visible && OwnIcon()==IntPtr.Zero,"Icon-loss precondition failed");
                health.Tick(18000);
                Require(OwnIcon()!=IntPtr.Zero,"Automatic recovery failed");
                health.Check(22000,true);
                Require(OwnIcon()!=IntPtr.Zero,"Manual recovery failed");
            }
            Require(OwnIcon()==IntPtr.Zero,"Temporary icon remained");
            Console.WriteLine("PASS Windows shell registration, simulated loss, recovery, refresh and cleanup");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
