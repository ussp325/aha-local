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
        readonly Brush header,gradient,topLight,sideFade,topFade;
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
            topFade=Fade(true,new[]{0,.072,1},"#00FFFFFF","#FFFFFFFF","#FFFFFFFF");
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
            double w=ActualWidth,h=ActualHeight;if(w<1||h<1)return;
            var box=new Rect(0,0,w,h);
            if(img==null){g.DrawRectangle(Paint.B("#101624"),null,box);return;}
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
                double focal=.35;
                double y=Math.Min(0,Math.Max(h-height,h*.48-height*focal));
                g.DrawImage(img,new Rect((w-height*ratio)*.52,y,height*ratio,height));
                g.DrawRectangle(header,null,box);g.DrawRectangle(Paint.B("#36132035"),null,box);
                return;
            }
            g.DrawRectangle(Paint.B("#0A0D17"),null,box);
            double scene=Math.Max(200,h-Deck);
            double y0=43;
            double ih=Math.Min(w/ratio,(scene-y0)*1.73);
            double iw=ih*ratio,x=(w-iw)*.5;
            if(ratio<1.2)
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
            if(x>1)g.PushOpacityMask(sideFade);
            if(extra)g.PushOpacityMask(topFade);
            g.DrawImage(img,placement);
            if(extra)g.Pop();
            if(x>1)g.Pop();
            double stop=Math.Min(y0+ih,Math.Min(h,scene+Deck*.68));
            double start=extra?stop-ih*.20:Math.Min(stop*.73,scene*.69);
            if(stop>start)g.DrawRectangle(gradient,null,new Rect(0,start,w,stop-start+.5));
            if(stop<h)g.DrawRectangle(Paint.B("#091021"),null,new Rect(0,stop-.2,w,h-stop+.5));
            g.DrawRectangle(topLight,null,new Rect(0,58,w,54));
            g.Pop();
        }
    }
}
