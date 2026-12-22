using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        // A single changing surface, from the tiny bud to the open reading area.
        // Text and hit targets are laid out separately in stage coordinates.
        internal sealed class QuestionDrop
        {
            sealed class SurfaceMap
            {
                public readonly int W,H;
                public readonly WriteableBitmap Image;
                public readonly int[] Colors;
                public readonly float[] Grain;
                public SurfaceMap(int w,int h)
                {
                    W=w;H=h;
                    Image=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
                    Colors=new int[w*h];Grain=new float[w*h];
                    var rng=new Random(92011);
                    for(int i=0;i<Grain.Length;i++)
                        Grain[i]=(float)(rng.NextDouble()+rng.NextDouble()+rng.NextDouble()-1.5);
                }
            }
            SurfaceMap small,wide,pair;
            readonly int smallSize;
            public QuestionDrop(int smallSize=144){this.smallSize=smallSize;}
            static readonly Color[] Shadow={C("9686DA"),C("C581C5"),C("7977D7"),C("739FD9")};
            static readonly Color[] Light={C("93E9F1"),C("FFCF84"),C("F5B1E3"),C("B4F1C2")};
            static readonly Color[] Base={C("89BCF6"),C("FF9689"),C("B198F6"),C("65D4BC")};

            public void Draw(DrawingContext d,int k,Point center,Point tip,double t,
                double rx,double ry,double neck,double wideMix,double recoil,bool bud=false,
                int other=-1,int result=-1,double settle=0)
            {
                if(rx<.3||ry<.3)return;
                bool joining=other>=0;
                var map=joining ? (pair??(pair=new SurfaceMap(288,224))) :
                    wideMix>.15 ? (wide??(wide=new SurfaceMap(480,276))) :
                    (small??(small=bud?new SurfaceMap(40,40):new SurfaceMap(smallSize,smallSize)));
                double marginX=Lerp(.47,.17,wideMix),marginY=Lerp(.47,.26,wideMix);
                double padX=Math.Max(5,marginX*rx),padY=Math.Max(5,marginY*ry);
                var box=new Rect(center.X-rx-padX,center.Y-ry-padY,2*(rx+padX),2*(ry+padY));
                if(joining)box.Union(new Rect(tip.X-rx-padX,tip.Y-ry-padY,box.Width,box.Height));
                if(neck>0)
                {
                    double pad=Math.Min(16,rx*.68+6);
                    box.Union(new Rect(tip.X-pad,tip.Y-pad,pad*2,pad*2));
                }
                double dx=box.Width/map.W,dy=box.Height/map.H;
                double ox=box.Left+.5*dx-center.X,oy=box.Top+.5*dy-center.Y;
                var tail=tip-center;
                double dist=Math.Max(.01,tail.Length);
                double tx=tail.X/dist,ty=tail.Y/dist;
                double flow=t*1.12+Lerp(k,joining?result:k,settle)*.95, wave=Math.Sin(flow), curl=Math.Cos(.78*flow+.8);
                double driftX=.26*wave, driftY=.27*curl;
                double tilt=.062*Math.Sin(t*1.82)+.13*recoil;
                double droop=.097*Math.Sin(1.43*t+.6)+.19*recoil;
                double quiet=1-wideMix*.60;
                double rootRadius=Math.Min(5.2,rx*.48)*Math.Sqrt(neck);
                double surfaceScale=Math.Min(17,Math.Min(rx,ry)*.5);
                double blur=1.7+.115*surfaceScale;
                double warmth=bud?1:neck;
                var body=Base[k];var shadow=Shadow[k];var light=Light[k];
                var body2=body;var shadow2=shadow;var light2=light;
                double du=tail.X/rx,dv=tail.Y/ry,softness=.68*(1-settle)+.002;
                if(joining)
                {
                    body=Mix(body,Base[result],settle);body2=Mix(Base[other],Base[result],settle);
                    shadow=Mix(shadow,Shadow[result],settle);shadow2=Mix(Shadow[other],Shadow[result],settle);
                    light=Mix(light,Light[result],settle);light2=Mix(Light[other],Light[result],settle);
                }
                for(int j=0,index=0;j<map.H;j++)
                {
                    double y=oy+j*dy;
                    for(int i=0;i<map.W;i++,index++)
                    {
                        double x=ox+i*dx,u=x/rx,v=y/ry,blend=0;
                        double u2=u*u,v2=v*v;
                        double z2=-100,stem=0;
                        if(u2<1.86&&v2<1.96)
                        {
                            // The belly travels slightly later than the top.
                            // Broaden the shoulders as the text area opens.
                            double a=u+quiet*(tilt*v+.10*curl*(v2-.31));
                            double b=v+quiet*(droop*(u2-.37)+.042*wave*u);
                            z2=1-a*a-b*b+.36*wideMix*u2*v2;
                        }
                        else if(wideMix<.1)z2=1-u2-v2;
                        if(joining)
                        {
                            // Smooth union of the two live surfaces. The narrow waist
                            // and pigment transition use the same local mixing weight.
                            double a=u-du,b=v-dv;
                            double second=1-Sq(a+tilt*b+.10*curl*(b*b-.31))-Sq(b+droop*(a*a-.37)+.042*wave*a);
                            blend=Sat(.5+.5*(second-z2)/softness);
                            z2=Lerp(z2,second,blend)+softness*blend*(1-blend);
                            u-=blend*du;v-=blend*dv;
                        }
                        double depth=z2*surfaceScale;
                        if(neck>0)
                        {
                            // Cross sections along the bridge, narrowest halfway
                            // to the head. Blend into the belly before pinching off.
                            double along=(x*tx+y*ty)/dist;
                            if(along>.06)
                            {
                                double f=Sat(along);
                                double across=x*ty-y*tx+1.9*wave*f*(1-f);
                                double width=rootRadius*(.56+.31*neck+1.15*Sq(2*f-1))*(1-.50*f);
                                double join=width-Math.Sqrt(Sq(across)+Sq(Math.Max(0,along-1)*dist));
                                stem=SS((along-.06)*3.6)*SS(neck*3.4);
                                join-=(1-stem)*9;
                                double soft=Sat(1-Math.Abs(depth-join)/4.8);
                                depth=Math.Max(depth,join)+1.2*soft*soft;
                            }
                        }
                        if(depth< -4*blur){map.Colors[index]=0;continue;}
                        double grain=map.Grain[index];
                        double z=Math.Sqrt(Math.Max(0,z2));
                        double coverage=SS(.5+depth/(2.1*blur)+.032*grain);
                        double mist=SS(.86+depth/((3.8-1.95*wideMix)*blur));
                        double alpha=Sat(.76*coverage+.22*mist+.025*grain*mist);
                        if(neck>0)alpha*=SS(Math.Min(Math.Min(i,map.W-1-i),Math.Min(j,map.H-1-j))*.16);
                        if(alpha<.004){map.Colors[index]=0;continue;}
                        var col=new Dye(body.R,body.G,body.B,alpha);
                        double cool=E(Sq((u+.48-driftX)/.81)+Sq((v-.53)/.60));
                        double glow=E(Sq((u-.32-driftX)/.74)+Sq((v-.16-driftY)/.67));
                        double sky=E(Sq((u+.23+driftX)/.72)+Sq((v+.39-driftY)/.60));
                        if(joining)
                        {
                            col.Tint(body2.R,body2.G,body2.B,blend);
                            col.Tint(Lerp(shadow.R,shadow2.R,blend),Lerp(shadow.G,shadow2.G,blend),Lerp(shadow.B,shadow2.B,blend),.73*cool+.19*(1-z));
                            col.Tint(Lerp(light.R,light2.R,blend),Lerp(light.G,light2.G,blend),Lerp(light.B,light2.B,blend),.9*glow);
                            col.Tint(255,247,217,blend*(1-blend)*(1-settle)*1.8);
                        }
                        else
                        {
                            col.Tint(shadow.R,shadow.G,shadow.B,.73*cool+.19*(1-z));
                            col.Tint(light.R,light.G,light.B,.9*glow);
                        }
                        col.Tint(252,231,239,.29*z);
                        col.Tint(240,247,255,.62*sky);
                        col.Tint(255,143,117,warmth*(.31+.52*stem));
                        col.Tint(255,218,177,stem*.38);
                        // A diffuse bright centre behind the question keeps
                        // changing colour currents away from the letterforms.
                        double paper=wideMix*SS((z2-.008)*1.83);
                        col.Tint(255,251,249,paper*.91);
                        col.A=Lerp(col.A,1,paper);
                        map.Colors[index]=col.Pixel(grain*Lerp(24,6,paper));
                    }
                }
                map.Image.WritePixels(new Int32Rect(0,0,map.W,map.H),map.Colors,map.W*4,0);
                d.DrawImage(map.Image,box);
            }
        }

        QuestionDrop seed;
        void DrawQuestionBud(DrawingContext d,Pose p)
        {
            double warmth=SS((p.Heat-.72)*4.1);
            double r=(3.9+.76*Math.Sin(p.Time*3.4)+.82*p.Focus)*warmth;
            if(r<.3)return;
            var tip=Rig.Bead.XY;
            var center=tip+new Vector(side*.57,-.79)*r;
            if(seed==null)seed=new QuestionDrop();
            seed.Draw(d,1,center,tip,p.Time,r*.87,r,1,0,0,true);
        }
    }
}
