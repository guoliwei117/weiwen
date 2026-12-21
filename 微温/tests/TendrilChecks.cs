using System;
using System.Linq;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void TendrilChecks()
        {
            // Exercise every A contact, including regrabs during recovery.
            foreach(int rate in new[]{24,60,120})
            {
                var r=new Rig();var p=Pose.At(.4,.48,1);p.Look=0;p.Lift=0;
                double max=0,min=1;
                for(int point=0;point<40;point++)
                {
                    r.Update(p,0);
                    var sim=r.Dynamics;
                    var at=sim.At(point).XY;
                    sim.Press(point,at);
                    for(int f=0;f<rate*2;f++)
                    {
                        double t=f/(double)rate;
                        if(f==rate)r.Release();
                        if(f<rate)r.Drag(at+new Vector(165*Math.Sin(t*10+point),107*Math.Cos(t*7))*Smooth(t/.23));
                        p.Time+=1.0/rate;r.Update(p,1.0/rate);
                        min=Math.Min(min,sim.AreaRatio);max=Math.Max(max,sim.AreaRatio);
                        if(!(r.Head.X> -60&&r.Head.X<230&&r.Head.Y> -45&&r.Head.Y<160&&
                            r.Limbs.All(b=>b.Points.All(v=>v.Length<400))))
                            throw new Exception($"Diverged at {rate} Hz, contact {point}, frame {f}");
                    }
                }
                for(int f=0;f<rate;f++)r.Update(p,1.0/rate);
                Report($"INFO  {rate}Hz 40 A contacts, area {min:F2}..{max:F2}");
                Check(!r.Moving&&min>.1&&max<3,"All 40 A contacts, fast reversals, regrabs and recovery at "+rate+" Hz");
            }
            var hanging=new Rig();
            var pose=Pose.At(1,.48,1);pose.Look=0;pose.Lift=0;
            hanging.Update(pose,0);var grip=hanging.Head.XY;
            hanging.Grab(-1,grip);
            var swing=new double[4];var rest=new double[4];
            for(int f=0;f<300;f++)
            {
                double x=48*Math.Sin(f*.17)*Smooth((f-38)/14.0)*Smooth((111-f)/18.0);
                hanging.Drag(grip+new Vector(x,-55*Smooth(f/16.0)));
                var previous=hanging.Limbs.Select(l=>l.Tip-l.Root).ToArray();
                hanging.Update(pose,1.0/60);
                for(int k=0;k<4;k++)
                {
                    var b=hanging.Limbs[k];
                    var v=(b.Tip-b.Root-previous[k]).Length;
                    if(f>=111&&f<145)swing[k]=Math.Max(swing[k],v);
                    if(f>=280)rest[k]=Math.Max(rest[k],v);
                }
            }
            for(int k=0;k<4;k++)
            {
                var b=hanging.Limbs[k];
                Report($"INFO  limb {k} drop {b.Tip.Y-b.Root.Y:F1}, coast {swing[k]:F3}, drift {rest[k]:F3}");
                Check(b.Tip.Y>b.Root.Y+20&&swing[k]>.1&&rest[k]<.05,"Free limb "+k+" swings after stopping, then settles below its root");
                var tail=b.Tip-b.Points[Tendril.Last-1];
                Check(tail.Y>6&&tail.X*b.Sign>=-.15&&Math.Abs(Math.Atan2(tail.X,tail.Y))<8*Math.PI/180,
                    "Suspended tip "+k+" settles near vertical without hooking inward");
            }
        }
    }
}
