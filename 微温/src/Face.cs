using System;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        V lateral,vertical,forward;
        double side,up,peak,bright,hot,pulse,open,joy,flame,eyeX,eyeY,puff;
        void Orient(Pose p)
        {
            var sim=Rig.Dynamics;
            double a=Rig.FaceYaw,b=Rig.FacePitch,c=Rig.Roll-sim.Angle;
            // Reorient the visible face only. Keep the pressure ring and the tip
            // in physical space even when the eyes turn toward a distant cursor.
            a=Lerp(a,0,p.Tracking)+.30*(sim.Cos*p.Turn.X+sim.Sin*p.Turn.Y);
            b=Lerp(b,.14*p.Nodding-.05*p.Asking,p.Tracking)+.19*(sim.Cos*p.Turn.Y-sim.Sin*p.Turn.X);
            eyeX=.145*(p.Eyes.X*Math.Cos(Rig.Roll)+p.Eyes.Y*Math.Sin(Rig.Roll));
            eyeY=.121*(p.Eyes.Y*Math.Cos(Rig.Roll)-p.Eyes.X*Math.Sin(Rig.Roll));
            // Local basis on the ellipsoid, including head roll.
            V across=new V(Math.Cos(a),0,-Math.Sin(a));
            forward=new V(Math.Sin(a)*Math.Cos(b),Math.Sin(b),Math.Cos(a)*Math.Cos(b));
            V down=V.Cross(forward,across);
            lateral=across*Math.Cos(c)+down*Math.Sin(c);
            vertical=down*Math.Cos(c)-across*Math.Sin(c);
            side=Math.Sin(Rig.PeakAngle-sim.Angle); up=-Math.Cos(Rig.PeakAngle-sim.Angle); peak=Rig.Peak;
            pulse=Math.Sin(p.Time*2.1);
            puff=p.Puff;
            hot=SS((p.Heat-.38)*1.6); bright=SS((p.Heat-.09)*2.17);
            joy=SS(p.Nodding*2.15);
            open=p.Awake*(1-joy)*(1-Math.Max(p.Blink,Rig.Dynamics.Squeeze));
            flame=Sat(p.Heat+.019*pulse);
        }

        static double Gleam(double x,double y)=>E(Sq((x+.28)/.53)+Sq((y+.836)/.156));
        Dye Head(double x,double y,double noise)
        {
            double u=x*side+y*up, v=y*side-x*up;
            double tip=0;
            if(u>.63 && Math.Abs(v)<.46)
            {
                tip=peak*E(Math.Abs(v)*14.2)*SS((u-.63)*3.35);
                x-=tip*side; y-=tip*up;
            }
            double r=x*x+y*y;
            if(r>1.39) return default(Dye);
            double z=Math.Sqrt(Math.Max(0,1-r));
            double alpha=.88*SS((1.052-r+noise*.011)*8.8)+.12*SS((1.39-r)*1.58);
            double px=lateral.X*x+lateral.Y*y+lateral.Z*z;
            double py=vertical.X*x+vertical.Y*y+vertical.Z*z;
            double f=forward.X*x+forward.Y*y+forward.Z*z;
            double emissive=SS((f+.06)*1.25);
            double rim=Sq(1-z);
            double key=Sat(x*.47-y*.72+z*.53);
            var c=new Dye(153,133,203,alpha);
            // Blue bounce from the torso and warm studio light around the turning edges.
            c.Tint(198,178,231,SS((.56-y)*.87)*.84);
            c.Tint(119,99,183,SS((y-.05)*1.14)*.78);
            c.Tint(105,204,246,SS((-x-.36)*1.62)*SS((y+.12)*2.2)*.74);
            c.Tint(120,220,241,E(Sq((x+.54)/.32)+Sq((y-.84)/.22))*.82);
            c.Tint(255,190,205,key*.72);
            HeadHeat(ref c,x,y,z,px,py,emissive,u,v);
            // Soft contact occlusion at the neck, then a thin subsurface rim.
            double shade=E(Sq((x+.10)/.51)+Sq((y-.973)/.231));
            c.Tint(69,45,122,shade*.78);
            c.Tint(255,249,246,Gleam(x,y)*.43);
            c.Tint(106,72,149,SS((y-.18)*1.02)*(1-key)*.17);
            c.Tint(255,242,229,SS((x-.56)*1.95)*(.26+.34*bright));
            c.Tint(226,233,255,E(Sq((x+.78)/.34)+Sq((y+.53)/.49))*.54);
            c.Tint(92,72,171,SS((y-.17)*1.45)*(1-key)*.32);
            c.Tint(103,70,162,E(Sq((x+.68)/.43)+Sq((y-.22)/.61))*.2);
            c.Tint(255,222,227,SS((-y-.64)*2.14)*.69);
            c.Tint(255,183,152,SS(tip*8)*SS((u-.87)*6)*(.31+.49*hot));
            c.Tint(255,249,238,rim*Sat(.66+.22*key-.72*shade));
            // Ink marks live on the head. Their separation and size foreshorten with the local basis.
            // A small pursed mouth, in the same face coordinates as the nose.
            if(puff>.01 && f>.5 && Math.Abs(py-.205)<.23)
            {
                double lip=Sq(px/(.145*puff))+Sq((py-.205)/(.164*puff));
                c.Tint(255,183,192,SS(1.75-lip)*.76);
                c.Tint(79,48,119,SS((1.15-lip)*2.4));
                c.Tint(246,147,182,SS((.72-lip)*2)*SS((py-.195)*12));
            }
            px-=eyeX;py-=eyeY;
            if(f>.34 && Math.Abs(py)<.165)
            {
                double dx=Math.Abs(px)-.215;
                if(Math.Abs(dx)<.145)
                {
                    double dy=py-.019;
                    double ie;
                    if(open>=.34)
                    {
                        double q=Sq(dx/.051)+Sq(dy/(.022+.057*open));
                        ie=.92*SS((1.62-q)*.93)+.08*E(q*.48);
                    }
                    else
                    {
                        double l=Sat((dx+.094)/.188);
                        double center=(1-2*joy)*(.037*(1-Sq(2*l-1))-.011);
                        double q=Sq((dy-center)/.023)+Sq(Math.Max(0,Math.Abs(dx)-.094)/.021);
                        ie=.95*SS((1.87-q)*.71);
                    }
                    c.Tint(68+19*flame,46+10*open,116-15*hot,ie);
                }
            }
            return c;
        }

        public void Frame(Pose p, double dt,bool menu=false)
        {
            Rig.Update(p,dt);
            Orient(p); PrepareHeat(p); Shape(); Crop();
            double spacing=Size/edge;
            var head=Rig.Head;
            var sim=Rig.Dynamics;
            double c=sim.Cos,s=sim.Sin;
            double shadowX=Rig.Pelvis.X-3;
            bool carried=Rig.Dynamics.Active;
            Array.Clear(pixels,0,pixels.Length);
            void ShadeRow(int j)
            {
                double y=(j+.5)*spacing+Top,dy=y-head.Y;
                double floor=E(Sq((y-144)/7.9)), tight=E(Sq((y-144)/2.94));
                for(int i=x1,k=j*edge+i;i<=x2;i++,k++)
                {
                    double x=(i+.5)*spacing+Left;
                    double dx=x-head.X;
                    // Ray cast the rotating ellipsoid and pressure rim in their material frame.
                    double ny=(c*dy-s*dx)/Rig.Ry;
                    double nx=(c*dx+s*dy)/Rig.Rx-Rig.Shear*ny;
                    double noise=grains[k];
                    int id=-2; double depth=-100;
                    var col=default(Dye);
                    if(floor>.001)
                    {
                        double shadow=.35*E(Sq((x-shadowX+3)/48))*floor;
                        double contact=.45*E(Sq((x-shadowX-4)/32))*tight;
                        col=new Dye(86,55,137,(shadow+contact)*(1-Rig.Dynamics.Airborne));
                        col.Tint(179,60,96,SS((x-51)/46)*.91);
                    }
                    if((y>60 || carried) && (ny>.57 || Math.Abs(nx)>.68 || Rig.Moving))
                    {
                        double distanceY=c*dy-s*dx-Rig.Ry;
                        double chin=E(Sq((distanceY+3+22*nx*nx)/12));
                        Body(ref col,ref id,ref depth,x,y,noise,chin,Rig.FaceYaw);
                    }
                    if(ny> -1.82 && ny<1.82 && nx> -1.82 && nx<1.82)
                    {
                        double warp=Rig.Dynamics.Polar(nx,ny);
                        var mask=Head(nx*warp,ny*warp,noise);
                        if(id>=0 && mask.A>.03 && Rig.Moving)
                        {
                            double surface=head.Z+36*Math.Sqrt(Math.Max(0,1-(nx*nx+ny*ny)*warp*warp));
                            mask.A*=1-SS((depth-surface+3)/6);
                        }
                        if(mask.A>.29) id=-1;
                        col.Over(mask);
                    }
                    pixels[k]=col.Pixel(noise*(id==-1?11.5:9.5));
                    ids[k]=(sbyte)id;
                }
            }
            // The pose is fixed while shading. Workers write disjoint rows,
            // then the UI thread diffuses the image and updates the WPF bitmap.
            if(menu&&Environment.ProcessorCount>=4)
                System.Threading.Tasks.Parallel.For(y1,y2+1,
                    new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=4},ShadeRow);
            else for(int j=y1;j<=y2;j++)ShadeRow(j);
            if(p.SleepBubble>0)RenderSleepBubble(p);
            Powder(p);
            bitmap.WritePixels(new Int32Rect(0,0,edge,edge),pixels,edge*4,0);
        }
        public void Composite(DrawingContext d, Pose p)
        {
            d.DrawImage(bitmap,new Rect(Left,Top,Size,Size));
            if(p.Heat>.72 && !p.Waiting)DrawQuestionBud(d,p);
        }
        public void Draw(DrawingContext d,Pose p,double dt=0){Frame(p,dt);Composite(d,p);}
    }
}

