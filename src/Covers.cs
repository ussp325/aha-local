using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Aha
{
    // 内置主题运行时绘制。用户只需选择自己的图片，不需要准备素材目录。
    public sealed class Covers
    {
        public static readonly string[] Titles={"夜航","落日","潮汐","暮紫"};
        const int MaxBytes=20*1024*1024;
        readonly string file;
        public int Index {get;private set;}
        public BitmapSource Image {get;private set;}
        public string Warning {get;private set;}
        public string Title(int n){return n<0?"我的图片":Titles[n];}
        public Covers(string folder)
        {
            file=String.IsNullOrEmpty(folder)?null:Path.Combine(folder,"cover.dat");
            if(file!=null&&File.Exists(file))
            {
                try
                {
                    byte[] data=Read(file);
                    if(data.Length>1){Image=Decode(data);Index=-1;return;}
                    if(data[0]>=Titles.Length)throw new InvalidDataException();
                    Index=data[0];Image=Sky.Draw(Index,1920);return;
                }
                catch(Exception){Warning="无法读取已选背景，已恢复内置主题。";}
            }
            Index=0;Image=Sky.Draw(Index,1920);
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
        public void Choose(int n)
        {
            if(n<0||n>=Titles.Length)throw new ArgumentOutOfRangeException("n");
            var image=Sky.Draw(n,1920);
            Persist(new[]{(byte)n});Index=n;Image=image;
        }
        public void ChooseFile(string path)
        {
            var bytes=Read(path);var img=Decode(bytes);
            Persist(bytes);Index=-1;Image=img;
        }
    }
}
