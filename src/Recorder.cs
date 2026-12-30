using System;
using System.Linq;

namespace Aha
{
    public enum Gate { Open, Locked, Sleeping, Disconnected, Unavailable }
    public sealed class Snapshot
    {
        public Ledger Data;
        public Period Live;
        public bool Paused;
        public string Error;
        public Gate State;
    }
    public sealed class Recorder : IDisposable
    {
        readonly object sync=new object();
        readonly IStore store;
        Ledger data;
        Period live;
        bool paused,done;
        Gate state;
        long lastWall,lastAwake;
        string error;
        public bool Recovered {get;private set;}
        public Recorder(IStore repository)
        {
            store=repository;
            data=store.Read();
            var last=store.Checkpoint();
            if(last==null) return;
            // 提交后、清理前意外退出，按同一时段 ID 恢复且只恢复一次。
            if(!data.Periods.Any(p=>p.Id==last.Id))
            {
                var d=data.Copy();
                d.Periods.Add(new Period(last.Id,false,last.A,last.B,"中断恢复"));
                store.Save(d);data=d; Recovered=true;
            }
            store.Clear();
        }
        public Snapshot Get()
        {
            lock(sync) return new Snapshot{Data=data,Live=live,Paused=paused,State=state,Error=error};
        }
        void Commit(Action<Ledger> change)
        {
            var copy=data.Copy(); change(copy); store.Save(copy);data=copy;
        }
        public void Edit(Action<Ledger> change)
        {
            lock(sync)
            {
                if(done) throw new ObjectDisposedException("Recorder");
                Commit(change);
            }
        }
        void Finish()
        {
            if(live==null) return;
            if(live.B>live.A && !data.Periods.Any(p=>p.Id==live.Id))
            {
                var p=live;
                Commit(d=>d.Periods.Add(p));
            }
            store.Clear();
            live=null;
        }
        void Fault(Exception ex)
        {
            paused=true;
            error="写入失败，监测已暂停。请检查空间和权限后点「恢复」。\n"+ex.Message;
        }
        public void Pause(bool value)
        {
            lock(sync)
            {
                if(done)return;
                try{Finish();paused=value;error=null;}
                catch(Exception ex){Fault(ex);}
            }
        }
        public void Boundary(Gate gate)
        {
            lock(sync)
            {
                if(done)return;
                state=gate;
                try{Finish();}
                catch(Exception ex){Fault(ex);}
            }
        }
        public static bool Continuous(long elapsedWall,long elapsedAwake)
        {
            // 大间隙、时钟跳变和未收到休眠广播时都保守断开。
            return elapsedWall>=0 && elapsedWall<=2500 && elapsedAwake>=0 && elapsedAwake<=2500 && Math.Abs(elapsedWall-elapsedAwake)<=600;
        }
        // wallMs 是 Unix 毫秒，awakeMs 是排除睡眠的系统单调时钟。可注入固定采样验证。
        public void Sample(long wallMs,long awakeMs,bool foreground,Gate gate)
        {
            lock(sync)
            {
                if(done)return;
                state=gate;
                if(paused)return;
                try
                {
                    long t=wallMs/1000;
                    if(live!=null && !Continuous(wallMs-lastWall,awakeMs-lastAwake)) Finish();
                    if(gate!=Gate.Open){Finish();return;}
                    if(!foreground)
                    {
                        // 相邻正常的前台切换，以第一笔非前台采样作为边界；中断则止于最后一笔有效前台采样。
                        if(live!=null && wallMs-lastWall<=1500 && t>live.B)
                            live=new Period(live.Id,false,live.A,t,"电脑监测");
                        Finish();return;
                    }
                    lastWall=wallMs;lastAwake=awakeMs;
                    if(live==null) live=new Period(false,t,t,"电脑监测");
                    else if(t>live.B)
                    {
                        var next=new Period(live.Id,false,live.A,t,"电脑监测");
                        store.Mark(next);
                        live=next;
                    }
                }
                catch(Exception ex){Fault(ex);}
            }
        }
        public void Dispose()
        {
            lock(sync)
            {
                if(done)return;done=true;
                try{Finish();}finally{store.Dispose();}
            }
        }
    }
}
