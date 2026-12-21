using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void GazeChecks()
        {
            foreach(int rate in new[]{24,60,120})
            {
                var eyes=new Gaze();
                var p=Pose.At(0,.48,1);
                void Move(double x,double y,double seconds)
                {
                    for(int i=0;i<(int)Math.Round(rate*seconds);i++)
                    {
                        p.Time+=1.0/rate;
                        eyes.Update(ref p,new Point(x,y),new Point(),1,1.0/rate);
                        if(!(p.Eyes.Length<1.08&&p.Turn.Length<1.08))throw new Exception("Gaze outside face");
                    }
                }
                Move(800,0,.09);
                Check(p.Eyes.X>.4&&p.Eyes.X<.9&&p.Turn.X<.16,"Eyes lead head at "+rate+" Hz");
                Move(800,0,1);var first=p.Eyes;
                Move(800,0,4.7);double away=(p.Eyes-first).Length;
                Move(800,0,1.2);
                Check(away>.16&&(p.Eyes-first).Length<.02,"Idle glance returns to pointer");
                Move(-430,520,1);
                Check(p.Turn.X<-.4&&p.Turn.Y>.5&&p.Eyes.X<-.4&&p.Eyes.Y>.5,"Gaze follows the cursor outside the window");
                p.Thinking=1;Move(-430,520,.55);
                Check(p.Eyes.Y<-.7,"Thinking briefly raises gaze");
                Move(-430,520,1.2);Check(p.Eyes.Y>.5,"Gaze comes back after thinking");
                eyes.Update(ref p,null,new Point(),1,1.0/rate);
                Check(!eyes.InMotion&&p.Eyes.Length==0&&p.Tracking==0,"Sleep clears gaze");
            }
            var s=new Session();var art=new StageArt(s,new Preferences{Scale=1.65},new Point(500,526),new Rect(0,0,1000,660));
            var pointer=new Point(-650,224);
            art.Update(0,true,pointer);
            Check(art.LastPose.Tracking==0,"Sleeping stage ignores motion");
            s.Begin(Mode.Demo,0);art.Update(.035,false,pointer);
            Check(art.LastPose.Tracking<.1,"Wake starts without a gaze snap");
            for(int f=2;f<32;f++)art.Update(f/30.0,false,pointer);
            Check(art.LastPose.Eyes.X<-.85&&art.LastPose.Turn.X<-.85,"Stage tracks beyond the window at 1.65x");
        }
    }

    internal static partial class Render
    {
        public static void GazeSheet()
        {
            File.WriteAllBytes(@"build\gaze.png",Png(Paint(1000,210,1,d=>
            {
                d.DrawRectangle(B("252335"),null,new Rect(0,0,1000,210));
                Vector[] directions={new Vector(-500,0),new Vector(0,-500),new Vector(),new Vector(0,500),new Vector(500,0)};
                for(int i=0;i<5;i++)
                {
                    var p=Pose.At(1,.48,1);p.Look=.1;p.Lift=0;
                    var eye=new Gaze();
                    for(int n=0;n<60;n++)eye.Update(ref p,new Point()+directions[i],new Point(),1,1.0/60);
                    d.PushTransform(new TranslateTransform(i*200,12));d.PushTransform(new ScaleTransform(1.24,1.24));
                    new Thermal(240).Draw(d,p);d.Pop();d.Pop();
                }
            })));
        }
    }
}
