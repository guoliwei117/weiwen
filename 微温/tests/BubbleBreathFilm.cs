using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Runtime.InteropServices;
using static WeiWen.Ink;
namespace WeiWen
{
    internal static partial class Render
    {
        public static void BubbleBreathFilm(bool menu=false)
        {
            const int w=960,h=600,fps=30;
            var s=new Session();
            s.Begin(Mode.Local,0);
            for(int i=0;i<3;i++)
            {
                s.Hurry();s.Advance(i+.1);
                s.Present(Prompts.Demo((Kind)i,i),s.Generation,i+.1);
            }
            var art=new StageArt(s,new Preferences{Scale=1.42},new Point(743,487),new Rect(0,0,w,h));
            art.AllowHint=false;
            var px=new byte[w*h*4];
            Marshal.ThrowExceptionForHR(StartVideo(Path.GetFullPath(menu?"build/menu-transition.mp4":"气泡收放预览.mp4"),w,h,fps));
            try
            {
                for(int i=-300;i<240;i++)
                {
                    double t=15+i/(double)fps;
                    if(menu)
                    {
                        if(i==30||i==135)art.OpenMenu(t);
                        if(i==83||i==140||i==143||i==190)art.Cluster.Reverse(t);
                    }
                    else
                    {
                        if(i==65)s.Sleep(t);
                        if(i==150){s.Begin(Mode.Local,t);art.AwakenedAt=t;}
                    }
                    s.Advance(t);
                    if(i<0){art.Air.Breath(s,t);art.Air.UpdateBubbles(s,new Point(),art.Anchor,art.Work,t,false);continue;}
                    art.Update(t,i==0);
                    var frame=Paint(w,h,1,d=>{
                        d.DrawRectangle(new LinearGradientBrush(C("0C202E"),C("142F3D"),30),null,art.Work);
                        art.Paint(d);
                    });
                    if(menu && (i==29||i==34||i==66||i==101))
                        File.WriteAllBytes("build/menu-transition-"+i+".png",Png(frame));
                    if(!menu && (i==35 || i==85 || i==123 || i==162 || i==200))
                        File.WriteAllBytes("build/breath-"+i+".png",Png(frame));
                    frame.CopyPixels(px,w*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(px,i));
                }
            }
            finally{Marshal.ThrowExceptionForHR(FinishVideo());}
        }
    }
}
