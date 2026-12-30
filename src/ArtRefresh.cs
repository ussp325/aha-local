using System;
using System.Threading;
using System.Threading.Tasks;

namespace Aha
{
    // 运行在窗口的同步上下文。定时器与手动检查共用一个在途任务，实际网络和磁盘工作在后台完成。
    public sealed class ArtRefresh : IDisposable
    {
        readonly IArtTransport transport;
        readonly ArtStore storage;
        readonly Func<DateTime> utc;
        CancellationTokenSource pending;
        DateTime next;
        bool stopped;
        public bool Busy {get{return pending!=null;}}
        public bool Automatic {get;private set;}
        public bool Available {get{return transport!=null;}}
        public string Status {get;private set;}
        public ArtPack Pack {get;private set;}
        public DateTime NextCheck {get{return next;}}
        public DateTime? LastSuccess {get;private set;}
        public event Action Changed;
        public ArtRefresh(ArtStore store,IArtTransport network,Func<DateTime> testClock=null)
        {
            storage=store;transport=network;utc=testClock??(()=>DateTime.UtcNow);
            Pack=store.Restore();Automatic=Available&&store.Automatic;
            Status=Available?DefaultStatus():"演示模式使用内置图，不会联网";
        }
        string DefaultStatus()
        {
            return !Automatic?"自动更新已关闭，可手动检查":Pack==null?"正在使用内置图片":"正在使用上次保存的 "+Pack.Count+" 张启动器图片";
        }
        void Publish(){if(!stopped&&Changed!=null)Changed();}
        public void SetAutomatic(bool value)
        {
            if(stopped||!Available||Automatic==value)return;
            storage.SetAutomatic(value);Automatic=value;
            if(!value&&pending!=null)pending.Cancel();
            next=DateTime.MinValue;Status=DefaultStatus();Publish();
        }
        public bool Due {get{return !stopped&&Automatic&&!Busy&&utc()>=next;}}
        public async Task<bool> Check(bool manual)
        {
            if(stopped||!Available||Busy||(!manual&&!Due))return false;
            var source=new CancellationTokenSource();
            source.CancelAfter(TimeSpan.FromSeconds(110));
            var token=source.Token;
            var old=Pack;
            pending=source;Status="正在检查米哈游启动器图库…";Publish();
            try
            {
                var result=await Task.Run(()=>{
                    ArtPack now=ArtFeed.Fetch(transport,old,token);
                    token.ThrowIfCancellationRequested();
                    if(now!=old)storage.Save(now,token);
                    return now;
                },token);
                if(stopped)return false;
                token.ThrowIfCancellationRequested();
                Pack=result;
                LastSuccess=utc();
                next=LastSuccess.Value.AddHours(6);
                Status=(old==Pack?"已是最新":"已更新")+"  ·  "+Pack.Count+" 张  ·  "+LastSuccess.Value.ToLocalTime().ToString("MM/dd HH:mm",Clock.Inv);
                return true;
            }
            catch(Exception)
            {
                if(!stopped)
                {
                    next=utc().AddMinutes(30);
                    Status=token.IsCancellationRequested&&!Automatic?DefaultStatus():
                        "检查未完成，保留"+(Pack==null?"内置图片":"上次图库")+(Automatic?"，30 分钟后重试":"");
                }
                return false;
            }
            finally
            {
                source.Dispose();pending=null;Publish();
            }
        }
        public void Dispose(){stopped=true;if(pending!=null)pending.Cancel();}
    }
}
