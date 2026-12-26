using System;
using System.IO;
using System.ComponentModel;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FluxDeck
{
    // Windows HID transport. Only the vendor interface of the XF-CN001 can be opened.
    internal static class Hid
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Interface { public int size; public Guid cls; public int flags; public IntPtr reserved; }
        [StructLayout(LayoutKind.Sequential, Size = 64)]
        struct Caps { public ushort usage, page, input, output, feature; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, string unused, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError=true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr info, IntPtr dev, ref Guid cls, int index, ref Interface face);
        [DllImport("setupapi.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr info, ref Interface face, IntPtr detail, int size, out int used, IntPtr unused);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr info);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr security,int mode,uint flags,IntPtr template);
        internal static SafeFileHandle Open(out int input)
        {
            Guid g; HidD_GetHidGuid(out g);
            input = 0;
            IntPtr list = SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18);
            if(list == new IntPtr(-1)) throw new Win32Exception();
            IntPtr detail = Marshal.AllocHGlobal(4096);
            try {
                Interface face = new Interface(); face.size = Marshal.SizeOf(face);
                for (int i=0; SetupDiEnumDeviceInterfaces(list,IntPtr.Zero,ref g,i,ref face); i++) {
                    int used;
                    Marshal.WriteInt32(detail,IntPtr.Size==8 ? 8 : 6);
                    if(!SetupDiGetDeviceInterfaceDetail(list,ref face,detail,4096,out used,IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                    if(!path.StartsWith(@"\\?\hid#vid_1500&pid_3003&mi_00#",StringComparison.OrdinalIgnoreCase)) continue;
                    var h = CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
                    if(h.IsInvalid) throw new Win32Exception();
                    try {
                        IntPtr p; Caps c;
                        if(!HidD_GetPreparsedData(h,out p) || p==IntPtr.Zero) throw new IOException("Cannot read HID descriptor.");
                        try {
                            if(HidP_GetCaps(p,out c)!=0x110000) throw new IOException("Invalid HID descriptor.");
                        } finally { HidD_FreePreparsedData(p); }
                        if(c.usage!=1 || c.page!=0xffa0 || c.output!=1025 || c.input<12 || c.input>4096)
                            throw new IOException(String.Format("Unexpected HID {0:X4}/{1} IN {2} OUT {3}.",c.page,c.usage,c.input,c.output));
                        input=c.input;
                        return h;
                    } catch { h.Dispose(); throw; }
                }
                return null;
            } finally { Marshal.FreeHGlobal(detail); SetupDiDestroyDeviceInfoList(list); }
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle h, IntPtr data, int length, IntPtr count, IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h, IntPtr data, int length, IntPtr count, IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int count, bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

        // One outstanding report per pipe, with stable native buffers until completion or cancellation.
        internal sealed class Pipe : IDisposable
        {
            SafeFileHandle handle;
            internal readonly ManualResetEvent Ready = new ManualResetEvent(false);
            IntPtr data, ov;
            int size;
            bool pending;
            public Pipe(SafeFileHandle h,int length) {
                handle=h; size=length;
                data=Marshal.AllocHGlobal(length);
                ov=Marshal.AllocHGlobal(32);
            }
            void Start(bool read) {
                if(pending) throw new InvalidOperationException();
                Ready.Reset();
                for(int i=0;i<32;i+=8) Marshal.WriteInt64(ov,i,0);
                Marshal.WriteIntPtr(ov,2*IntPtr.Size+8,Ready.SafeWaitHandle.DangerousGetHandle());
                bool done=read ? ReadFile(handle,data,size,IntPtr.Zero,ov) : WriteFile(handle,data,size,IntPtr.Zero,ov);
                if(!done && Marshal.GetLastWin32Error()!=997) throw new Win32Exception();
                pending=true;
                if(done) Ready.Set();
            }
            int Finish() {
                int n;
                bool ok=GetOverlappedResult(handle,ov,out n,true);
                pending=false;
                if(!ok) throw new Win32Exception();
                return n;
            }
            internal void Receive() { Start(true); }
            internal byte[] Read() {
                int n=Finish();
                if(n<=0 || n>size) throw new IOException("USB disconnected.");
                byte[] report=new byte[n];
                Marshal.Copy(data,report,0,n);
                return report;
            }
            internal void Send(byte[] report) {
                if(report.Length!=size) throw new ArgumentException("Wrong report size");
                Marshal.Copy(report,0,data,size);
                Start(false);
                if(!Ready.WaitOne(1300)) throw new TimeoutException("USB write timed out.");
                if(Finish()!=size) throw new IOException("Short USB write.");
            }
            public void Dispose() {
                if(pending) {
                    CancelIoEx(handle,ov); int n;
                    GetOverlappedResult(handle,ov,out n,true);
                }
                Marshal.FreeHGlobal(ov); Marshal.FreeHGlobal(data);
                Ready.Dispose();
            }
        }
    }
}
