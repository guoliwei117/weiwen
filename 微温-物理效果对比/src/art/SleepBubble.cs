using System;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        // A small pool of air on the face, in model space. It doesn't write to
        // the character bitmap or the interaction mask.
        static class Film
        {
            public static readonly Geometry Shell=Geometry.Parse(
                "M -1.43,0 C -1.07,-.055 -1.00,-.26 -.82,-.57 " +
                "C -.64,-.86 -.34,-1 0,-1 C .55,-1 1,-.55 1,0 " +
                "C 1,.55 .55,1 0,1 C -.34,1 -.64,.86 -.82,.57 " +
                "C -1,.26 -1.07,.055 -1.43,0 Z");
            public static readonly Geometry Shine=Geometry.Parse("M -.54,-.51 Q -.34,-.77 -.01,-.77");
            public static readonly Geometry Rim=Geometry.Parse("M .53,.67 Q .78,.52 .85,.19");
            public static readonly Pen White=Stroke(C("FFFEFD"),.145,.96);
            public static readonly Pen Warm=Stroke(C("FFF1D7"),.095,.83);
            public static readonly Brush Pearl=B("FFFFFF",.88);
            public static readonly RadialGradientBrush Air=new RadialGradientBrush
            {
                MappingMode=BrushMappingMode.Absolute,
                Center=new Point(),GradientOrigin=new Point(-.14,-.26),
                RadiusX=1.03,RadiusY=1.03
            };
            static Film()
            {
                Air.GradientStops.Add(new GradientStop(Fade(C("FFF8F7"),.41),0));
                Air.GradientStops.Add(new GradientStop(Fade(C("C9F1FF"),.49),.52));
                Air.GradientStops.Add(new GradientStop(Fade(C("99D5FA"),.76),.82));
                Air.GradientStops.Add(new GradientStop(Fade(C("EEF9FF"),.93),.97));
                Air.GradientStops.Add(new GradientStop(Fade(C("CCE7FF"),.78),1));
                Air.Freeze(); Shell.Freeze(); Shine.Freeze(); Rim.Freeze();
            }
        }

        // Project the point below the eyes using the very same rolled basis as
        // the face. A delay lets the chest begin to fall before the bubble fills.
        internal Point Nose
        {
            get
            {
                const double down=.205;
                var n=forward*Math.Sqrt(1-down*down)+vertical*down;
                return new Point(Rig.Head.X+Rig.Rx*(n.X+n.Y*Rig.Shear),Rig.Head.Y+Rig.Ry*n.Y);
            }
        }
        internal static double BubbleRadius(Pose p)
        {
            double air=.5-.5*Motion.Breath(p.Time-.24);
            return (3.05+air*(8.65+.6*Math.Sin(.94*p.Time)))*p.SleepBubble;
        }
        void DrawSleepBubble(DrawingContext d,Pose p)
        {
            double r=BubbleRadius(p);
            if(r<.35)return;
            double t=p.Time;
            double sway=.058*Math.Sin(t*2.82)+.056*Motion.Breath(t-.53);
            double angle=.57+Rig.Roll+sway;
            double squash=.043*Math.Sin(t*3.03)+.046*(Motion.Breath(t)-Motion.Breath(t-.39));
            double rx=r*(1+squash),ry=r*(1-squash);
            var at=Nose;
            double c=Math.Cos(angle),s=Math.Sin(angle);
            d.PushOpacity(Smooth(p.SleepBubble*1.8));
            d.PushTransform(new MatrixTransform(rx*c,rx*s,-ry*s,ry*c,at.X+1.43*rx*c,at.Y+1.43*rx*s));
            d.DrawGeometry(Film.Air,null,Film.Shell);
            d.DrawGeometry(null,Film.White,Film.Shine);
            d.DrawEllipse(Film.Pearl,null,new Point(.24,-.7),.077,.077);
            d.DrawGeometry(null,Film.Warm,Film.Rim);
            d.Pop();d.Pop();
        }
    }
}
