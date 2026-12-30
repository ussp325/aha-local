using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aha
{
    // 原图、统计浮层与标题栏分别绘制。竖向空间不足时优先保留角色面部和原来的图文比例。
    public sealed class CoverArt : FrameworkElement
    {
        readonly Covers covers;
        readonly bool compact;
        readonly Brush header,gradient,topLight,sideFade,topFade,leftFade;
        static readonly DrawingGroup horizon=Horizon();
        BitmapSource previous,atmosphere;
        public bool Preview;
        public double Deck=244;
        public CoverArt(Covers source,bool small)
        {
            covers=source;compact=small;IsHitTestVisible=false;ClipToBounds=true;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            header=Fade(false,new[]{0,.30,.50,.68,1},"#FF101624","#FF101624","#FA101624","#97101624","#27101624");
            gradient=Fade(true,new[]{0,.18,.42,.69,.89,1},"#00091020","#08091020","#61091020","#CC0A1121","#F50A1121","#FF091021");
            topLight=Fade(true,new[]{0,.46,1},"#45090D19","#10090D19","#00090D19");
            sideFade=Fade(false,new[]{0,.05,.95,1},"#00FFFFFF","#FFFFFFFF","#FFFFFFFF","#00FFFFFF");
            leftFade=Fade(false,new[]{0,.014,1},"#00FFFFFF","#FFFFFFFF","#FFFFFFFF");
            topFade=Fade(true,new[]{0,.072,1},"#00FFFFFF","#FFFFFFFF","#FFFFFFFF");
        }
        // 统计区下方的星轨只在启动时生成一次，随布局缩放，不参与原图预览。
        static DrawingGroup Horizon()
        {
            var sky=new DrawingGroup();
            using(var g=sky.Open())
            {
                var blue=Paint.Orb(.5,.5,.5,"#78304779","#331B3563","#00192C55");
                var violet=Paint.Orb(.5,.5,.5,"#5D48326A","#282C2654","#00182645");
                g.DrawEllipse(blue,null,new Point(215,163),640,195);
                g.DrawEllipse(violet,null,new Point(1024,175),518,181);
                var horizonLine=Fade(false,new[]{0,.16,.46,.56,.72,1},"#0098C1F6","#308CAFE8","#89ADC7F6","#FFECD497","#56DFAB80","#008CAADA");
                var mist=Fade(true,new[]{0,.48,1},"#303664AF","#153B529B","#02091B38");
                g.DrawGeometry(mist,new Pen(horizonLine,.86),Geometry.Parse("M-60,164 Q572,42 1340,161 V182 H-60 Z"));
                g.DrawGeometry(null,Paint.PenOf("#23587DB7",.9),Geometry.Parse("M-50,164 Q602,45 1360,196"));
                g.DrawGeometry(null,Paint.PenOf("#36F8BE88",.65),Geometry.Parse("M375,170 Q749,75 1330,134"));
                // 星光贴在弧线上，装饰集中在两组操作之间的留白处。
                g.DrawEllipse(Paint.Orb(.5,.5,.5,"#ABFFE4A8","#34FAB077","#00FEB572"),null,new Point(723,104),120,3);
                g.DrawEllipse(Paint.Orb(.5,.5,.5,"#A4F6C88D","#2FD09273","#00F8C77B"),null,new Point(723,104),27,27);
                g.DrawGeometry(Paint.B("#FFFFF3C6"),null,Geometry.Parse("M723,94 Q724,103 732,104 Q724,105 723,114 Q722,105 714,104 Q722,103 723,94Z"));
                g.DrawEllipse(Paint.B("#C2FED79C"),null,new Point(790,106),1.65,1.65);
                g.DrawEllipse(null,Paint.PenOf("#5BE1BD94",.7),new Point(790,106),4,4);
                var random=new Random(424);
                for(int i=0;i<108;i++)
                {
                    double x=random.NextDouble()*1280,y=random.NextDouble()*181-15;
                    if(y<100&&(x<515||x>820))continue;
                    double r=.3+random.NextDouble()*.7;
                    g.DrawEllipse(Paint.B(i%7==0?"#ADFFDFAD":i%4==0?"#98C1DAF6":"#55809FCE"),null,new Point(x,y),r,r);
                }
            }
            sky.Freeze();return sky;
        }
        // 超宽或偏高的窗口，用同张图的低分辨率配色过渡到边缘，不拉伸主画面。
        void Ambient(DrawingContext g,BitmapSource img,Rect box)
        {
            if(previous!=img)
            {
                double scale=Math.Min(1.0,22.0/Math.Max(img.PixelWidth,img.PixelHeight));
                var light=new TransformedBitmap(img,new ScaleTransform(Math.Max(1.0/img.PixelWidth,scale),Math.Max(1.0/img.PixelHeight,scale)));
                light.Freeze();atmosphere=light;previous=img;
            }
            g.DrawImage(atmosphere,box);
            g.DrawRectangle(Paint.B("#BF080F20"),null,box);
        }
        static Brush Fade(bool vertical,double[] offsets,params string[] colors)
        {
            var b=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=vertical?new Point(0,1):new Point(1,0)};
            for(int i=0;i<colors.Length;i++)b.GradientStops.Add(new GradientStop(Paint.ColorOf(colors[i]),offsets[i]));
            b.Freeze();return b;
        }
        protected override void OnRender(DrawingContext g)
        {
            var img=covers.Image;
            double w=ActualWidth,h=ActualHeight;if(w<1||h<1||img==null)return;
            var box=new Rect(0,0,w,h);
            int k=covers.ArtKind(covers.Index);
            double ratio=(double)img.PixelWidth/img.PixelHeight;
            if(Preview)
            {
                g.DrawRectangle(Paint.B("#05060B"),null,box);
                double view=Math.Min(h,w/ratio);
                g.DrawImage(img,new Rect((w-view*ratio)*.5,(h-view)*.5,view*ratio,view));return;
            }
            if(compact)
            {
                double height=Math.Max(h,w/ratio);
                double focal=k==0?.19:k==1?.26:k==2?.30:k==3?.24:.35;
                double y=Math.Min(0,Math.Max(h-height,h*.48-height*focal));
                g.DrawImage(img,new Rect((w-height*ratio)*.52,y,height*ratio,height));
                g.DrawRectangle(header,null,box);g.DrawRectangle(Paint.B("#36132035"),null,box);
                return;
            }
            g.DrawRectangle(Paint.B("#0A0D17"),null,box);
            double scene=Math.Max(200,h-Deck);
            double y0=k==0?49:43;
            double ih=Math.Min(w/ratio,(scene-y0)*(k==0?1.45:1.73));
            double iw=ih*ratio,x=(w-iw)*.5;
            if(k==0)x=Math.Max(w*.024,(w-iw)*.65);
            if(k<0&&ratio<1.2)
            {
                ih=h-48;iw=ih*ratio;x=(w-iw)*.5;
            }
            bool extra=ih<scene-58;
            if(extra)y0=58+(scene-58-ih)*.56;
            // 标题栏使用同张图的低分辨率底色，遮住原图的上边缘。
            if(x>1||extra)Ambient(g,img,box);
            else
            {
                g.PushClip(new RectangleGeometry(new Rect(0,0,w,59)));
                Ambient(g,img,box);g.Pop();
            }
            g.PushClip(new RectangleGeometry(new Rect(0,58,w,Math.Max(h-58,0))));
            var placement=new Rect(x,y0,iw,ih);
            if(extra)g.DrawRectangle(Paint.B("#81091223"),null,box);
            // 经典图左侧是纯黑星空，延伸同色背景，避免把标题的白色光斑重复到留白里。
            if(k==0&&x>1)
            {
                if(extra)g.PushOpacityMask(topFade);
                g.DrawRectangle(Paint.B("#0A0A0A"),null,new Rect(0,y0,x+iw*.07,ih));
                if(extra)g.Pop();
            }
            if(x>1)g.PushOpacityMask(x+iw>=w?leftFade:sideFade);
            if(extra)g.PushOpacityMask(topFade);
            g.DrawImage(img,placement);
            if(extra)g.Pop();
            if(x>1)g.Pop();
            double stop=Math.Min(y0+ih,Math.Min(h,scene+Deck*.68));
            double start=extra?stop-ih*.20:Math.Min(stop*.73,scene*.69);
            if(stop>start)g.DrawRectangle(gradient,null,new Rect(0,start,w,stop-start+.5));
            if(stop<h)g.DrawRectangle(Paint.B("#091021"),null,new Rect(0,stop-.2,w,h-stop+.5));
            g.DrawRectangle(topLight,null,new Rect(0,58,w,54));
            g.PushTransform(new MatrixTransform(w/1280,0,0,Deck/141,0,h-Deck));
            g.DrawDrawing(horizon);
            g.Pop();g.Pop();
        }
    }
}
