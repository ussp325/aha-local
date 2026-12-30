using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Aha
{
    public sealed class ReportLine
    {
        public int Number {get;set;}
        public string Original {get;set;}
        public string Result {get;set;}
        public string Reason {get;set;}
        public bool Warning {get;set;}
        public string Key;
    }
    public sealed class ImportPlan
    {
        public readonly List<PhoneEvent> Add=new List<PhoneEvent>();
        public readonly List<BadLine> Malformed=new List<BadLine>();
        public readonly List<ReportLine> Lines=new List<ReportLine>();
        public int Duplicates,BadCount,PendingGroups,AlreadyBad,Warnings,ValidLines;
        public int TotalChanges {get{return Add.Count+Malformed.Count;}}
        public string Summary {get{return String.Format("新增 {0} 条有效事件，重复 {1} 条，格式错误 {2} 行",Add.Count,Duplicates,BadCount);}}
        public void Apply(Ledger target,long time)
        {
            // 预览期间电脑计时仍可能更新；只追加差量，不用预览时的副本覆盖新时段。
            var known=new HashSet<string>(target.Events.Select(e=>e.Key));
            foreach(var e in Add) if(known.Add(e.Key)) target.Events.Add(e);
            var bad=new HashSet<string>(target.Bad.Select(b=>b.Id));
            foreach(var b in Malformed) if(bad.Add(b.Id)) target.Bad.Add(b);
            if(ValidLines>0) target.LastImport=time;
        }
    }
    public static class Importer
    {
        const int MaxBytes=16*1024*1024;
        static readonly Regex StampPattern=new Regex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}:[0-9]{2}(Z|[+-][0-9]{2}:[0-9]{2})$",RegexOptions.CultureInvariant);
        public static string ReadFile(string path)
        {
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>MaxBytes) throw new IOException("单次导入上限为 16 MiB，请分段复制日志。");
                var bytes=new byte[(int)stream.Length];
                int off=0;
                while(off<bytes.Length)
                {
                    int n=stream.Read(bytes,off,bytes.Length-off);
                    if(n<=0) throw new IOException("文件在读取时发生变化，请重试。");
                    off+=n;
                }
                try
                {
                    string text=new UTF8Encoding(false,true).GetString(bytes);
                    if(text.IndexOf('\0')>=0) throw new IOException("检测到非文本或 UTF-16 文件，请转换为 UTF-8 纯文本。");
                    return text.TrimStart('\uFEFF');
                }
                catch(DecoderFallbackException) {throw new IOException("无法按 UTF-8 读取，请先另存为 UTF-8 纯文本。");}
            }
        }
        public static string ParseLine(string input,out PhoneEvent ev)
        {
            ev=null;
            string line=input.Trim().TrimStart('\uFEFF').Trim();
            int comma=line.IndexOf(',');
            if(comma<0) return line.Contains("，")?"请用英文逗号 , 分隔":"缺少英文逗号 ,";
            if(comma!=1 || (line[0]!='0' && line[0]!='1')) return "首列必须是 1（开始）或 0（结束）";
            string date=line.Substring(2).Trim();
            if(date.Length==19) return "缺少时区偏移，请加上 +08:00 等偏移或 Z";
            if(!StampPattern.IsMatch(date)) return "格式应为 yyyy-MM-dd HH:mm:ss+08:00 或以 Z 结尾";
            long t;
            if(!Clock.ReadOffset(date,out t)) return "日期、时间或时区偏移无效";
            ev=new PhoneEvent{At=t,Start=line[0]=='1',Raw=input};
            return null;
        }
        static string BadId(string line)
        {
            using(var digest=SHA256.Create()) return Convert.ToBase64String(digest.ComputeHash(Encoding.UTF8.GetBytes(line)));
        }
        public static ImportPlan Preview(string text,Ledger original)
        {
            if(text==null) text="";
            if(text.Length>MaxBytes || text.IndexOf('\0')>=0) throw new IOException("请使用不超过 16 MiB 的 UTF-8 纯文本。");
            var result=new ImportPlan();
            var ids=new HashSet<string>(original.Events.Select(e=>e.Key));
            var bads=new HashSet<string>(original.Bad.Select(b=>b.Id));
            var incoming=new HashSet<string>();
            using(var r=new StringReader(text.TrimStart('\uFEFF')))
            {
                string raw;int n=0;
                while((raw=r.ReadLine())!=null)
                {
                    n++;
                    if(String.IsNullOrWhiteSpace(raw)) continue;
                    if(result.Lines.Count>=200000) throw new IOException("单次最多 20 万行，请分批导入。");
                    var detail=new ReportLine{Number=n,Original=raw.Length>512?raw.Substring(0,512)+"…":raw};
                    result.Lines.Add(detail);
                    PhoneEvent ev;
                    string issue=ParseLine(raw,out ev);
                    if(ev==null)
                    {
                        result.BadCount++;
                        string key=BadId(raw.Trim());
                        var bad=new BadLine{Id=key,Line=n,Raw=detail.Original,Why=issue};
                        detail.Key=bad.Key;detail.Warning=true;detail.Result="格式错误";detail.Reason=issue;
                        if(bads.Add(key)) result.Malformed.Add(bad);
                        else {result.AlreadyBad++;detail.Reason+="（已留存）";}
                        continue;
                    }
                    result.ValidLines++;
                    incoming.Add(ev.Key);detail.Key=ev.Key;
                    if(!ids.Add(ev.Key)) {result.Duplicates++;detail.Result="重复";}
                    else {result.Add.Add(ev);detail.Result="新增";}
                    detail.Reason=ev.Start?"开始":"结束";
                }
            }
            var combined=original.Copy();
            result.Apply(combined,Clock.Now);
            var view=new Book(combined);
            var warnings=new Dictionary<string,string>();
            foreach(var row in view.Issues)
            {
                if(!row.Keys.Any(k=>incoming.Contains(k))) continue;
                foreach(string key in row.Keys) warnings[key]=row.Source+" · "+row.Problem;
                result.PendingGroups++;
            }
            foreach(var line in result.Lines)
            {
                string why;
                if(warnings.TryGetValue(line.Key,out why)){line.Reason=why;line.Warning=true;}
                else if(view.Suppressed.Contains(line.Key)) line.Reason+="（已人工处理）";
            }
            result.Warnings=result.Lines.Count(x=>x.Warning);
            return result;
        }
    }
}
