using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class BuddyWindow
    {
        internal bool ExerciseCrown(double scale)
        {
            Config.Scale=scale;InitializeTestStage();
            var wa=SystemParameters.WorkArea;
            MoveAnchor(new Point(wa.Left+wa.Width*.5,wa.Top+wa.Height*.58));
            Art.Update(.1,true);
            var r=Art.Pet.Rig;
            grip=r.Head.XY-new Vector(0,.82*r.Ry);
            pressed=Art.At(Art.World(grip));
            if(pressed!=ActionId.Move)return false;
            Art.Dragging=true;originalAnchor=Anchor;
            origin=previous=new Point(Left,Top)+(Art.World(grip)-new Point());
            distance=0;shake.Begin(origin,Now);BeginContact();
            for(int i=1;i<=16;i++)
            {
                Track(origin+new Vector(0,26*scale*Smooth(i/12.0)));
                Art.Update(.1+i/60.0);
            }
            bool down=r.Dynamics.Crown&&!r.Dynamics.Lifted&&Anchor==originalAnchor
                &&r.Dynamics.Squeeze>.95&&r.Dynamics.Polar(0,-1)>1.25;
            for(int i=1;i<=16;i++)
            {
                Track(origin+new Vector(-3*i,26-4*i)*scale);
                Art.Update(.1+(16+i)/60.0);
            }
            bool up=r.Dynamics.Lifted&&r.Dynamics.Crown&&r.Dynamics.Offset.Y< -10;
            CancelGesture();
            return down&&up&&!r.Dynamics.Held;
        }
    }

    internal static partial class Checks
    {
        static void CrownChecks()
        {
            foreach(double awake in new[]{0.0,1.0})
            {
                var rig=new Rig();
                var p=Pose.At(.4,.5,awake);
                rig.Update(p,0);
                var start=rig.Head.XY-new Vector(0,rig.Ry*.8);
                rig.Grab(-1,start);
                double dent=0,rebound=0,minArea=1,maxArea=1;
                for(int f=0;f<144;f++)
                {
                    if(f<45)rig.Drag(start+new Vector(0,26*Smooth(f/24.0)));
                    if(f==45)rig.Release();
                    rig.Update(p,1/60.0);
                    double top=1/rig.Dynamics.Polar(0,-1);
                    minArea=Math.Min(minArea,rig.Dynamics.AreaRatio);
                    maxArea=Math.Max(maxArea,rig.Dynamics.AreaRatio);
                    if(f==44)dent=1/rig.Dynamics.Polar(1,0)-top;
                    if(f>45)rebound=Math.Max(rebound,top-1);
                }
                Report($"INFO  crown {awake}: dent {dent:P0}, rebound {rebound:P0}, pressure area {minArea:P0}..{maxArea:P0}");
                Check(dent>.25&&rebound>.02&&minArea>.72&&maxArea<1.27&&!rig.Moving&&rig.Dynamics.Polar(0,-1)==1,
                    "Pressure ring dents locally, recoils and recovers at awake="+awake);
            }
            var w=new BuddyWindow(true);
            try
            {
                foreach(double scale in Preferences.Sizes)
                    Check(w.ExerciseCrown(scale),"Crown press stays seated and transitions to lift at "+scale+"x");
            }
            finally{w.Close();}
        }
    }
    internal static partial class Render
    {
        internal static void CrownReview()
        {
            File.WriteAllBytes(@"build\crown.png",Png(Paint(1200,432,1,d=>
            {
                d.DrawRectangle(B("262338"),null,new Rect(0,0,1200,432));
                for(int row=0;row<2;row++)
                {
                    var m=new Thermal(256);var rig=m.Rig;
                    var p=Pose.At(.3,.52,row);
                    p.Look=0;p.Lift=0;
                    rig.Update(p,0);
                    var touch=rig.Head.XY-new Vector(0,rig.Ry*.82);
                    int c=0;
                    for(int f=0;f<140;f++)
                    {
                        if(f==1)rig.Grab(-1,touch);
                        if(f<45)rig.Drag(touch+new Vector(0,26*Smooth(f/24.0)));
                        if(f==45)rig.Release();
                        p.Time=.3+f/60.0;p.SleepBubble=(1-row)*(1-Smooth(f/8.0));
                        if(f==0||f==12||f==39||f==48||f==56||f==139)
                        {
                            var shot=Paint(160,172,1.6,v=>m.Draw(v,p,1/60.0));
                            d.DrawImage(shot,new Rect(c++*200,216*row,200,215));
                        }
                        else rig.Update(p,1/60.0);
                    }
                }
            })));
        }
    }
}
