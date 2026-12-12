Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class PrismCompiler {
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Pointer(IntPtr obj);
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] input,IntPtr length,string name,IntPtr macros,IntPtr includes,string entry,string profile,uint flags,uint flags2,out IntPtr result,out IntPtr errors);
    static IntPtr Call(IntPtr blob,int slot){
        var method=Marshal.ReadIntPtr(Marshal.ReadIntPtr(blob),IntPtr.Size*slot);
        return ((Pointer)Marshal.GetDelegateForFunctionPointer(method,typeof(Pointer)))(blob);
    }
    public static string Build(byte[] input){
        IntPtr code,errors;
        int hr=D3DCompile(input,(IntPtr)input.Length,"Prism",IntPtr.Zero,IntPtr.Zero,"main","ps_2_0",0,0,out code,out errors);
        try{
            if(hr<0) throw new Exception(Marshal.PtrToStringAnsi(Call(errors,3)));
            byte[] data=new byte[(int)Call(code,4)];
            Marshal.Copy(Call(code,3),data,0,data.Length);
            return Convert.ToBase64String(data);
        }finally{
            if(code!=IntPtr.Zero)Marshal.Release(code);
            if(errors!=IntPtr.Zero)Marshal.Release(errors);
        }
    }
}
"@
$bytes = [PrismCompiler]::Build([IO.File]::ReadAllBytes("$PSScriptRoot/Prism.hlsl"))
"// Generated from tools/Prism.hlsl by tools/CompilePrism.ps1`npartial class Prism { const string Bytecode = `"$bytes`"; }" | Set-Content "$PSScriptRoot/../source/PrismCode.cs" -Encoding ascii
