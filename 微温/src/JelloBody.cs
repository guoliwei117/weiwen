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
        public V Grip=>Held?Display(x[Pin])+hitDelta:default(V);

        static int Hit(Rig rig,int limb,Point at)
        {
            if(limb<0)
            {
                var delta=at-rig.Head.XY;
                var q=rig.Dynamics.Local(new V(delta.X,delta.Y)).XY-new Point();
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
            down=new V(at.X,at.Y);origin=slide;
            PickUp();
            Move(at);
        }
        // Reserve the distance occupied by a hanging body before relocating
        // its landing spot. An inverted foot grip needs more room than a hand.
        public Vector Move(Point pointer,double spaceBelow=double.PositiveInfinity)
        {
            if(!Held)return default(Vector);
            travel=new V(pointer.X,pointer.Y)-down;
            bool head=Pin>=Rim||Pin==0;
            double slack=head?(travel.Y>0?27:7):Pin<14?53:38;
            restTravel=travel.Limit(slack);
            var shift=origin+travel-restTravel;
            double reach=GripLimb<0?44:GripLimb<2?96:144;
            slide=new V(Clamp(shift.X,-62,62),Clamp(shift.Y,-reach,0));
            Lift=Smooth(Math.Max(-slide.Y/36,Math.Abs(slide.X)/72));
            if(GripLimb>=0)
            {
                // Support the pet at the taskbar until the grip has enough
                // clearance for the head to swing underneath it.
                double room=GripLimb<2?110:118+((Pin-4)%5)*11;
                Lift*=Smooth((spaceBelow-room+48)/48);
            }
            Target=start+restTravel;
            return shift.XY-slide.XY;
        }
        public void Release()
        {
            if(!Held)return;
            LetGo();
            Pin=-1;elapsed=0;origin=slide;LandingStrength=Lift;
        }
        void Drop(double dt)
        {
            if(Held||!Active)return;
            double t=elapsed+dt;
            double fall=swinging?Fall(t):Smooth(t/.30);
            slide=new V(origin.X*(1-Smooth(t/.55)),origin.Y*(1-fall));
            Lift=LandingStrength*(1-Smooth(t/.34));
        }
    }
}
