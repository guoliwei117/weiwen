using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace WeiWen
{
    internal static partial class Checks
    {
        static async Task AutoSleepChecks()
        {
            Check(WeiWen.Reading.IsStudyTitle("公开课 · 概率论") && WeiWen.Reading.IsStudyTitle("Week 4.pdf - Reader") &&
                !WeiWen.Reading.IsStudyTitle("新建标签页 - Google Chrome"),"Recognize lesson and document titles");
            Check(new Reading("解释深度错觉").StudyContent && new Reading("","我们可能把眼熟误当成理解").StudyContent &&
                new Reading("Entropy is a measure of uncertainty in a system.").StudyContent,"Concept, caption and article are study evidence");
            var ui=new Reading("Google Chrome\n新建标签页\n收藏夹\n下载内容");
            Check(ui.Useful && !ui.StudyContent && !WeiWen.Reading.Empty.StudyContent &&
                !new Reading("解释深度错觉\n验证码 135790").StudyContent,"Readable UI, blank and sensitive frames are not study evidence");

            double clock=0,started=0;
            bool input=false;
            ClassPage page=null;
            IReadingSurface View(bool whole,out string reason){reason="等待学习窗口";return page;}
            var options=new Preferences{Source=Mode.Cloud,ApiKey="fake",Interval=300};
            var http=new FakeHandler();
            var app=new BuddyWindow(false,options,View,()=>input?0:clock-started,()=>clock,new OpenAiReader(new HttpClient(http)));
            app.InitializeTestStage();
            var state=app.State;
            void Begin(ClassPage surface,bool active)
            {
                started=clock;input=active;page=surface;
                app.WakeNow();
            }
            async Task At(double seconds)
            {
                clock=started+seconds;
                app.Tick();
                var wait=Stopwatch.StartNew();
                while(app.BusyFrame || (app.BusyQuestion && http.Delay==null))
                {
                    if(wait.Elapsed.TotalSeconds>8)throw new TimeoutException("Auto sleep frame");
                    await Task.Delay(8);
                }
            }

            Begin(null,true);
            await At(32);page=new ClassPage{Blank=true};await At(40);
            page=new ClassPage{Blank=true};await At(81);page=null;await At(119.9);
            Check(state.Sharing && state.Paused,"No premature sleep while looking for a lesson");
            await At(120);
            Check(state.Phase==Phase.Sleeping,"Input and switching empty or excluded windows cannot extend the 120s scene timeout");

            Begin(new ClassPage{Moving=true,Blank=true},true);
            await At(2);await At(6);await At(11);await At(119);
            var last=page.Last;
            Check(app.WindowNotes.SeenMotion(clock) && app.WindowNotes.Ready(clock,Mode.Cloud,false),
                "A moving, non-study image is available to cloud vision");
            await At(120);
            Check(state.Dozing && app.WindowNotes.Frame==null && last.Png.All(v=>v==0) && http.Calls==0,
                "Motion alone cannot refresh study evidence, sleep clears pixels without a network probe");
            int captured=page.Captured;
            await At(150);
            Check(state.Dozing && page.Captured==captured,"Desktop activity does not restart observation after sleep");

            Begin(new ClassPage{Moving=true,Blank=true,HasStudyTitle=true},false);
            await At(2);await At(6);await At(90);await At(120);
            Check(state.Sharing && app.WindowNotes.LastChange==clock,"Moving lecture stays awake with no keyboard or mouse input");
            input=true;page=null;
            await At(121);await At(239.9);
            Check(state.Sharing,"Recent study evidence survives a brief interruption");
            await At(240);
            Check(state.Dozing,"120 seconds since the last lesson frame triggers sleep during other desktop work");

            Begin(new ClassPage{HasStudyTitle=true},false);
            await At(2);await At(3);await At(7);await At(12);await At(13);
            Check(state.Paused,"Ten seconds of static content pauses automatic timing");
            await At(105);await At(119.9);
            Check(state.Sharing,"A static lesson remains awake before the deadline");
            await At(120);
            Check(state.Dozing,"Repeated captures of readable study material cannot reset desktop inactivity");

            Begin(new ClassPage{Blank=true,HasStudyTitle=true},false);
            await At(2);app.ApplyAction(ActionId.Ask);await At(3);
            Check(state.Phase==Phase.Asking,"Can wake for another session and ask immediately");
            captured=page.Captured;
            var pending=state.Active;
            await At(120);
            Check(state.Dozing && state.Active==pending && app.Art.Air.View(pending)!=null && page.Captured==captured,"Unanswered bubble sleeps without sampling behind it");

            Begin(new ClassPage{Blank=true,HasStudyTitle=true},false);
            Check(state.CanAnswer(pending),"Same bubble is answerable after waking");
            // Let the wake animation finish, then capture the first unobstructed page.
            await At(1.3);await At(2.2);http.Delay=new TaskCompletionSource<bool>();
            app.ApplyAction(ActionId.Ask);await At(3);
            Check(app.BusyQuestion,"Cloud request pending at inactivity test");
            await At(120);
            http.Delay.SetResult(true);await Task.Delay(60);
            Check(state.Dozing && !app.BusyQuestion && state.Bubbles.Single()==pending && app.WindowNotes.Frame==null,
                "Automatic sleep cancels requests and ignores a late cloud answer");

            app.Close();
            started=clock;
            app=new BuddyWindow(true,options,View,()=>clock-started,()=>clock,new OpenAiReader(new HttpClient(http)));
            app.InitializeTestStage();state=app.State;
            app.StartStudy(Mode.Demo);app.ApplyAction(ActionId.Ask);await At(1);
            await At(119);app.StartTestVoice();await At(120);
            Check(state.Phase==Phase.Listening,"Do not interrupt an explanation at the old idle deadline");
            state.Release(true,clock);await At(121);await At(122);
            Check(state.Live,"Answering resets inactivity");
            app.Art.Menu=true;await At(240);
            Check(state.Dozing && !app.Art.Menu,"An idle demo sleeps even with the menu open");
            app.Close();
        }
    }
}
