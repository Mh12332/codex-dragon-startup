using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal interface IWallpaperPipe : IDisposable
{
    int ClientId { get; }
    bool Running { get; }
    Action PageChanged { set; }
    Dictionary<string,object> Call(string method,object parameters,string session,CancellationToken cancellation);
}

// Only the two private pipe endpoints are inherited by the launched Store client.
sealed class WallpaperPipe : IWallpaperPipe
{
    readonly AnonymousPipeServerStream send = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.Inheritable);
    readonly AnonymousPipeServerStream receive = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
    readonly BlockingCollection<Dictionary<string, object>> replies = new BlockingCollection<Dictionary<string, object>>(32);
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
    Process client;
    int sequence;
    public int ClientId {get {return client.Id;}}
    public Action PageChanged { get; set; }
    public bool Running { get { return client != null && !client.HasExited; } }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup { public int size; public IntPtr reserved, desktop, title; public int x,y,w,h,cx,cy,fill,flags; public short show, reservedSize; public IntPtr reservedData,input,output,error,attributes; }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process, thread; public int id, threadId; }
    [DllImport("kernel32", SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
    [DllImport("kernel32", SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr previous,IntPtr returned);
    [DllImport("kernel32")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateProcess(string application,StringBuilder command,IntPtr security,IntPtr threadSecurity,bool inherit,uint flags,IntPtr environment,string cwd,ref Startup startup,out ProcessInfo info);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32",SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32",SetLastError=true)] static extern bool TerminateProcess(IntPtr process,uint exitCode);
    [DllImport("kernel32",SetLastError=true)] static extern bool PeekNamedPipe(IntPtr pipe,IntPtr data,uint size,IntPtr read,IntPtr available,IntPtr left);

    public WallpaperPipe(string executable,string aliasName,bool probeOnly=false)
    {
        IntPtr size = IntPtr.Zero, list = IntPtr.Zero, handles = IntPtr.Zero;
        bool initialized = false;
        try
        {
            string alias=ClientEntry.AliasPath(aliasName);
            if(!ClientEntry.HasAlias(alias))throw new IOException("请检查 Windows 应用执行别名或更新客户端");
            InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);
            list = Marshal.AllocHGlobal(size);
            initialized = InitializeProcThreadAttributeList(list,1,0,ref size);
            if (!initialized) throw new Win32Exception();
            var input = send.ClientSafePipeHandle.DangerousGetHandle();
            var output = receive.ClientSafePipeHandle.DangerousGetHandle();
            handles = Marshal.AllocHGlobal(IntPtr.Size * 2);
            Marshal.WriteIntPtr(handles,input);
            Marshal.WriteIntPtr(handles,IntPtr.Size,output);
            if (!UpdateProcThreadAttribute(list,0,new IntPtr(0x20002),handles,new IntPtr(IntPtr.Size*2),IntPtr.Zero,IntPtr.Zero)) throw new Win32Exception();
            var startup = new Startup { size = Marshal.SizeOf(typeof(Startup)), attributes = list };
            var command = new StringBuilder(string.Format("\"{0}\" --remote-debugging-pipe --remote-debugging-io-pipes={1},{2}", alias,input.ToInt64(),output.ToInt64()));
            ProcessInfo info;
            // Verify the image, package and pipe inheritance before startup. Only
            // our new, still suspended child can ever enter the cleanup branch.
            const uint suspended=4, extended=0x80000;
            if (!CreateProcess(alias,command,IntPtr.Zero,IntPtr.Zero,true,extended|suspended,IntPtr.Zero,Path.GetDirectoryName(executable),ref startup,out info)) throw new Win32Exception();
            bool running=false;
            try {
                if(!ClientEntry.Identified(info.process,executable))throw new IOException("商店身份未通过验证");
                send.DisposeLocalCopyOfClientHandle();
                receive.DisposeLocalCopyOfClientHandle();
                if(!PeekNamedPipe(receive.SafePipeHandle.DangerousGetHandle(),IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero))
                    throw new IOException("客户端未继承壁纸管道");
                if(probeOnly){send.WriteByte(0);return;}
                client=Process.GetProcessById(info.id);
                if(ResumeThread(info.thread)==uint.MaxValue)throw new Win32Exception();
                running=true;
            } finally {
                if(!running)TerminateProcess(info.process,0);
                CloseHandle(info.thread);CloseHandle(info.process);
            }
            new Thread(Read) { IsBackground = true }.Start();
        }
        catch { Dispose(); throw; }
        finally
        {
            if (initialized) DeleteProcThreadAttributeList(list);
            if (list != IntPtr.Zero) Marshal.FreeHGlobal(list);
            if (handles != IntPtr.Zero) Marshal.FreeHGlobal(handles);
        }
    }
    void Read()
    {
        var buffer = new byte[32768];
        var decoder = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        try
        {
            using (var packet = new MemoryStream())
            {
                int count;
                while ((count = receive.Read(buffer,0,buffer.Length)) > 0)
                {
                    int start = 0;
                    for (int i=0; i<count; i++)
                    {
                        if (buffer[i] != 0) continue;
                        packet.Write(buffer,start,i-start);
                        var value = decoder.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(packet.GetBuffer(),0,(int)packet.Length));
                        object method;
                        if(value.TryGetValue("method",out method) &&
                           ((string)method=="Page.frameNavigated" || (string)method=="Target.targetCreated" ||
                            (string)method=="Target.targetInfoChanged" || (string)method=="Target.targetDestroyed")){
                            var notify=PageChanged;if(notify!=null)notify();
                        }
                        if (value.ContainsKey("id") && !replies.TryAdd(value)) return;
                        packet.SetLength(0);
                        start = i+1;
                    }
                    packet.Write(buffer,start,count-start);
                    if (packet.Length > decoder.MaxJsonLength) return;
                }
            }
        }
        catch (Exception) { }
        finally {
            replies.CompleteAdding();
            var notify = PageChanged;
            if (notify != null) notify();
        }
    }
    public Dictionary<string,object> Call(string method, object parameters, string session,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var request = new Dictionary<string,object> { {"id", ++sequence}, {"method",method}, {"params",parameters ?? new object()} };
        if (session != null) request["sessionId"] = session;
        var bytes = Packet(json.Serialize(request));
        cancellation.ThrowIfCancellationRequested();
        send.Write(bytes,0,bytes.Length);
        return AwaitReply(replies,sequence,cancellation);
    }
    // Leave the last byte zeroed for the pipe delimiter. Appending a NUL to
    // the UTF-16 request would copy the entire embedded image a second time.
    internal static byte[] Packet(string request)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(request) + 1];
        Encoding.UTF8.GetBytes(request,0,request.Length,bytes,0);
        return bytes;
    }
    // Interrupt a normal reply wait on shutdown. A late reply from an
    // interrupted call must not be mistaken for the subsequent cleanup reply.
    internal static Dictionary<string,object> AwaitReply(BlockingCollection<Dictionary<string,object>> replies,
        int expected,CancellationToken cancellation)
    {
        Dictionary<string,object> reply;
        while (replies.TryTake(out reply,5000,cancellation))
        {
            if (Convert.ToInt32(reply["id"]) != expected) continue;
            if (reply.ContainsKey("error")) throw new InvalidOperationException("页面正在切换，请稍候");
            return (Dictionary<string,object>)reply["result"];
        }
        if (replies.IsCompleted) throw new IOException("客户端壁纸连接已关闭");
        throw new TimeoutException("客户端未回应壁纸连接");
    }
    public void Dispose()
    {
        send.Dispose(); receive.Dispose();
        if (client != null) client.Dispose();
    }
}
