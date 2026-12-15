using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

static class ShellIdentity
{
    internal const string Id = "OpenAI.Codex_2p2nqsd0c76g0!App";
    internal static bool IsClient(string path)
    {
        return path.IndexOf(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) >= 0 &&
            (path.EndsWith(@"_2p2nqsd0c76g0\app\ChatGPT.exe", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(@"_2p2nqsd0c76g0\app\Codex.exe", StringComparison.OrdinalIgnoreCase));
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid guid; public uint pid; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Variant {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(8)] public IntPtr ptr;
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Store {
        void Count(out uint count);
        void At(uint index,out Key key);
        void Get(ref Key key,out Variant result);
        void Set(ref Key key,ref Variant value);
        void Commit();
    }
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd,ref Guid iid,out Store store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr handle,ref int length,StringBuilder id);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    static string Read(Store store,ref Key key) {
        Variant v;
        store.Get(ref key,out v);
        try { return v.type==31 ? Marshal.PtrToStringUni(v.ptr) : v.type==0 ? "" : "?"; }
        finally { PropVariantClear(ref v); }
    }
    public static string Check(IntPtr hwnd,bool repair) {
        if(hwnd==IntPtr.Zero)return "等待主窗口";
        Store store=null;
        try {
            int pid;
            GetWindowThreadProcessId(hwnd,out pid);
            using(var process=Process.GetProcessById(pid)) {
                var path=process.MainModule.FileName;
                if(!IsClient(path))return "未识别客户端";
                var app=new StringBuilder(512);int length=app.Capacity;
                int result=GetApplicationUserModelId(process.Handle,ref length,app);
                if(result==0) return "原生应用身份 · "+app;
                if(result!=15703)return "身份查询失败 "+result;
            }
            Guid guid=typeof(Store).GUID;
            Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(hwnd,ref guid,out store));
            var key=new Key{guid=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),pid=5};
            var current=Read(store,ref key);
            if(current==Id)return "窗口已关联官方应用";
            if(current!="")return "保留窗口已有标识 "+current;
            if(!repair)return "窗口未关联";
            var value=new Variant{type=31,ptr=Marshal.StringToCoTaskMemUni(Id)};
            try { store.Set(ref key,ref value); store.Commit(); }
            finally { PropVariantClear(ref value); }
            return Read(store,ref key)==Id ? "窗口已关联官方应用" : "关联未生效";
        } catch(Exception e) { return "窗口关联失败 · "+e.Message; }
        finally { if(store!=null)Marshal.ReleaseComObject(store); }
    }
}
