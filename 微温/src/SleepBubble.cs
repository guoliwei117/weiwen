using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        // The root stays on the face as the head turns, rolls and deforms.
        internal Point Nose
        {
            get
            {
                const double down=.205;
                var n=forward*Math.Sqrt(1-down*down)+vertical*down;
                return (Rig.Head+Rig.Dynamics.Rotate(new V(Rig.Rx*(n.X+n.Y*Rig.Shear),Rig.Ry*n.Y))).XY;
            }
        }

        static double AirAt(double t)=>.5-.5*Motion.Breath(t-.24);

        internal static double BubbleRadius(Pose p)
        {
            double t=p.Time,fill=AirAt(t);
            return (3.1+fill*(8.5+.6*Math.Sin(.94*t)))*p.SleepBubble;
        }

        // Shade a volume in the same premultiplied buffer as the face, ahead
        // of Powder. Only the pigment changes here, never the touch mask.
        void RenderSleepBubble(Pose p)
        {
            double r=BubbleRadius(p);
            if(r<.36)return;
            double t=p.Time, fill=AirAt(t), lag=AirAt(t-.24)-fill;
            double quiver=SS((fill-.84)/.16)*Math.Sin(t*13.6+.4*Math.Sin(t));
            double angle=.34+Rig.Roll+.245*fill+.052*Math.Sin(2.1*t)+.49*lag+.017*quiver;
            double c=Math.Cos(angle),s=Math.Sin(angle);
            // Gravity lengthens the full end. On the way back the tip trails
            // the root, compresses briefly, then settles as the breath turns.
            double rebound=AirAt(t-.46)-2*AirAt(t-.23)+fill;
            double stretch=.18*lag-.44*rebound+.012*quiver;
            double length=r*(2.28+.51*fill+stretch);
            double width=r*(1-.36*stretch);
            double bend=.09+.055*fill+.04*Math.Sin(2.52*t)+.15*lag;
            double flowX=.33*Math.Sin(1.54*t),flowY=.17*Math.Cos(1.28*t);
            double fade=SS(p.SleepBubble*1.46);
            double scale=edge/Size;
            var at=Nose;
            double dx=(at.X-Left)*scale,dy=(at.Y-Top)*scale;
            double pad=1.53*r*scale+2;
            int a=Math.Max(x1,(int)(dx-pad)),b=Math.Min(x2,(int)(dx+c*length*scale+pad));
            int top=Math.Max(y1,(int)(dy-pad)),bottom=Math.Min(y2,(int)(dy+s*length*scale+pad));
            for(int j=top;j<=bottom;j++)
            {
                double y=(j+.5-dy)/scale;
                for(int i=a,k=j*edge+a;i<=b;i++,k++)
                {
                    double x=(i+.5-dx)/scale;
                    double u=(x*c+y*s)/length;
                    if(u<-.12||u>1.08)continue;
                    // Cross sections along a curved spine. The narrow root
                    // rounds into the cheek and the lower lobe bulges off-axis.
                    double v=(y*c-x*s)/width+bend*4*u*(1-u);
                    double section=u<0?.036-Sq(2.4*u):
                        (1-u)*(.036+4*u*(.074+1.17*SS((u-.13)/.63)));
                    double depth=section-v*v;
                    if(depth<-.21)continue;
                    double z=Math.Sqrt(Math.Max(0,depth));
                    double body=SS((depth+.16+grains[k]*.025)/.32);
                    double root=SS((u+.04)/.46);
                    double density=body*(.66+.16*z)*(.81+.19*root)*SS((u+.11)/.16)*fade;
                    if(density<.004)continue;

                    var drop=new Dye(158,139,223,density);
                    double cloud=E(Sq((u-.53-flowY*.65)/.305)+Sq((v+.33-flowX*.78)/.67));
                    double rose=E(Sq((u-.8+flowY*.45)/.24)+Sq((v-.42+flowX)/.61));
                    drop.Tint(112,214,255,SS(.57-.65*v+.10*z));
                    drop.Tint(184,182,255,.49*z);
                    drop.Tint(235,254,255,.95*cloud);
                    drop.Tint(255,178,211,.86*rose);
                    drop.Tint(253,193,193,(1-root*p.SleepBubble)*.94);
                    drop.Tint(255,220,232,.40*E(Sq((u-.35)/.24)+Sq((v+.33)/.46)));

                    int bg=pixels[k];
                    double keep=1-density;
                    int alpha=(int)(255*density+((uint)bg>>24)*keep+.5);
                    double n=grains[k]*10;
                    int Blend(double color,int shift)=>Math.Min(alpha,
                        (int)(((bg>>shift)&255)*keep+(color+n)*density+.5));
                    pixels[k]=alpha<<24|Blend(drop.R,16)<<16|Blend(drop.G,8)<<8|Blend(drop.B,0);
                }
            }
        }
    }
}
