using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace Aha
{
    public interface IStore : IDisposable
    {
        Ledger Read();
        void Save(Ledger data);
        Period Checkpoint();
        void Mark(Period p);
        void Clear();
    }
    // 正式数据与正在计时的最后一次采样分离。写文件先落盘，再在同一卷原子替换。
    public sealed class LocalStore : IStore
    {
        public readonly string Folder,MainFile,Journal,Backup;
        readonly FileStream lease;
        public LocalStore(string path)
        {
            Folder=Path.GetFullPath(path);
            Directory.CreateDirectory(Folder);
            MainFile=Path.Combine(Folder,"history.json");
            Backup=MainFile+".bak";
            Journal=Path.Combine(Folder,"running.json");
            try {lease=new FileStream(Path.Combine(Folder,"open.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException ex){throw new IOException("数据目录已被占用。请检查任务栏托盘中是否已经打开 aha。",ex);}
        }
        public static T Load<T>(string path)
        {
            using(var input=File.OpenRead(path))
            {
                var serializer=new DataContractJsonSerializer(typeof(T),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=Int32.MaxValue});
                return (T)serializer.ReadObject(input);
            }
        }
        static void Write<T>(string path,T value,string backup)
        {
            string tmp=path+".tmp";
            using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                var serializer=new DataContractJsonSerializer(typeof(T),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=Int32.MaxValue});
                serializer.WriteObject(stream,value);
                stream.Flush(true);
            }
            if(File.Exists(path)) File.Replace(tmp,path,backup,true);
            else File.Move(tmp,path);
        }
        public Ledger Read()
        {
            if(!File.Exists(MainFile))
            {
                if(File.Exists(Backup)) throw new IOException("主文件缺失。请先备份数据目录，再从 history.json.bak 恢复。");
                return new Ledger();
            }
            try
            {
                Ledger d=Load<Ledger>(MainFile);
                d.Validate();
                return d;
            }
            catch(Exception e){throw new IOException("历史文件无法安全读取。已保留原文件，请检查 history.json 和上一版 history.json.bak。\n"+e.Message,e);}
        }
        public void Save(Ledger data)
        {
            data.Validate();
            Write(MainFile,data,Backup);
        }
        public Period Checkpoint()
        {
            if(!File.Exists(Journal)) return null;
            var p=Load<Period>(Journal);
            p.Validate();
            if(p.Phone) throw new InvalidDataException("临时采样文件中设备不正确。");
            return p;
        }
        public void Mark(Period p) {p.Validate();Write(Journal,p,null);}
        public void Clear(){if(File.Exists(Journal)) File.Delete(Journal);}
        public void Dispose(){lease.Dispose();}
    }
    // 仅供显式 --demo 演示和测试使用。不打开正式目录，也不读前台进程。
    public sealed class MemoryStore : IStore
    {
        public Ledger Data=new Ledger();
        public Period Last;
        public Ledger Read(){return Data.Copy();}
        public void Save(Ledger data){data.Validate();Data=data.Copy();}
        public Period Checkpoint(){return Last;}
        public void Mark(Period p){Last=p;}
        public void Clear(){Last=null;}
        public void Dispose(){}
    }
}
