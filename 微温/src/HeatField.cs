using System;
using System.Runtime.CompilerServices;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        // All coordinates belong to the moving surfaces. Only the centres, widths
        // and shear of the currents change over time. Keep trig out of the pixel loop.
        struct Current
        {
            readonly double x,y,ix,iy,shear;
            public Current(double x,double y,double rx,double ry,double shear=0)
            {
                this.x=x; this.y=y; ix=1/rx; iy=1/ry; this.shear=shear;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public double At(double u,double v)
            {
                double dx=u-x;
                return E(Sq(dx*ix)+Sq((v-y+dx*shear)*iy));
            }
        }

        Current coral,gold,cool,forehead;
        double focus,fire,curveX,curveY,phase,circulation;
        readonly double[] limbPhase=new double[4];

        void PrepareHeat(Pose p)
        {
            focus=Sat(p.Focus);
            fire=Lerp(hot*.67,1,focus);
            double t=p.Time;
            double a=.97*t+.26*Math.Sin(.56*t), b=.74*t+2.73;
            double sa=Math.Sin(a),ca=Math.Cos(a),sb=Math.Sin(b),cb=Math.Cos(b);
            curveX=.17*cb;
            curveY=.19*sa;

            // Two overlapping streams curl across the cheeks and temples.
            // During thought both centres travel to the same small area above the eyes.
            double fx=.50*forward.X-.43*vertical.X+.035*sb;
            double fy=-.48+.29*forward.Y+.027*ca;
            double drift=.21*forward.X;
            coral=new Current(Lerp(drift+.52*sa,fx-.07+.065*sa,focus),
                Lerp(-.10-.41*ca,fy+.055*ca,focus),.46-.06*focus,.34-.055*focus,.34*sb);
            gold=new Current(Lerp(drift+.54*sb,fx+.10+.06*sb,focus),
                Lerp(.045-.43*cb,fy+.065*cb,focus),.52-.10*focus,.38-.095*focus,-.36*ca);
            cool=new Current(-.57*ca,.10-.45*sa+.24*focus,.51,.44,.28*cb);
            forehead=new Current(fx,fy,.58-.09*focus,.40-.05*focus,.19*vertical.X);

            // Increasing phase makes the bands travel from extremities towards
            // the torso and up the chest, even as the limbs bend and stretch.
            phase=(.31*t+.035*sa)%1;
            for(int i=0;i<4;i++)
                limbPhase[i]=(phase+(i<2?.13:.49)+(i%2==0?-.085:.085))%1;
            circulation=(.54+.46*Sat(p.Awake))*(1-.80*focus);
        }

        // Use the face's unfocused currents in local bubble coordinates.
        // Work on the deformed copy so the cached pigment never accumulates heat.
        void MenuHeat(double time,double rx,double ry)
        {
            PrepareHeat(Pose.At(time,0,1));
            for(int y=0;y<edge;y++)
            {
                double v=(y-edge*.5)/ry;
                double bend=curveX*(v*v-.21);
                for(int x=0,i=y*edge;x<edge;x++,i++)
                {
                    int pixel=soft[i];
                    double alpha=(uint)pixel>>24;
                    if(alpha<12)continue;
                    double u=(x-edge*.5)/rx;
                    double hx=u+bend,hy=v+curveY*(u*u-.19);
                    double a=coral.At(hx,hy),b=gold.At(hx,hy);
                    double weight=alpha/255;
                    var ink=new Dye(pixel>>16&255,pixel>>8&255,pixel&255);
                    ink.Tint(86*weight,202*weight,210*weight,.52*cool.At(hx,hy));
                    ink.Tint(255*weight,157*weight,134*weight,.54*a);
                    ink.Tint(255*weight,220*weight,145*weight,.52*b);
                    soft[i]=(pixel&unchecked((int)0xff000000))|((int)ink.R<<16)|((int)ink.G<<8)|(int)ink.B;
                }
            }
        }

        void HeadHeat(ref Dye c,double x,double y,double z,double px,double py,
            double emissive,double u,double v)
        {
            double cheek=E(Sq((px-.02)/.76)+Sq((py+.04)/.77))*emissive;
            c.Tint(252,149,173,Math.Min(.98,cheek*(1.04+.92*bright)));
            c.Tint(255,197,141,Math.Min(.99,cheek*(.46+.97*bright)));
            double sun=E(Sq((px+.07)/.64)+Sq((py-.07+.083*bright)/.58))*emissive;
            c.Tint(255,232,146,Math.Min(.98,sun*(.24+bright+.025*pulse)));

            // A gentle bend breaks up the elliptical outlines without flicker.
            double hx=x+curveX*(y*y-.21), hy=y+curveY*(x*x-.19);
            double a=coral.At(hx,hy), b=gold.At(hx,hy);
            double depth=.68+.32*z;
            c.Tint(93,178,255,cool.At(hx,hy)*depth*(.37+.09*bright)*(1-.32*focus));
            c.Tint(255,103,131,a*depth*(.46+.18*bright));
            c.Tint(255,222,119,b*depth*(.38+.43*bright));

            // Adding heat before mapping it to colour gives a connected orange
            // penumbra and one red core where the two warm currents converge.
            double cap=E(Sq((u-.87)/.32)+Sq((v+.04)/.39));
            double h=fire*(depth*(.54*a+.39*b+.36*forehead.At(hx,hy))+.21*cap);
            c.Tint(255,126,64,Sat(h*1.52));
            c.Tint(255,47,51,Sat(h*h*1.09));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double Wave(double t)
        {
            // One smooth crest per cycle. The offsets keep t in (-1,2).
            if(t>=1)t-=1;
            if(t<0)t+=1;
            return SS(1-Math.Abs(2*t-1));
        }

        void BodyHeat(ref Dye color,double bx,double by)
        {
            double warmth=Wave(phase+.32*(by+1)+.15*bx+curveX*bx*bx*.45);
            color.Tint(213,113,178,circulation*.47*warmth);
            color.Tint(81,178,231,circulation*.28*(1-warmth));
            color.Tint(88,99,181,.20*focus);
        }

        void LimbHeat(ref Dye color,int id,double t,double nx,double ny)
        {
            double warmth=Wave(limbPhase[id]+.72*t+.072*nx+.055*ny);
            color.Tint(255,99,111,circulation*.41*warmth);
            color.Tint(255,207,99,circulation*.45*warmth*warmth);
            color.Tint(81,142,250,circulation*(id<2?.29:.13)*(1-warmth));
            color.Tint(134,136,225,focus*(id<2?.24:.30));
        }
    }
}
