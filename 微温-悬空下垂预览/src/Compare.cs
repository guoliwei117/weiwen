using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;
namespace WeiWen
{
    internal static class Compare
    {
        public static RenderTargetBitmap Paint(Action<DrawingContext> draw)
        {
            var view=new DrawingVisual();
            using(var d=view.RenderOpen())draw(d);
            var frame=new RenderTargetBitmap(Trial.W,Trial.H,96,96,PixelFormats.Pbgra32);
            frame.Render(view);frame.Freeze();
            return frame;
        }
        static readonly Brush bg=Background();
        static Brush Background()
        {
            var b=new LinearGradientBrush(C("181A2C"),C("252238"),72);b.Freeze();return b;
        }
        static readonly Color light=C("FFF1E6"),warm=C("FFC79E"),cool=C("BEC4EE");
        public static void Draw(Trial s,DrawingContext d)
        {
            d.DrawRectangle(bg,null,new Rect(0,0,Trial.W,Trial.H));
            double up=s.Pets[0].Rig.Dynamics.Airborne;
            for(int i=0;i<2;i++)
            {
                double cx=320+640*i;
                var pet=s.Pets[i];
                d.PushClip(new RectangleGeometry(new Rect(i*640,0,640,605)));
                d.DrawEllipse(Puff(C("7965BB"),.225),null,new Point(cx,315),358,353);
                d.DrawEllipse(Puff(C("F498A0"),.11),null,new Point(cx,560),280,71);
                Line(d,Stroke(C("E6CDEE"),1,.092),cx-220,560.5,cx+220,560.5);
                if(up>.001)
                    d.DrawEllipse(Puff(C("0D0C20"),up*.65),null,new Point(cx+s.Offset.X*1.22,560),114,12);
                var pos=s.ToCanvas(i,new Point());
                d.PushTransform(new TranslateTransform(pos.X,pos.Y));
                d.PushTransform(new ScaleTransform(Trial.Zoom,Trial.Zoom));
                pet.Composite(d,s.Poses[i]);d.Pop();d.Pop();
                d.Pop();
                Center(d,i==0?"原版 A":"自然下垂",cx,46,25,i==0?cool:warm,true);
            }
            Line(d,Stroke(cool,1,.18),640.5,38,640.5,580);
            if(s.Manual)
            {
                Center(d,s.Down?"松手后，两边会一起坐回去":"在任意一侧拖动微温，两边会同步响应",640,654,22,light,true);
                return;
            }
            double[] times={0,Trial.Up,1.55,Trial.Swing,Trial.Stop,Trial.Release,Trial.Seconds};
            const double left=104,width=1072,y=632;
            Line(d,Stroke(cool,2,.19),left,y,left+width,y);
            for(int i=0;i<6;i++)
            {
                double x=left+width*i/6;
                double f=Sat((s.Time-times[i])/(times[i+1]-times[i]));
                if(f>0)Line(d,Stroke(warm,2,i==s.Part?1:.56),x,y,x+width/6*f,y);
                if(s.Part==i)Spot(d,warm,x+width/6*f,y,5);
                if(i>0)Spot(d,C("252239"),x,y,2.6);
                Center(d,Trial.Phases[i],x+width/12,y+36,20,i==s.Part?light:C("AAA9C7"),i==s.Part);
            }
        }
    }
}
