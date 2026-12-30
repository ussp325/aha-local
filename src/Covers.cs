using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Aha
{
    // 持久化的是用户选择的来源或次序。跟随新图时不覆盖经典原图、往期收藏或个人图片。
    public sealed class Covers
    {
        public static readonly string[] Titles={"经典 · 星穹列车","4.8 · 来自胶卷的旅客","艾莲 · 深海勿扰","耀嘉音 · 芳华绝耀","4.2 · 星穹铁道","雪原远望","开拓者"};
        static readonly string[] Names={"classic.png","film.jpg","ellen.jpg","astra.jpg","voyage.jpg","snow.jpg","trailblazer.jpg"};
        const int MaxBytes=20*1024*1024;
        readonly string file;
        public bool Cycling {get;private set;}
        public int Index {get;private set;}
        public BitmapSource Image {get;private set;}
        public string Warning {get;private set;}
        int preferred;
        public ArtPack Pack{get;private set;}
        public int Available {get{return Pack==null?3:Pack.Count;}}
        public int DynamicIndex(int slot){return slot<3?slot+1:slot+4;}
        public static int Slot(int key){return key>=1&&key<=3?key-1:key>=7?key-4:-1;}
        public static bool Follows(int key){return Slot(key)>=0;}
        public static int ArtId(string url)
        {
            // 只有匹配已知图源才显示专有名称，后续活动按清单顺序命名，不带上期文字。
            if(url.Contains("/bcf0691ba8052d7f74c2baab0082ed22_"))return 1;
            if(url.Contains("/5c2f5d90d3e747e7fd727f3d037fcdf2_"))return 2;
            if(url.Contains("/e6fdfe181e57d447fa790caf8a92c4d1_"))return 3;
            return -1;
        }
        public int ArtKind(int key)
        {
            int n=Slot(key);
            if(n<0||Pack==null)return key;
            return n<Pack.Count?ArtId(Pack.Urls[n]):-1;
        }
        public string Title(int key)
        {
            if(key<0)return "我的图片";
            int known=ArtKind(key);
            if(known>=0&&known<Titles.Length)return Titles[known];
            return Slot(key)==0?"本期主视觉":"本期插画 "+Slot(key).ToString("00",Clock.Inv);
        }
        public BitmapSource At(int key,int width)
        {
            int n=Slot(key);
            if(n<0||Pack==null)return BuiltIn(key,width);
            if(width==0)return Decode(Pack.Frames[n]);
            using(var input=new MemoryStream(Pack.Frames[n],false))return Load(input,width);
        }
        public Covers(string folder,ArtPack initial=null)
        {
            Pack=initial;
            file=String.IsNullOrEmpty(folder)?null:Path.Combine(folder,"cover.dat");
            if(file!=null&&File.Exists(file))
            {
                try
                {
                    byte[] data=Read(file);
                    if(data.Length>1){Image=Decode(data);preferred=Index=-1;return;}
                    int id=data[0];
                    if(id>=31&&id<=30+ArtFeed.MaxCount)
                    {
                        // 轮换仅在启动时推进。更新同一批图不会再切走。
                        int slot=(id-30)%Available;
                        preferred=Index=DynamicIndex(slot);
                        Image=At(Index,0);Cycling=true;
                        try{Persist(new[]{(byte)(31+slot)});}catch(Exception){Warning="这次无法保存轮换进度。";}
                    }
                    else
                    {
                        preferred=id==0?0:id==1||id==2?id+4:id-10;
                        if(preferred<0||preferred>DynamicIndex(ArtFeed.MaxCount-1))throw new InvalidDataException();
                        Index=Slot(preferred)>=Available?1:preferred;
                        Image=At(Index,0);
                    }
                    return;
                }
                catch(Exception){Warning="背景设置无法读取，已使用经典图。";}
            }
            preferred=Index=0;Cycling=false;Image=BuiltIn(0,0);
        }
        public void Adopt(ArtPack fresh)
        {
            if(ReferenceEquals(fresh,Pack))return;
            if(!Follows(preferred)){Pack=fresh;return;}
            var old=Pack;Pack=fresh;
            int key=Slot(preferred)>=Available?1:preferred;
            try{var image=At(key,0);Index=key;Image=image;}
            catch{Pack=old;throw;}
        }
        static byte[] Read(string path)
        {
            using(var stream=File.OpenRead(path))
            {
                if(stream.Length<1||stream.Length>MaxBytes)throw new IOException("请选一张不超过 20 MiB 的 JPG 或 PNG 图片。");
                var bytes=new byte[(int)stream.Length];
                for(int offset=0;offset<bytes.Length;)
                {
                    int n=stream.Read(bytes,offset,bytes.Length-offset);
                    if(n<=0)throw new IOException("图片读取中断，请重试。");
                    offset+=n;
                }
                return bytes;
            }
        }
        static BitmapSource Load(Stream source,int width)
        {
            var bmp=new BitmapImage();
            bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
            bmp.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            if(width>0)bmp.DecodePixelWidth=width;
            bmp.StreamSource=source;bmp.EndInit();bmp.Freeze();return bmp;
        }
        public static BitmapSource BuiltIn(int i,int width){using(var s=UI.Resource(Names[i]))return Load(s,width);}
        public static BitmapSource Decode(byte[] data)
        {
            if(data==null||data.Length<12||data.Length>MaxBytes||
               !((data[0]==0xFF && data[1]==0xD8 && data[2]==0xFF) ||
               (data[0]==0x89 && data[1]==0x50 && data[2]==0x4E && data[3]==0x47)))
                throw new InvalidDataException("请选择 20 MiB 以内的 JPG 或 PNG 图片。");
            int width;
            using(var s=new MemoryStream(data,false))
            {
                var frame=BitmapDecoder.Create(s,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
                int w=frame.PixelWidth,h=frame.PixelHeight;
                if(w<1||h<1||w>16384||h>16384||(long)w*h>64000000L)
                    throw new InvalidDataException("图片尺寸过大，请选一张分辨率较低的横向图片。");
                width=Math.Max(1,(int)Math.Round(w*Math.Min(1.0,3200.0/Math.Max(w,h))));
            }
            using(var s=new MemoryStream(data,false))return Load(s,width);
        }
        void Persist(byte[] bytes)
        {
            if(file==null)return;
            string temp=file+".tmp";
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(file))File.Replace(temp,file,null,true);else File.Move(temp,file);
        }
        public void Choose(int i)
        {
            if(i<0||Slot(i)>=Available)throw new ArgumentOutOfRangeException("i");
            BitmapSource img=At(i,0);
            Persist(new[]{(byte)(10+i)});preferred=Index=i;Image=img;Cycling=false;
        }
        public void Cycle()
        {
            int next=(Slot(Index)+1)%Available;
            int key=DynamicIndex(next);
            var img=At(key,0);
            Persist(new[]{(byte)(31+next)});preferred=Index=key;Image=img;Cycling=true;
        }
        public void ChooseFile(string path)
        {
            var bytes=Read(path);var img=Decode(bytes);
            Persist(bytes);preferred=Index=-1;Image=img;Cycling=false;
        }
    }

}
