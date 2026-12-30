using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;

namespace Aha
{
    public static class Foreground
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder text,ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out ulong time);
        [DllImport("Wtsapi32.dll",CharSet=CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr server,int session,int info,out IntPtr buffer,out int count);
        [DllImport("Wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr address);
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int index,StringBuilder value,int bytes,out int needed);
        public static bool Matches(string image,bool visible,bool minimized)
        {
            if(!visible || minimized || String.IsNullOrEmpty(image))return false;
            int pos=Math.Max(image.LastIndexOf('\\'),image.LastIndexOf('/'));
            return String.Equals(image.Substring(pos+1),"StarRail.exe",StringComparison.OrdinalIgnoreCase);
        }
        public static bool IsGame()
        {
            IntPtr h=GetForegroundWindow();
            if(h==IntPtr.Zero || IsIconic(h) || !IsWindowVisible(h))return false;
            uint pid;
            if(GetWindowThreadProcessId(h,out pid)==0||pid==0)return false;
            // 只请求有限查询权限。路径仅在本次判断存在，不读取内存、标题、账号或保存进程表。
            IntPtr p=OpenProcess(0x1000,false,pid);
            if(p==IntPtr.Zero) return false;
            try
            {
                int count=1024;var s=new StringBuilder(count);
                if(!QueryFullProcessImageName(p,0,s,ref count))
                {
                    count=32768;s=new StringBuilder(count);
                    if(!QueryFullProcessImageName(p,0,s,ref count)) return false;
                }
                return Matches(s.ToString(),true,false) && h==GetForegroundWindow() && !IsIconic(h);
            }
            finally {CloseHandle(p);}
        }
        public static long Awake()
        {
            ulong value;
            if(QueryUnbiasedInterruptTime(out value)) return (long)(value/10000UL);
            return (long)(Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency));
        }
        public static Gate CurrentGate()
        {
            IntPtr memory;int count;
            // WTSSessionInfoEx = 25。按 8 字节对齐的联合体仅取 SessionState、SessionFlags，不解码其他信息。
            if(WTSQuerySessionInformation(IntPtr.Zero,-1,25,out memory,out count))
            {
                try
                {
                    if(count>=20 && Marshal.ReadInt32(memory)==1)
                    {
                        int connected=Marshal.ReadInt32(memory,12),flag=Marshal.ReadInt32(memory,16);
                        if(connected!=0)return Gate.Disconnected;
                        if(flag==0)return Gate.Locked;
                        if(flag==1)return Gate.Open;
                    }
                }
                finally {WTSFreeMemory(memory);}
            }
            // WTS 不可用时仅承认可读的默认输入桌面。
            IntPtr desktop=OpenInputDesktop(0,false,1);
            if(desktop==IntPtr.Zero) return Gate.Unavailable;
            try
            {
                var s=new StringBuilder(128);int bytes;
                if(!GetUserObjectInformation(desktop,2,s,s.Capacity*2,out bytes)) return Gate.Unavailable;
                return String.Equals(s.ToString(),"Default",StringComparison.OrdinalIgnoreCase)?Gate.Open:Gate.Locked;
            }
            finally{CloseDesktop(desktop);}
        }
    }
    public sealed class WindowsProbe : IDisposable
    {
        [DllImport("Wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr hwnd,int flags);
        [DllImport("Wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr hwnd);
        readonly Recorder engine;
        readonly object gate=new object();
        readonly HwndSource source;
        readonly IntPtr hwnd;
        readonly Timer timer;
        readonly bool registered;
        bool disposed,asleep,locked,away;
        public event Action TimeZoneChanged;
        public WindowsProbe(Recorder recorder,IntPtr handle)
        {
            engine=recorder;hwnd=handle;source=HwndSource.FromHwnd(handle);
            source.AddHook(Hook);
            registered=WTSRegisterSessionNotification(handle,0);
            timer=new Timer(Poll,null,0,1000);
        }
        public bool HasNotifications {get{return registered;}}
        public void Poll(object ignored)
        {
            if(!Monitor.TryEnter(gate))return;
            try
            {
                if(disposed||engine.Get().Paused)return;
                var status=asleep?Gate.Sleeping:locked?Gate.Locked:away?Gate.Disconnected:Foreground.CurrentGate();
                bool match=status==Gate.Open && Foreground.IsGame();
                long wall=(DateTime.UtcNow.Ticks-Clock.Epoch.Ticks)/TimeSpan.TicksPerMillisecond;
                engine.Sample(wall,Foreground.Awake(),match,status);
            }
            catch(Exception) {engine.Boundary(Gate.Unavailable);}
            finally {Monitor.Exit(gate);}
        }
        // 保留消息分发入口，真实窗口消息和自动化测试走相同的中断逻辑。
        public void OnSignal(int msg,int code)
        {
            lock(gate)
            {
                if(disposed)return;
                if(msg==0x02b1)
                {
                    switch(code)
                    {
                        case 7:locked=true;break; // WTS_SESSION_LOCK
                        case 8:locked=false;break;
                        case 2:case 4:case 6:away=true;break;
                        case 1:case 3:case 5:away=false;break;
                        default:return;
                    }
                }
                else if(msg==0x0218)
                {
                    if(code==4) asleep=true; // PBT_APMSUSPEND
                    else if(code==7||code==18||code==6) asleep=false;
                    else return;
                }
                else if(msg==0x0011 || msg==0x0016) {engine.Boundary(Gate.Disconnected);return;}
                else return;
                engine.Boundary(asleep?Gate.Sleeping:locked?Gate.Locked:away?Gate.Disconnected:Gate.Open);
            }
        }
        IntPtr Hook(IntPtr win,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==0x02b1 || msg==0x0218 || msg==0x0011 || msg==0x0016) OnSignal(msg,unchecked((int)w.ToInt64()));
            else if(msg==0x001E || msg==0x001A)
            {
                TimeZoneInfo.ClearCachedData();
                var action=TimeZoneChanged;if(action!=null)action();
            }
            return IntPtr.Zero;
        }
        public void Dispose()
        {
            lock(gate)
            {
                if(disposed)return;disposed=true;
                timer.Dispose();
                if(registered) WTSUnRegisterSessionNotification(hwnd);
                if(!source.IsDisposed) source.RemoveHook(Hook);
            }
        }
    }
}
