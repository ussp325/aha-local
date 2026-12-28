using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// 用项目自己的星轨字形生成窗口和托盘图标。所有尺寸均从几何路径绘制。
class MakeIcon
{
    static GraphicsPath Star(float x,float y,float r)
    {
        var path=new GraphicsPath();float k=.18f*r;
        path.AddBezier(x,y-r,x+k,y-k,x+k,y-k,x+r,y);
        path.AddBezier(x+r,y,x+k,y+k,x+k,y+k,x,y+r);
        path.AddBezier(x,y+r,x-k,y+k,x-k,y+k,x-r,y);
        path.AddBezier(x-r,y,x-k,y-k,x-k,y-k,x,y-r);path.CloseFigure();return path;
    }
    static void Paint(Graphics g,int size)
    {
        bool tiny=size<=32;
        using(var body=new GraphicsPath())
        using(var sky=new LinearGradientBrush(new Rectangle(-128,-128,256,256),
            Color.FromArgb(52,86,154),Color.FromArgb(6,12,37),64))
        using(var gold=new SolidBrush(Color.FromArgb(255,217,144)))
        {
            body.AddArc(-124,-124,116,116,180,90);body.AddArc(8,-124,116,116,270,90);
            body.AddArc(8,8,116,116,0,90);body.AddArc(-124,8,116,116,90,90);body.CloseFigure();
            g.FillPath(sky,body);
            using(var outline=new Pen(Color.FromArgb(170,159,193,245),3))g.DrawPath(outline,body);
            using(var orbit=new Pen(gold,tiny?13:7))
            {
                var prior=g.Save();g.RotateTransform(-29);g.DrawEllipse(orbit,-104,-35,208,70);g.Restore(prior);
            }
            using(var star=Star(-5,3,tiny?93:87))g.FillPath(Brushes.White,star);
            using(var star=Star(58,-62,tiny?29:25))g.FillPath(gold,star);
        }
    }
    // 用预乘透明度做面积采样，避免托盘深浅背景出现不透明的锯齿白边。
    static byte[] Frame(int size)
    {
        int scale=size<=32?16:size<=128?8:4, n=size*scale;
        using(var big=new Bitmap(n,n,PixelFormat.Format32bppPArgb))
        using(var bmp=new Bitmap(size,size,PixelFormat.Format32bppArgb))
        using(var data=new MemoryStream())
        {
            using(var g=Graphics.FromImage(big))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.TranslateTransform(n*.5f,n*.5f);g.ScaleTransform(n/256f,n/256f);
                Paint(g,size);
            }
            var d=big.LockBits(new Rectangle(0,0,n,n),ImageLockMode.ReadOnly,big.PixelFormat);
            byte[] raw=new byte[d.Stride*n];Marshal.Copy(d.Scan0,raw,0,raw.Length);big.UnlockBits(d);
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                int r=0,g=0,b=0,a=0;
                for(int j=0;j<scale;j++)for(int i=0;i<scale;i++)
                {
                    int offset=4*((y*scale+j)*n+x*scale+i);
                    b+=raw[offset];g+=raw[offset+1];r+=raw[offset+2];a+=raw[offset+3];
                }
                if(a>0)bmp.SetPixel(x,y,Color.FromArgb((a+scale*scale/2)/(scale*scale),
                    Math.Min(255,(r*255+a/2)/a),Math.Min(255,(g*255+a/2)/a),Math.Min(255,(b*255+a/2)/a)));
            }
            WriteDib(data,bmp);
            return data.ToArray();
        }
    }
    // .NET Framework 的 Icon.ToBitmap 在处理内嵌 PNG 时可能按 DIB 解析。
    // 用 32 位 BGRA 位图并附加 AND 掩码，兼容原生图标、托盘和 WPF 解码。
    static void WriteDib(Stream stream,Bitmap bitmap)
    {
        int size=bitmap.Width, row=((size+31)/32)*4;
        byte[] mask=new byte[row*size];
        var w=new BinaryWriter(stream);
        w.Write(40);w.Write(size);w.Write(size*2);w.Write((ushort)1);w.Write((ushort)32);
        w.Write(0);w.Write(size*size*4);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            Color p=bitmap.GetPixel(x,size-1-y);
            w.Write(p.ToArgb());
            if(p.A==0)mask[row*y+x/8]|=(byte)(128>>(x%8));
        }
        w.Write(mask);w.Flush();
    }
    public static void Main(string[] args)
    {
        int[] sizes={16,20,24,28,32,40,48,64,80,96,128,256};
        var data=new List<byte[]>();foreach(int size in sizes)data.Add(Frame(size));
        using(var bw=new BinaryWriter(File.Create(args[0])))
        {
            bw.Write((short)0);bw.Write((short)1);bw.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                bw.Write((byte)sizes[i]);bw.Write((byte)sizes[i]);bw.Write((short)0);
                bw.Write((short)1);bw.Write((short)32);bw.Write(data[i].Length);bw.Write(offset);offset+=data[i].Length;
            }
            foreach(var bytes in data)bw.Write(bytes);
        }
    }
}
