using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Suspension
    {
        internal V BalancePoint()
        {
            V sum=default(V);
            double total=0;
            for(int i=0;i<Count;i++)
            {
                double m=1/InverseMass(i);
                total+=m;sum+=Display(x[i])*m;
            }
            return sum/total;
        }
    }

    internal static partial class Checks
    {
        static void GravityChecks()
        {
            foreach(int rate in new[]{24,60,120})
            foreach(int limb in new[]{0,1,2,3})
            {
                double error=0,maxStep=0,rest=0,tilt=0,sway=0,below=200,free=200;
                int side=limb%2==0?-1:1;
                for(int segment=1;segment<=4;segment++)
                {
                    var p=Pose.At(.53,.46,1);p.Look=0;p.Lift=0;
                    var rig=new Rig();rig.Update(p,0);
                    var dynamics=rig.Dynamics;
                    Point grip=rig.Limbs[limb].Points[segment].XY;
                    rig.Grab(limb,grip);
                    var previous=rig.Head.XY;
                    Vector shift=default(Vector);
                    double settled=0;
                    for(int f=1;f<=rate*7;f++)
                    {
                        double t=f/(double)rate;
                        if(f<=rate*5)
                        {
                            double swing=Smooth((t-3)/.19)-Smooth((t-3.19)/.23);
                            Vector move=new Vector(side*55*swing,-143*Smooth(t/.62));
                            shift=dynamics.Move(grip+move);
                        }
                        else if(f==rate*5+1)rig.Release();
                        rig.Update(p,1.0/rate);
                        Point head=rig.Head.XY+shift+(dynamics.Offset.XY-new Point());
                        maxStep=Math.Max(maxStep,(head-previous).Length);
                        previous=head;
                        if(f==rate*3)
                        {
                            var balance=dynamics.BalancePoint()-dynamics.Grip;
                            below=Math.Min(below,balance.Y);
                            error=Math.Max(error,Math.Abs(balance.X));
                            settled=dynamics.Angle;
                            if(segment==4)tilt=settled*180/Math.PI;
                            for(int j=0;j<4;j++)if(j!=limb)
                                free=Math.Min(free,rig.Limbs[j].Tip.Y-rig.Limbs[j].Root.Y);
                        }
                        if(t>=3.42 && t<=3.99)sway=Math.Max(sway,Math.Abs(dynamics.Angle-settled));
                        if(t>=4.85 && t<=5)rest=Math.Max(rest,Math.Abs(dynamics.Angle-settled));
                    }
                    if(dynamics.Active || dynamics.Angle!=0 || dynamics.Offset.Length>.01)throw new Exception("Did not return to seat");
                }
                Report($"INFO  {rate}Hz limb {limb}: tilt {tilt:F1}, COM offset {error:F2}, below grip {below:F2}, free drop {free:F2}, post-stop {sway:F3}, settled {rest:F3}, max head step {maxStep:F2}");
                Check(error<.5 && below>10 && -tilt*side>(limb<2?65:140),"Mass settles under the grip for limb "+limb+" at "+rate+" Hz");
                Check(sway>.06 && rest<.10 && free>0 && maxStep*rate<1200,"Pendulum coasts, all free tips drop, movement decays without a jump");
            }
        }
    }
}
