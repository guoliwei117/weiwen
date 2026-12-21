using System;
using System.IO;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;
namespace WeiWen
{
    internal static partial class Checks
    {
        static void ClusterChecks()
        {
            var s=new Session();s.Begin(Mode.Local,0);
            var a=new StageArt(s,new Preferences(),new Point(336,568),new Rect(0,0,480,630));
            a.Update(2,true);a.Menu=true;
            var m=a.Cluster;
            foreach(var title in new[]{"认知负荷理论","Unity 角色控制器","格式塔心理学"})
                m.Items.Add(new Entry{Title=title,Completed=1800,Lines={"微温问  为什么过多的动画反而会让人更难理解知识？","我说  因为它会占用工作记忆。"},Pending=new[]{new Pending{Text="怎样区分内在和外在认知负荷？"}}});
            m.Current=m.Items[0];
            void Save(string name,double t)
            {
                a.Update(t,true);
                File.WriteAllBytes("build/"+name+".png",Render.Png(Render.Paint(480,630,1,d=>{
                    d.DrawRectangle(B("172430"),null,a.Work);a.Paint(d);
                })));
            }
            if(Environment.GetEnvironmentVariable("WEIWEN_PREVIEW")=="1")
            {
                var gif=new GifBitmapEncoder();
                for(int i=0;i<96;i++)
                {
                    double t=2+i*.05;
                    if(i==42)m.Reverse(t);




                    a.Update(t);
                    var frame=Render.Paint(480,630,.8,d=>{
                        d.DrawRectangle(B("172430"),null,a.Work);a.Paint(d);
                    });
                    var meta=new BitmapMetadata("gif");
                    meta.SetQuery("/grctlext/Delay",(ushort)(i==95?130:5));
                    gif.Frames.Add(BitmapFrame.Create(frame,null,meta,null));
                }
                using(var file=File.Create("build/menu.gif"))gif.Save(file);
                a.Menu=true;m.Open(2);
            }
            Save("bud",2.27);
            Check(m.Hit(a.Panel.TopLeft+new Vector(231,19))==ActionId.None,"Buds do not accept premature clicks");
            Save("rise",2.62);
            Save("settling",2.98);
            Save("home",3.5);
            var ring=a.Panel.TopLeft;
            Check(m.Hit(ring+new Vector(231,19))==ActionId.Fresh&&m.Hit(ring+new Vector(49,27))==ActionId.Settings&&
                m.Hit(ring+new Vector(0,92))==ActionId.Stop&&m.Hit(ring+new Vector(1,168))==ActionId.EndStudy&&
                m.Hit(ring+new Vector(136,0))==ActionId.History,"Five compact menu actions");
            a.Over=ActionId.History;
            Save("hover-start",3.51);Save("hover",3.59);
            a.Over=ActionId.None;
            var panel=new SettingsPanel(new Preferences());
            panel.SetQuestionMode(s);
            bool asked=false,sampled=false;
            panel.AskRequested+=()=>asked=true;
            panel.DemoRequested+=()=>sampled=true;
            panel.AskButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            panel.DemoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(asked&&sampled&&panel.AskButton.IsEnabled,"Settings dispatch both question actions");
            panel.SetQuestionMode(new Session());
            Check(!panel.AskButton.IsEnabled&&panel.DemoButton.IsEnabled,"Sleep permits demo selection only");
            Check(m.Grab(ActionId.History,a.Panel.TopLeft+new Vector(136,0))&&!m.Release(new Vector(30,0)),"Drag suppresses click");
            m.Navigate(ActionId.History,3.6);Save("history",4.25);
            var pos=a.Panel.TopLeft+new Vector(142,196);
            Check(m.Hit(pos)==ActionId.Record1&&m.Grab(ActionId.Record1,pos),"Grab edge of history bubble");
            m.Pull(new Vector(-85,6));Save("drag",4.32);
            Check(!m.Release(new Vector(-85,6))&&m.Selected==null,"History drag does not open a record");
            for(int i=1;i<30;i++){a.Update(4.32+.05*i,true);Render.Paint(480,630,1,a.Paint);}
            Check(m.Hit(pos)==ActionId.Record1,"History spring returns");
            m.Navigate(ActionId.Record1,6);Save("detail",7);
            foreach(var scale in Preferences.Sizes){
                var screen=new Rect(0,0,960,650);
                foreach(double x in new[]{77*scale+11,960-77*scale-11})
                foreach(double y in new[]{156*scale+9,650-68*scale-5}){
                    var bounds=new SoftMenu().Around(new Point(x,y),screen,scale);
                    bounds.Inflate(53,43);
                    Check(screen.Contains(bounds),"Menu fits corner at "+scale);
                }
            }
            var j=new Journal{Items=m.Items};
            string path=Path.GetFullPath("build/test-store.bin");
            j.Write(path);j.Write(path);
            Check(Journal.Read(path).Items[1].Title==m.Selected.Title,"Encrypted round trip");
            m.Navigate(ActionId.ReturnList,7);
            m.Items.Add(new Entry{Title="第四次学习"});
            Save("pages",8);
            Check(m.Hit(a.Panel.TopLeft+new Vector(305,309))==ActionId.ForwardPage,"History next page");
            m.Navigate(ActionId.ForwardPage,8);Save("second",9);
            Check(m.Hit(a.Panel.TopLeft+new Vector(61,309))==ActionId.BackPage,"History previous page");
            double now=0;
            var demo=new BuddyWindow(true,new Preferences(),null,()=>0,()=>now,new OpenAiReader());
            demo.InitializeTestStage();demo.StartStudy(Mode.Local);
            demo.ApplyAction(ActionId.Open);demo.ApplyAction(ActionId.Sample);
            for(int i=1;i<=64;i++){now=i*.1;demo.Tick();}
            Check(demo.State.Mode==Mode.Demo&&demo.State.Bubbles.Count==0,"Demo waits before the first sample");
            now=6.6;demo.Tick();
            Check(demo.State.Bubbles.Count==1,"Demo presents the built-in question");
            demo.ApplyAction(ActionId.Open);demo.ApplyAction(ActionId.Follow);
            Check(demo.State.Mode==Mode.Local&&demo.State.Bubbles.Count==0,"Live lesson excludes demo questions");
            var flip=new BuddyWindow(true,new Preferences(),null,()=>0,()=>now,new OpenAiReader());
            flip.InitializeTestStage();flip.StartStudy(Mode.Local);
            flip.ApplyAction(ActionId.Open);
            now+=1.6;flip.Tick();
            var cluster=flip.Art.Cluster;
            Render.Paint(1000,804,1,flip.Art.Paint);
            var here=flip.Art.Panel.TopLeft+new Vector(136,0);
            Check(cluster.Hit(here)==ActionId.History,"Menu open before reversing");
            flip.ApplyAction(ActionId.Open);
            Check(flip.Art.Menu&&cluster.Closing&&cluster.Hit(here)==ActionId.None,"Retracting menu remains drawn but ignores actions");
            now+=.49;flip.Tick();
            double progress=cluster.ProgressAt(now);
            flip.ApplyAction(ActionId.Open);
            Check(progress>.8&&progress<.9&&Math.Abs(cluster.ProgressAt(now)-progress)<.0001&&!cluster.Closing,"Midair reopen keeps the same position");
            now+=.15;flip.Tick();flip.ApplyAction(ActionId.Open);
            now+=.72;flip.Tick();
            Check(flip.Art.Menu&&flip.State.Held,"Reading held while bubbles return");
            now+=.35;flip.Tick();flip.Tick();
            Check(!flip.Art.Menu&&!flip.State.Held,"Reading released after last bubble returns");
            var app=new BuddyWindow(true);app.InitializeTestStage();
            app.StartStudy(Mode.Demo);app.ApplyAction(ActionId.Ask);app.Tick();
            app.ApplyAction(ActionId.Open);app.ApplyAction(ActionId.Fresh);
            Check(app.State.Bubbles.Count==0,"Fresh has no old question");
            app.ApplyAction(ActionId.Open);app.ApplyAction(ActionId.History);
            Check(app.Art.Cluster.Items.Count==2,"Separate sessions");
            app.ApplyAction(ActionId.Record1);Check(app.State.Mode==Mode.Local,"Read without switching");
            app.ApplyAction(ActionId.Continue);
            Check(app.State.Mode==Mode.Demo&&app.State.Bubbles.Count==1,"Resume with pending question");
        }
    }
}
