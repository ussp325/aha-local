using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// 风车的四片折纸和双箭头。图形均由路径构成，原始坐标系以徽章中心为原点。
// ICO 的每个尺寸单独绘制，小尺寸去掉细高光，加宽折纸并增大图案。
class MakeIcon
{
    static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xFF000000)|rgb); }
    static PointF To(PointF a,PointF b,float r)
    {
        double d=Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
        float t=(float)Math.Min(.43,r/d);
        return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
    }
    static GraphicsPath Round(float r, params float[] coords)
    {
        var path=new GraphicsPath();
        int count=coords.Length/2;
        var v=new PointF[count];
        for(int i=0;i<count;i++)v[i]=new PointF(coords[i*2],coords[i*2+1]);
        for(int i=0;i<count;i++)
        {
            var corner=v[i];
            var before=To(corner,v[(i+count-1)%count],r);
            var after=To(corner,v[(i+1)%count],r);
            path.AddBezier(before,corner,corner,after);
        }
        path.CloseFigure();return path;
    }
    static LinearGradientBrush Fade(int top,int bottom,float y1,float y2)
    {
        return new LinearGradientBrush(new PointF(0,y1),new PointF(0,y2),C(top),C(bottom));
    }
    static void Disc(Graphics g,Brush brush,float r)
    {
        g.FillEllipse(brush,-r,-r,2*r,2*r);
    }
    static void Paint(Graphics g,int size)
    {
        bool tiny=size<=24, fine=size>=48;
        float span=tiny?72:63;
        float tip=tiny?116:118;
        int[] light={0x4F9AFF,0xFF5142,0xFFDB55,0x67E89B};
        int[] dark ={0x183EB4,0xB40B2C,0xF9830A,0x128963};
        g.RotateTransform(-10.5f);
        using(var vane=Round(tiny?6:8,0,-tip,span,-58,span-20,1,0,0))
        using(var rim=new Pen(C(0x291E2B),tiny?18:17){LineJoin=LineJoin.Round})
        using(var trim=new Pen(C(0xFFFDF4),tiny?14:11){LineJoin=LineJoin.Round})
        {
            for(int i=0;i<4;i++)
            {
                g.DrawPath(rim,vane);
                g.DrawPath(trim,vane);
                using(var pigment=Fade(light[i],dark[i],-tip-2,-14))
                {
                    pigment.WrapMode=WrapMode.TileFlipY;
                    g.FillPath(pigment,vane);
                }
                if(!tiny)
                {
                    var state=g.Save();
                    g.SetClip(vane);
                    using(var fold=new SolidBrush(Color.FromArgb(46,255,255,246)))
                        g.FillPolygon(fold,new PointF[]{new PointF(-3,-121),new PointF(span+1,-59),new PointF(0,-85)});
                    using(var fold=new SolidBrush(Color.FromArgb(43,51,13,40)))
                        g.FillPolygon(fold,new PointF[]{new PointF(span+1,-62),new PointF(21,-13),new PointF(55,0)});
                    if(fine)
                    {
                        using(var pen=new Pen(Color.FromArgb(80,255,255,253),3))
                            g.DrawLine(pen,1,-115,1,-68);
                        using(var pen=new Pen(Color.FromArgb(45,55,12,32),3))
                            g.DrawPath(pen,vane);
                    }
                    g.Restore(state);
                }
                g.RotateTransform(90);
            }
        }
        float radius=tiny?55:size<40?50:46;
        using(var shade=new SolidBrush(Color.FromArgb(91,47,9,20)))
        {
            g.FillEllipse(shade,-radius,-radius+4,2*radius,2*radius);
        }
        using(var edge=new SolidBrush(C(0x762323)))Disc(g,edge,radius+1);
        using(var gold=Fade(0xFFF3B8,0xFFAD41,-radius-1,radius+1))Disc(g,gold,radius-1);
        using(var red=Fade(tiny?0xE52B23:0xEF4334,0x9E0C23,-radius+4,radius-3))Disc(g,red,radius-(tiny?8:7));
        if(fine)
        {
            using(var line=new Pen(Color.FromArgb(158,255,236,163),1.5f))
                g.DrawEllipse(line,-radius+3,-radius+3,2*radius-6,2*radius-6);
            using(var line=new Pen(Color.FromArgb(100,255,138,90),2.1f))
                g.DrawArc(line,-radius+10,-radius+10,2*radius-20,2*radius-20,205,107);
        }
        float glyph=tiny?1.22f:size<40?1.08f:1;
        g.ScaleTransform(glyph,glyph);
        using(var first=Round(5,-25,-21,-1,0,-25,21))
        using(var second=Round(5,2,-23,29,0,2,23))
        using(var cream=Fade(0xFFFFE8,0xFFD564,-24,24))
        {
            if(fine)
            {
                using(var pen=new Pen(C(0xA92B1C),3))
                {g.DrawPath(pen,first);g.DrawPath(pen,second);}
            }
            g.FillPath(cream,first);g.FillPath(cream,second);
        }
    }
    // 用预乘透明度做面积采样，避免托盘深浅背景出现不透明的锯齿白边。
    static byte[] Frame(int size,bool png)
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
            if(png)bmp.Save(data,ImageFormat.Png);
            else WriteDib(data,bmp);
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
        var data=new List<byte[]>();foreach(int size in sizes)data.Add(Frame(size,false));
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
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(args[0]),"aha-icon.png"),Frame(512,true));
    }
}
