using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    // Input and release timeline from the A preview's Stage and Player.
    // All distances are in model space, independent of DPI and window scale.
    internal sealed partial class Suspension
    {
        V origin,down;
        public bool Held=>Pin>=0;
        public bool Lifted=>Held&&Lift>0;
        public bool Crown=>Pin>=Rim;
        public int GripLimb=>Pin>=4&&Pin<Rim?(Pin-4)/5:-1;
        public double Squeeze=>Crown?Smooth((Target.Y-start.Y-14)/12):0;
        public V Grip=>Held?x[Pin]+(down-start):default(V);

        static int Hit(Rig rig,int limb,Point at)
        {
            if(limb<0)
            {
                var q=at-rig.Head.XY;
                if(q.Y>rig.Ry*.97)return 2;
                if(q.LengthSquared<22*22)return 0;
                return Rim+(((int)Math.Round(8*Math.Atan2(q.Y,q.X)/Math.PI)+16)%16);
            }
            int best=0;double nearest=double.PositiveInfinity;
            for(int i=0;i<Tendril.Count;i++)
            {
                double d=(at-rig.Limbs[limb].Points[i].XY).LengthSquared;
                if(d<nearest){nearest=d;best=i;}
            }
            return 4+Tendril.Count*limb+best;
        }
        public void Begin(Rig rig,int limb,Point at)
        {
            if(limb< -1||limb>=4)return;
            if(!ready){Rest(rig);Array.Copy(g,x,Count);ready=true;}
            Press(Hit(rig,limb,at),at);
        }
        internal void Press(int index,Point at)
        {
            Pin=index;heldPos=start=Target=x[index];Active=true;elapsed=0;
            down=new V(at.X,at.Y);origin=Offset;
            Move(at);
        }
        // Only travel past the preview's stage limits moves the desktop window.
        // Such travel must not inject an additional impulse into the body.
        public Vector Move(Point pointer)
        {
            if(!Held)return default(Vector);
            var travel=new V(pointer.X,pointer.Y)-down;
            bool head=Pin>=Rim||Pin==0;
            double slack=head?(travel.Y>0?27:7):Pin<14?53:38;
            var rest=travel.Limit(slack);
            var shift=origin+travel-rest;
            Offset=new V(Clamp(shift.X,-62,62),Clamp(shift.Y,-44,0));
            Lift=Smooth(Math.Max(-Offset.Y/36,Math.Abs(Offset.X)/72));
            Target=start+rest;
            return shift.XY-Offset.XY;
        }
        public void Release()
        {
            if(!Held)return;
            Pin=-1;elapsed=0;origin=Offset;LandingStrength=Lift;
        }
        void Drop(double dt)
        {
            if(Held||!Active)return;
            double t=elapsed+dt;
            Offset=new V(origin.X*(1-Smooth(t/.55)),origin.Y*(1-Smooth(Sat(t/.30))));
            Lift=LandingStrength*(1-Smooth(t/.34));
        }
    }
}
