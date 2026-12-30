using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media.Imaging;

namespace Aha
{
    // 只解析星铁的静态背景。不跟随活动链接，不读取本机启动器目录或任何游戏数据。
    public sealed class ArtFeed
    {
        public const string Endpoint="https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=jGHBHlcOq1&language=zh-cn";
        public const int MaxCount=12,MaxImage=12*1024*1024,MaxTotal=48*1024*1024,MaxJson=1024*1024;
        [DataContract] sealed class Result
        {
            [DataMember(IsRequired=true)]public int retcode{get;set;}
            [DataMember]public Data data{get;set;}
        }
        [DataContract] sealed class Data{[DataMember]public GameInfo[] game_info_list{get;set;}}
        [DataContract] sealed class GameInfo
        {
            [DataMember]public Game game{get;set;}
            [DataMember]public Artwork[] backgrounds{get;set;}
        }
        [DataContract] sealed class Game{[DataMember]public string biz{get;set;}}
        [DataContract] sealed class Artwork{[DataMember]public Asset background{get;set;}}
        [DataContract] sealed class Asset{[DataMember]public string url{get;set;}}
        public static bool IsSource(string url)
        {
            Uri u;
            if(String.IsNullOrWhiteSpace(url)||url.Length>1024||!Uri.TryCreate(url,UriKind.Absolute,out u)||
                u.Scheme!=Uri.UriSchemeHttps||u.Port!=443||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||
                url.IndexOfAny(new[]{'\\','%','\r','\n','\t',' '})>=0||url.Contains(".."))return false;
            string host=u.IdnHost;
            if(host!="launcher-webstatic.mihoyo.com"&&host!="act-webstatic.mihoyo.com"&&host!="webstatic.mihoyo.com")return false;
            var path=u.AbsolutePath.ToLowerInvariant();
            return path.EndsWith(".webp",StringComparison.Ordinal)||path.EndsWith(".jpg",StringComparison.Ordinal)||
                path.EndsWith(".jpeg",StringComparison.Ordinal)||path.EndsWith(".png",StringComparison.Ordinal);
        }
        public static string ImageUrl(string src)
        {
            if(!IsSource(src))throw new InvalidDataException("来源地址无效。");
            // 调用同一官方 CDN 的图片格式转换，避免依赖 Windows 的可选 WebP 扩展。
            return src.EndsWith(".webp",StringComparison.OrdinalIgnoreCase)?src+"?x-oss-process=image/quality,q_95/format,jpg":src;
        }
        public static string[] Parse(byte[] json)
        {
            if(json==null||json.Length<2||json.Length>MaxJson)throw new InvalidDataException("清单长度无效。");
            Result doc;
            using(var input=new MemoryStream(json,false))
            {
                var format=new DataContractJsonSerializer(typeof(Result),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=24000});
                doc=(Result)format.ReadObject(input);
            }
            if(doc==null||doc.retcode!=0||doc.data==null||doc.data.game_info_list==null)throw new InvalidDataException("启动器清单暂不可用。");
            var item=doc.data.game_info_list.FirstOrDefault(g=>g!=null&&g.game!=null&&g.game.biz=="hkrpg_cn");
            if(item==null||item.backgrounds==null)throw new InvalidDataException("清单未提供国服星铁背景。");
            var urls=new List<string>();
            foreach(var entry in item.backgrounds)
            {
                if(entry==null||entry.background==null||String.IsNullOrWhiteSpace(entry.background.url))continue;
                string address=entry.background.url;
                if(!IsSource(address))throw new InvalidDataException("出现不受支持的背景来源或格式。");
                if(!urls.Contains(address))urls.Add(address);
                if(urls.Count>MaxCount)throw new InvalidDataException("本期图片过多。");
            }
            if(urls.Count==0)throw new InvalidDataException("未找到可用的静态图片。");
            return urls.ToArray();
        }
        internal static void CheckImageHeader(byte[] bytes)
        {
            if(bytes==null||bytes.Length<32||bytes.Length>MaxImage)throw new InvalidDataException("图片大小无效。");
            int size=bytes.Length;
            bool jpg=bytes[0]==255&&bytes[1]==216&&bytes[2]==255&&bytes[size-2]==255&&bytes[size-1]==217;
            bool png=bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71&&Encoding.ASCII.GetString(bytes,size-8,4)=="IEND";
            if(!jpg&&!png)throw new InvalidDataException("下载的文件不是完整的 JPG 或 PNG。");
            using(var input=new MemoryStream(bytes,false))
            {
                var frame=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
                int w=frame.PixelWidth,h=frame.PixelHeight;
                if(w<640||h<320||w<h||w>8192||h>4608||(long)w*h>34000000L)throw new InvalidDataException("背景尺寸无效。");
            }
        }
        public static void Verify(byte[] bytes)
        {
            CheckImageHeader(bytes);
            // 在提交之前强制实际解码，防止服务返回截断或损坏的数据。
            var actual=Covers.Decode(bytes);
            if(actual.PixelWidth<640||actual.PixelHeight<320)throw new InvalidDataException("无法解码背景。");
        }
        public static ArtPack Fetch(IArtTransport transport,ArtPack previous,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string[] list=Parse(transport.Get(Endpoint,MaxJson,token));
            if(previous!=null && previous.Urls.SequenceEqual(list))return previous;
            var frames=new List<byte[]>();int remaining=MaxTotal;
            foreach(string url in list)
            {
                token.ThrowIfCancellationRequested();
                int hit=previous==null?-1:Array.IndexOf(previous.Urls,url);
                byte[] picture;
                if(hit>=0)picture=previous.Frames[hit];
                else
                {
                    picture=transport.Get(ImageUrl(url),Math.Min(MaxImage,remaining),token);
                    Verify(picture);
                }
                remaining-=picture.Length;
                if(remaining<0)throw new InvalidDataException("背景包过大。");
                frames.Add(picture);
            }
            token.ThrowIfCancellationRequested();
            return new ArtPack(list,frames.ToArray());
        }
    }
    public sealed class ArtPack
    {
        public readonly string[] Urls;
        public readonly byte[][] Frames;
        public int Count {get{return Urls.Length;}}
        internal ArtPack(string[] urls,byte[][] bytes){Urls=urls;Frames=bytes;}
    }
    public interface IArtTransport
    {
        byte[] Get(string url,int max,CancellationToken token);
    }
    public sealed class OfficialTransport:IArtTransport
    {
        public byte[] Get(string url,int max,CancellationToken token)
        {
            if(url!=ArtFeed.Endpoint)
            {
                string src=url.Split('?')[0];
                if(url!=ArtFeed.ImageUrl(src))throw new InvalidDataException("不接受该网络地址。");
            }
            token.ThrowIfCancellationRequested();
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.AllowAutoRedirect=false;
            request.UseDefaultCredentials=false;
            request.Credentials=null;
            request.CookieContainer=null;
            request.Method="GET";request.Timeout=18000;request.ReadWriteTimeout=12000;
            request.UserAgent="aha/"+UI.Version;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            using(token.Register(request.Abort))
            using(var response=(HttpWebResponse)request.GetResponse())
            {
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>max||max<1)
                    throw new InvalidDataException("服务器响应无效。");
                using(var stream=response.GetResponseStream())
                using(var buffer=new MemoryStream())
                {
                    var chunk=new byte[32768];
                    for(;;)
                    {
                        token.ThrowIfCancellationRequested();
                        int n=stream.Read(chunk,0,chunk.Length);if(n==0)break;
                        if(buffer.Length+n>max)throw new InvalidDataException("响应过大。");
                        buffer.Write(chunk,0,n);
                    }
                    if(response.ContentLength>=0&&response.ContentLength!=buffer.Length)throw new EndOfStreamException();
                    return buffer.ToArray();
                }
            }
        }
    }
    // 清单和图片始终一起替换。下载中途断网、关机或验证失败，均不会发布半套图片。
    public sealed class ArtStore
    {
        readonly string dir,cache,setting;
        public ArtStore(string folder)
        {
            if(String.IsNullOrEmpty(folder))return;
            dir=Path.Combine(folder,"Artwork");
            cache=Path.Combine(dir,"gallery.bin");setting=Path.Combine(dir,"auto.off");
        }
        public bool Automatic {get{return dir!=null&&!File.Exists(setting);}}
        public void SetAutomatic(bool enabled)
        {
            if(dir==null)return;
            if(enabled){if(File.Exists(setting))File.Delete(setting);}
            else {Directory.CreateDirectory(dir);File.WriteAllText(setting,"off");}
        }
        const int Signature=0x41484132;
        // 清单地址和图片内容一起校验，防止文件损坏后复用到错误的资源。
        static byte[] Hash(byte[] name,byte[] bytes)
        {
            using(var sha=SHA256.Create())
            {
                sha.TransformBlock(name,0,name.Length,null,0);
                sha.TransformBlock(bytes,0,bytes.Length,null,0);
                sha.TransformFinalBlock(new byte[0],0,0);return sha.Hash;
            }
        }
        public ArtPack Restore()
        {
            if(dir==null)return null;
            foreach(string path in new[]{cache,cache+".bak"})
            {
                try
                {
                    if(!File.Exists(path))continue;
                    using(var input=File.OpenRead(path))
                    using(var reader=new BinaryReader(input))
                    {
                        if(input.Length>ArtFeed.MaxTotal+30000||reader.ReadInt32()!=Signature)continue;
                        int remaining=ArtFeed.MaxTotal;
                        int count=reader.ReadByte();if(count<1||count>ArtFeed.MaxCount)continue;
                        var urls=new List<string>();var frames=new List<byte[]>();
                        for(int i=0;i<count;i++)
                        {
                            int length=reader.ReadUInt16();
                            if(length==0||length>2048)throw new InvalidDataException();
                            var name=reader.ReadBytes(length);
                            string src=new UTF8Encoding(false,true).GetString(name);
                            if(!ArtFeed.IsSource(src)||urls.Contains(src))throw new InvalidDataException();
                            int n=reader.ReadInt32();if(n<32||n>ArtFeed.MaxImage||n>remaining)throw new InvalidDataException();
                            remaining-=n;
                            var image=reader.ReadBytes(n);var digest=reader.ReadBytes(32);
                            if(image.Length!=n||!digest.SequenceEqual(Hash(name,image)))throw new InvalidDataException();
                            ArtFeed.CheckImageHeader(image);
                            urls.Add(src);frames.Add(image);
                        }
                        if(input.Position!=input.Length)continue;
                        return new ArtPack(urls.ToArray(),frames.ToArray());
                    }
                }
                catch(Exception){/* 可替换的缓存损坏时尝试上一份，最后回退内嵌图片。 */}
            }
            return null;
        }
        public void Save(ArtPack pack,CancellationToken token)
        {
            if(dir==null)return;
            Directory.CreateDirectory(dir);
            string tmp=cache+".new";
            try
            {
                using(var output=File.Open(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
                using(var writer=new BinaryWriter(output))
                {
                    writer.Write(Signature);writer.Write((byte)pack.Count);
                    for(int i=0;i<pack.Count;i++)
                    {
                        token.ThrowIfCancellationRequested();
                        byte[] name=Encoding.UTF8.GetBytes(pack.Urls[i]);
                        byte[] bytes=pack.Frames[i];
                        writer.Write((ushort)name.Length);writer.Write(name);writer.Write(bytes.Length);writer.Write(bytes);writer.Write(Hash(name,bytes));
                    }
                    writer.Flush();output.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                if(File.Exists(cache))File.Replace(tmp,cache,cache+".bak",true);
                else File.Move(tmp,cache);
            }
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
