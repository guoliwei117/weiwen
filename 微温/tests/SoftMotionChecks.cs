using System;
using System.Linq;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class BuddyWindow
    {
        // Drive the production drag path without capturing the system mouse,
        // reading a window, waking the pet or opening a real desktop window.
        internal bool ExercisePull(int limb,double scale)
        {
            Config.Scale=scale;
            InitializeTestStage();
            var wa=SystemParameters.WorkArea;
            MoveAnchor(new Point(wa.Left+wa.Width*.5,wa.Top+wa.Height*.58));
            Art.Update(.1,true);
            var rig=Art.Pet.Rig;
            pressed=limb<0?ActionId.Move:ActionId.ArmL+limb;
            grip=limb<0?rig.Head.XY:rig.Limbs[limb].Middle.XY;
            originalAnchor=Anchor;
            origin=previous=new Point(Left,Top)+(Art.World(grip)-new Point());
            distance=0;
            shake.Begin(origin,Now);Art.Dragging=true;
            BeginContact();
            var direction=new Vector(limb%2==0?-.8:.8,-.6);
            for(int f=1;f<=60;f++)
            {
                var cursor=origin+direction*(scale*2*f);
                Track(cursor);
                Art.Update(.1+f/60.0);
                var contact=new Point(Left,Top)+(Art.World(rig.Dynamics.Grip.XY)-new Point());
                if(rig.Dynamics.Held&&(contact-cursor).Length>1.8)throw new Exception($"Contact moved on limb {limb}, frame {f}, {contact} versus {cursor}");
                if(limb>=0&&f<12&&rig.Dynamics.Lifted)throw new Exception($"Early lift on {limb}, frame {f}");
            }
            bool lifted=rig.Dynamics.Lifted&&rig.Dynamics.Airborne>.65;
            if(!lifted)throw new Exception($"Lift on {limb} only reached {rig.Dynamics.Airborne}");
            if(limb>=0)
            {
                for(int f=0;f<180;f++)rig.Update(Art.LastPose,1.0/60);
                Art.Update(4.12);
                var material=rig.Limbs[limb].Middle.XY;
                var contact=new Point(Left,Top)+(Art.World(material)-new Point());
                var balance=rig.Dynamics.BalancePoint()-rig.Dynamics.Grip;
                if((contact-origin-direction*(scale*120)).Length>1.8 || Math.Abs(balance.X)>2 || balance.Y<12)
                    throw new Exception($"Unbalanced or detached contact after settling: {limb}, {scale}, {balance.X}, {balance.Y}");
                if(limb>=2 && rig.Head.Y<=rig.Pelvis.Y)throw new Exception("Foot must invert the sleeping pet");
            }
            CancelGesture();
            return lifted&&!rig.Dynamics.Held;
        }
    }

    internal static partial class Checks
    {
        static void SoftMotionChecks()
        {
            // A preserves area by pressure, not by reciprocal ellipsoid radii.
            // The point the preview picked must stay in contact on the way up.
            foreach(double awake in new[]{0.0,1.0})
            {
                double slip=0,min=1,max=1,recoil=0;
                for(int k=-1;k<4;k++)
                {
                    var r=new Rig();var p=Pose.At(2,.43,awake);r.Update(p,0);
                    var grip=k<0?r.Head.XY+new Vector(12,-13):V.Blend(r.Limbs[k].Middle,r.Limbs[k].Points[3],.54).XY;
                    r.Grab(k,grip);
                    for(int f=0;f<180;f++)
                    {
                        if(f==78)r.Release();
                        var travel=new Vector(28*Math.Sin(f*.13),-86)*Smooth(f/23.0);
                        if(f<78)r.Drag(grip+travel);
                        r.Update(p,1/60.0);
                        var s=r.Dynamics;
                        if(s.Held)slip=Math.Max(slip,(s.At(s.Pin).XY-s.Target.XY).Length);
                        if(f>=78)recoil=Math.Max(recoil,s.Landing);
                        min=Math.Min(min,s.AreaRatio);max=Math.Max(max,s.AreaRatio);
                    }
                    Check(!r.Moving&&r.Dynamics.Offset.Length==0,"Release returns to rest, grip "+k+", awake "+awake);
                }
                Report($"INFO  pin error {slip:F4}, pressure area {min:F2}..{max:F2}, landing {recoil:F2}");
                Check(slip<.02&&min>.6&&max<1.5&&recoil>.8,"A keeps the selected point attached and lands with a pressurised head");
            }
            var window=new BuddyWindow(true);
            try
            {
                foreach(var scale in Preferences.Sizes)
                    Check(Enumerable.Range(-1,5).All(index=>window.ExercisePull(index,scale)),
                        "Window drag keeps contact across lift at "+scale+"x");
            }
            finally {window.Close();}
        }
    }
}
