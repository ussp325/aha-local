using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Aha;

// 不联网的版本切换模拟。只用本地内嵌图片，所有配置都放在测试独立目录中。
class ArtTests
{
    const string Base="https://launcher-webstatic.mihoyo.com/launcher-public/art/";
    const string A=Base+"a.webp",B=Base+"b.webp",C=Base+"c.webp",D=Base+"d.png",E=Base+"e.jpg";
    static readonly StringBuilder log=new StringBuilder();
    static int count;
    static void Write(string text){Console.WriteLine(text);log.AppendLine(text);}
    static void Pass(bool ok,string name){if(!ok)throw new Exception(name);count++;Write("[通过] "+name);}
    static bool Fails(Action task){try{task();return false;}catch(Exception){return true;}}
    static string Manifest(params string[] urls)
    {
        var payload=String.Join(",",urls.Select(u=>"{\"background\":{\"url\":\""+u+"\"},\"icon\":{\"url\":\"ignored.png\"},\"video\":{\"url\":\"test.webm\"}}"));
        return "{\"retcode\":0,\"data\":{\"game_info_list\":["+
            "{\"game\":{\"biz\":\"other_cn\"},\"backgrounds\":[{\"background\":{\"url\":\"https://unused.invalid/a.jpg\"}}]},"+
            "{\"game\":{\"biz\":\"hkrpg_cn\"},\"backgrounds\":["+payload+"]}]}}";
    }
    static byte[] Image(string path){using(var input=UI.Resource(path))using(var output=new MemoryStream()){input.CopyTo(output);return output.ToArray();}}
    sealed class Transport:IArtTransport
    {
        public int Json,Images;
        public string FailAt;
        public bool Block;
        public string Reply=Manifest(A,B,C);
        public readonly ManualResetEventSlim Started=new ManualResetEventSlim(false);
        public byte[] Get(string url,int max,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(Block){Started.Set();token.WaitHandle.WaitOne(3500);token.ThrowIfCancellationRequested();}
            if(url==ArtFeed.Endpoint)
            {
                ++Json;
                if(Reply==null)throw new IOException("模拟断网");
                return Encoding.UTF8.GetBytes(Reply);
            }
            ++Images;
            if(!url.StartsWith(Base,StringComparison.Ordinal))throw new Exception("范围外的请求");
            var address=url.Split('?')[0];
            if(address==FailAt)throw new IOException("模拟第二张下载中断");
            if(address==E)return Encoding.UTF8.GetBytes("<html>invalid content</html>");
            if(address==D)return Image("classic.png");
            if(!url.EndsWith("/format,jpg"))throw new Exception("WebP 未请求转换");
            return Image(address==A?"film.jpg":address==B?"snow.jpg":"trailblazer.jpg");
        }
    }
    static void Verify(string root)
    {
        var none=CancellationToken.None;
        var urls=ArtFeed.Parse(Encoding.UTF8.GetBytes(Manifest(A,B,B,C)));
        Pass(urls.SequenceEqual(new[]{A,B,C}),"仅取 hkrpg_cn 的静态背景，忽略其他游戏、视频和跳转，清单去重保序");
        Pass(ArtFeed.ImageUrl(A).EndsWith("/format,jpg")&&ArtFeed.ImageUrl(D)==D,"WebP 通过同站请求 JPG，原生 PNG 地址不变");
        Pass(new[]{"http://launcher-webstatic.mihoyo.com/x.jpg","file:///C:/temp/x.jpg","https://launcher-webstatic.mihoyo.com.other.invalid/test.jpg",
                "https://admin@launcher-webstatic.mihoyo.com/x.jpg",Base+"xx.exe",A+"?other=1",A+"#123",Base+"../x.jpg",Base+"x.webm","https://127.0.0.1/a.webp"}
                .All(x=>!ArtFeed.IsSource(x)),"拒绝非 HTTPS、非官方域名、本地路径、可执行文件、附加参数和视频");
        Pass(Fails(()=>ArtFeed.Parse(Encoding.UTF8.GetBytes(Manifest())))&&Fails(()=>ArtFeed.Parse(Encoding.UTF8.GetBytes(Manifest(A).Replace("hkrpg_cn","hkrpg_global"))))&&
                Fails(()=>ArtFeed.Parse(Encoding.UTF8.GetBytes(Manifest(A).Replace("\"retcode\":0","\"retcode\":1"))))&&
                Fails(()=>ArtFeed.Parse(Encoding.UTF8.GetBytes("wrong json"))),"空清单、错误游戏、服务异常、格式错误都不可替换现有内容");
        Pass(Fails(()=>ArtFeed.Parse(new byte[ArtFeed.MaxJson+1]))&&
                Fails(()=>ArtFeed.Parse(Encoding.UTF8.GetBytes(Manifest(Enumerable.Range(1,ArtFeed.MaxCount+1).Select(i=>Base+i+".webp").ToArray()))))&&
                Fails(()=>ArtFeed.Verify(new byte[ArtFeed.MaxImage+1])),"清单大小、张数和单张图片均有限制");
        Pass(Fails(()=>ArtFeed.Verify(Image("film.jpg").Take(900).ToArray())),"损坏的图片即使扩展名正确也不能提交");
        var f=new Transport();
        var storage=new ArtStore(root);DateTime utc=new DateTime(2026,12,24,0,0,0,DateTimeKind.Utc);
        var defaultCover=new Covers(root);
        var first=new ArtRefresh(storage,f,()=>utc);
        Pass(first.Due&&first.Automatic&&first.Pack==null&&defaultCover.Index==0,"首次启动准备检查，空缓存时显示经典原图");
        Pass(first.Check(false).GetAwaiter().GetResult()&&f.Images==3&&f.Json==1&&first.Pack.Count==3,"正式自动检查获取首期 3 张图");
        defaultCover.Adopt(first.Pack);
        Pass(defaultCover.Index==0&&defaultCover.Image.PixelWidth==2200,"更新图库不改默认经典图");
        utc=utc.AddHours(6).AddSeconds(-1);
        Pass(!first.Due&&!first.Check(false).GetAwaiter().GetResult()&&f.Json==1,"检查成功后 5 小时 59 分 59 秒没有重复请求");
        utc=utc.AddSeconds(1);
        Pass(first.Due&&first.Check(false).GetAwaiter().GetResult()&&f.Json==2&&f.Images==3,"6 小时到点只查一次清单，不重复下载相同图片");
        defaultCover.Choose(2);
        Pass(defaultCover.Image.PixelWidth==1920&&defaultCover.Title(2)=="本期插画 01","动态插画按位置选择，新来源不会沿用过期角色名");
        f.Reply=Manifest(A,D,B,C);
        Pass(first.Check(true).GetAwaiter().GetResult()&&first.Pack.Count==4&&f.Images==4,"模拟换期增到 4 张，只下载新加入的一张，支持手动提前检查");
        defaultCover.Adopt(first.Pack);
        Pass(defaultCover.Index==2&&defaultCover.Image.PixelWidth==2200&&defaultCover.Available==4,"选中当期第二张时，同一位置随新一期替换");
        defaultCover.Choose(defaultCover.DynamicIndex(3));
        var reboot=new Covers(root,storage.Restore());
        Pass(reboot.Index==7&&reboot.Image.PixelWidth==1920,"超过三张的当期图可选，缓存重开仍能恢复");
        f.Reply=Manifest(A);
        first.Check(true).GetAwaiter().GetResult();reboot.Adopt(first.Pack);
        Pass(reboot.Index==1&&first.Pack.Count==1,"新一期只有主视觉，原位置暂缺时回到本期首图");
        f.Reply=Manifest(A,C,B,D);
        first.Check(true).GetAwaiter().GetResult();reboot.Adopt(first.Pack);
        Pass(reboot.Index==7&&reboot.Image.PixelWidth==2200,"恢复多张素材后回到此前选中的位置");
        int requested=f.Images;f.Reply=Manifest(C,A,D,B);
        first.Check(true).GetAwaiter().GetResult();
        Pass(f.Images==requested&&first.Pack.Urls[0]==C,"仅变换排序时按清单刷新，不重新下载");
        string own=Path.Combine(root,"mine.jpg");File.WriteAllBytes(own,Image("snow.jpg"));
        reboot.ChooseFile(own);var oldPicture=reboot.Image;
        f.Reply=Manifest(A,B,C);first.Check(true).GetAwaiter().GetResult();reboot.Adopt(first.Pack);
        Pass(reboot.Index==-1&&ReferenceEquals(reboot.Image,oldPicture)&&new Covers(root,first.Pack).Index==-1,"个人图片在更新和重启后均保留");
        string bin=Path.Combine(root,"Artwork","gallery.bin");
        byte[] previous=File.ReadAllBytes(bin);var old=first.Pack;
        f.Reply=Manifest(D,Base+"next.webp");f.FailAt=Base+"next.webp";
        Pass(!first.Check(true).GetAwaiter().GetResult()&&ReferenceEquals(first.Pack,old)&&File.ReadAllBytes(bin).SequenceEqual(previous)&&!File.Exists(bin+".new"),
            "第二张中途失败，不产生部分更新，磁盘缓存与在用图库保持原样");
        f.Reply=Manifest(E);
        Pass(!first.Check(true).GetAwaiter().GetResult()&&File.ReadAllBytes(bin).SequenceEqual(previous),"服务返回 HTML 时不替换旧图");
        f.Reply=null;
        Pass(!first.Check(true).GetAwaiter().GetResult()&&first.NextCheck==utc.AddMinutes(30)&&!first.Due&&storage.Restore().Count==3,"断网继续使用缓存，30 分钟后才自动重试");
        utc=utc.AddMinutes(30);f.Reply=Manifest(A,D);
        Pass(first.Due&&first.Check(false).GetAwaiter().GetResult()&&first.Pack.Count==2,"断网恢复后定时重试成功");
        first.SetAutomatic(false);
        var after=new ArtRefresh(new ArtStore(root),f,()=>utc);requested=f.Json;
        Pass(!after.Automatic&&!after.Check(false).GetAwaiter().GetResult()&&f.Json==requested,"关闭自动联网会跨重启保存，启动时不发请求");
        Pass(after.Check(true).GetAwaiter().GetResult()&&f.Json==requested+1&&!after.Automatic,"关闭自动更新后仍可手动查一次，不重新开启");
        after.SetAutomatic(true);
        Pass(after.Due&&new ArtStore(root).Automatic,"恢复自动更新后立即可检查");
        f.Block=true;
        var working=after.Check(false);bool started=f.Started.Wait(2000);
        Pass(started&&after.Busy&&!after.Check(true).GetAwaiter().GetResult(),"重复点击不会并发发起第二轮检查");
        after.SetAutomatic(false);
        Pass(!working.GetAwaiter().GetResult()&&!after.Busy&&after.Pack.Count==2,"取消网络检查不影响已用缓存");
        first.Dispose();after.Dispose();
        byte[] tampered=File.ReadAllBytes(bin);
        tampered[7+Encoding.UTF8.GetByteCount(Base)]=(byte)'v';
        File.WriteAllBytes(bin,tampered);
        Pass(new ArtStore(root).Restore().Count==3,"主缓存中图片地址意外变化时不会沿用错误映射");
        File.WriteAllText(bin,"broken");
        Pass(new ArtStore(root).Restore().Count==3,"主缓存损坏时自动恢复上一套验证通过的缓存");
        File.WriteAllText(bin+".bak","broken");
        Pass(new ArtStore(root).Restore()==null&&new Covers(null).Index==0,"主备缓存均损坏时可用离线内置图，经典仍为默认");
        Pass(!File.Exists(Path.Combine(root,"history.json"))&&!File.Exists(Path.Combine(root,"running.json")),"图库模块不创建或改写计时账本及活跃采样");
    }
    [STAThread] public static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        var dir=Path.Combine(Path.GetTempPath(),"aha-art-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Write("aha · 独立图库测试，模拟国服清单和换期，无实际网络请求。");
            Verify(dir);Write("图库测试通过 "+count+" 项。");return 0;
        }
        catch(Exception error){Write("[失败] "+error);return 1;}
        finally
        {
            if(Directory.Exists(dir))Directory.Delete(dir,true);
            File.WriteAllText(args.Length>0?args[0]:"art-results.txt",log.ToString(),new UTF8Encoding(true));
        }
    }
}
