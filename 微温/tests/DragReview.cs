using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;
namespace WeiWen
{
    internal static partial class Render
    {
        public static void Gravity()
        {
            File.WriteAllBytes(@"build\gravity.png",Png(Paint(1200,1020,1,d=>
            {
                d.DrawRectangle(B("F5DBD9"),null,new Rect(0,0,1200,1020));
                for(int row=0;row<4;row++)
                {
                    var m=new Thermal(212);
                    int pick=new[]{-1,0,3,1}[row];
                    var p=Pose.At(.38,.69,1);
                    var sim=m.Rig;
                    sim.Update(p,0);
                    Point origin=pick<0?sim.Head.XY:pick==3?sim.Limbs[pick].Middle.XY:sim.Limbs[pick].Tip.XY;
                    sim.Grab(pick,origin);
                    int column=0;
                    for(int f=0;f<127;f++)
                    {
                        double t=f/60.0;
                        if(f==68)sim.Release();
                        if(f<68)
                        {
                            var shift=new Vector((pick==0?-42:pick>0?42:0)+40*Math.Sin(f*.13)*Smooth((60-f)/18.0),pick<0?-50:-75);
                            sim.Drag(origin+shift*Smooth(f/14.0));
                        }
                        p.Time=t;
                        if(f==4||f==18||f==40||f==66||f==75||f==126)
                        {
                            d.PushTransform(new TranslateTransform(10+200*column++,22+row*254));
                            d.PushTransform(new ScaleTransform(1.085,1.085));
                            var snapshot=Paint(206,246,1.45,frame=>{
                                frame.PushTransform(new TranslateTransform(22,13));m.Draw(frame,p,1.0/60);frame.Pop();
                            });
                            d.DrawImage(snapshot,new Rect(-22,-13,206,246));
                            d.Pop();d.Pop();
                        }
                        else sim.Update(p,1.0/60);
                    }
                }
            })));
        }
    }
}
