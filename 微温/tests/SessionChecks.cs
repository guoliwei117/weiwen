using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Drawing=System.Drawing;

namespace WeiWen
{
    internal sealed partial class BuddyWindow
    {
        internal void InitializeTestStage()
        {
            Art=Scene.Art=new StageArt(State,Config,new Point(MiddleX,Ground),new Rect(0,0,Width,Height));
            Art.Update(Now,true);
        }
        internal int LessonCount=>lesson.Count;
        internal int SavedCount=>saved.Count;
        internal double VerifiedTime=>confirmed;
        internal void ListenWithoutMic(){lastVoice=Now;State.Listen(Now);}
        internal bool BusyFrame=>scan!=null;
        internal bool BusyQuestion=>request!=null;
        internal ReadingMemory WindowNotes=>memory;
        internal void StartTestVoice()
        {
            if(!Isolated)throw new InvalidOperationException("Voice test requires an isolated window");
            BeginVoice();
        }
    }

    // Drive the real dispatcher, guard, state machine, worker OCR, request and response paths.
    // Only the clock, foreground window, microphone and HTTP transport are simulated.
    internal static partial class Checks
    {
        sealed class ClassPage : IReadingSurface
        {
            public Drawing.Rectangle Bounds=>new Drawing.Rectangle(0,0,1100,600);
            public bool HasStudyTitle {get;set;}
            public bool Same(IReadingSurface x)=>x==this;
            public bool LongLecture;
            public bool Current=true,Moving,Private,Blank,NewSlide,Other,Teaching;
            static readonly string[] subjects={"学习者","研究员","观察者","实验组","参与者","被试者","志愿者","阅读者","设计师","研讨班"};
            static readonly string[] actions={"回忆具体细节","描述实验过程","分析因果关系","比较不同方案","列举生活实例","判断答案正误","阅读背景材料","解释工作原理","评估理解程度","预测实验结果"};
            public bool StillCurrent()=>Current;
            public int Captured;
            public Snapshot Last;
            public Snapshot Read(Drawing.Rectangle self,bool keepImage)
            {
                ++Captured;
                using(var frame=new Drawing.Bitmap(1100,600))
                using(var g=Drawing.Graphics.FromImage(frame))
                using(var f=new Drawing.Font("Microsoft YaHei",23))
                {
                    g.Clear(NewSlide?Drawing.Color.FromArgb(102,99,127):Drawing.Color.FromArgb(38,41,62));
                    if(!Blank)g.DrawString(Private?"验证码 129651":Other?"光合作用":"解释深度错觉",f,Drawing.Brushes.White,107,68);
                    if(Teaching)g.DrawString(subjects[Captured%10]+"正在"+actions[(Captured+Captured/10)%10],f,Drawing.Brushes.White,80,121);
                    // Vary both clauses so the repeated-caption filter sees a genuinely advancing lecture.
                    if(Teaching && LongLecture)
                    using(var heading=new Drawing.Font("Microsoft YaHei",32))
                        g.DrawString(actions[Captured/10%10]+"之后再"+actions[Captured%10],heading,Drawing.Brushes.White,120,260);
                    if(Moving) g.FillEllipse(Drawing.Brushes.Coral,43+Captured*42%740,169,204,208);
                    if(!Blank)g.DrawString(Other?"植物利用光能把水和二氧化碳转化为有机物。":"一讲给别人听，就发现自己没懂。",f,Drawing.Brushes.White,313,481);
                    return Last=Snapshot.FromBitmap(frame,true,keepImage);
                }
            }
        }
        static void SessionChecks()
        {
            var loop=new DispatcherFrame();
            Exception failure=null;
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(async ()=>
            {
                try
                {
                    await ObserveChecks();
                    await AutoSleepChecks();
                    if(LocalOcr.Languages().Contains("zh"))await SimulateSession();
                    else Report("Skipped local Chinese session checks, no Chinese OCR.");
                }
                catch(Exception e){failure=e;}
                finally{loop.Continue=false;}
            }));
            Dispatcher.PushFrame(loop);
            if(failure!=null)throw new InvalidOperationException("Session flow",failure);
        }
        static async Task SimulateSession()
        {
            double clock=0;
            var page=new ClassPage{Moving=true,Teaching=true};
            bool excluded=false,whole=false,idle=false;
            IReadingSurface View(bool all,out string reason)
            {
                whole=all;reason=excluded?"已暂停 · 隐私窗口":null;
                return excluded?null:page;
            }
            var op=new Preferences{Source=Mode.Local,Interval=180,Scale=1.0};
            var transport=new FakeHandler();
            var app=new BuddyWindow(false,op,View,()=>idle?999:0,()=>clock,new OpenAiReader(new HttpClient(transport)));
            var s=app.State;
            app.InitializeTestStage();
            async Task Next(double dt=.375,bool wait=true)
            {
                clock+=dt;app.Tick();
                var sw=Stopwatch.StartNew();
                while(app.BusyFrame||wait&&app.BusyQuestion)
                {
                    if(sw.Elapsed.TotalSeconds>8)throw new TimeoutException("Session pipeline");
                    await Task.Delay(8);
                }
            }
            async Task Step(int count)
            {
                for(int i=0;i<count;i++)await Next();
            }
            void DismissAndSleep()
            {
                s.Finish(clock,false);
                app.SleepNow();
            }
            await Step(3);
            Check(page.Captured==0 && s.Dozing,"No capture on a sleeping desktop");
            app.WakeNow();
            await Step(10);
            Check(page.Captured>=1 && !whole && s.Phase==Phase.Reading && !s.Paused,"Wake -> foreground -> real local OCR -> heating");
            var initial=page.Last;
            int previous=page.Captured;
            app.Art.Menu=true;await Step(7);app.Art.Menu=false;
            Check(page.Captured==previous && s.Paused,"Control menu pauses captures");
            await Step(1);
            excluded=true;await Step(3);
            Check(s.Paused && app.WindowNotes.Samples==0 && initial.Pattern.All(v=>v==0),"Private surface discards old context");
            excluded=false;
            for(int n=0;n<520 && s.Question==null;n++)await Next();
            Report($"INFO  simulated session {s.Phase} {s.Progress:F2}, motion={app.WindowNotes.SeenMotion(clock)} changes={app.WindowNotes.Shifts}, frames={page.Captured}, HTTP {transport.Calls}, topic={app.WindowNotes.Notes(clock)}, q={s.Question?.Text}");
            Check(s.Phase==Phase.Asking && s.Question.Text.Contains("解释") && app.WindowNotes.SeenMotion(clock) &&
                transport.Calls==0 && page.Last.Png.Length==0,"A moving local lecture produces a question automatically, with zero HTTP and no retained PNG");
            int times=page.Captured;
            await Step(10);app.ListenWithoutMic();await Step(6);s.Release(true,clock);await Step(2);
            Check(page.Captured==times && s.Phase==Phase.Dissolving && s.Acknowledged,"No capture during hover, explanation or dissipation");
            await Step(6);
            Check(page.Captured>times && s.Phase==Phase.Reading && s.Heat<.32,"Companion resumes and cools down after a response");
            app.SleepNow();
            int prior=app.SavedCount;
            page=new ClassPage{Other=true};app.WakeNow();await Step(12);
            Check(prior==1 && app.LessonCount==0 && app.SavedCount==1 && s.Elapsed<6,"Different material starts separately");
            app.SleepNow();page=new ClassPage();app.WakeNow();await Step(12);
            Check(app.LessonCount>0 && app.SavedCount==1 && s.Turn==1,"Returning to the first lesson restores its local question sequence");
            app.ApplyAction(ActionId.EndStudy);
            Check(s.Dozing && app.SavedCount==0 && app.LessonCount==0 && s.Bubbles.Count==0,"End study forgets all courses");
            page=new ClassPage();app.WakeNow();await Step(40);
            double stopped=s.Elapsed;
            await Step(300);
            Check(s.Live && s.Paused && stopped<=10.5 && s.Elapsed==stopped && s.Question==null,
                "Static study material with user input waits without another automatic question");
            page.Teaching=true;await Step(16);
            Check(!s.Paused && s.Elapsed>stopped,"New lesson text resumes the paused clock");
            app.EndStudy();
            op.Source=Mode.Cloud;op.WholeDesktop=true;op.ApiKey="test-only";op.Model=OpenAiReader.Presets[1];
            page=new ClassPage{Teaching=true,LongLecture=true};idle=true;
            app.WakeNow();await Step(11);
            Check(whole && page.Captured>0 && transport.Calls==0,"All desktop option reads locally before any request");
            await Step(460);
            Report($"INFO  timed cloud lecture {s.Phase}, elapsed={s.Elapsed}, calls={transport.Calls}, notes={app.LessonCount}, samples={app.WindowNotes.Samples}, paused={s.Paused}, status={app.Art.ScreenStatus}");
            Check(s.Phase==Phase.Reading && s.Elapsed>=170 && s.Elapsed<180 && transport.Calls==3 &&
                transport.Body.Contains("仅观察") && transport.Body.Contains("gpt-6.2-sol") && app.LessonCount==3,
                "A changing lesson stays awake and rejects premature model questions");
            for(int n=0;n<45 && s.Question==null;n++)await Next();
            Check(s.Phase==Phase.Asking && transport.Calls==4 && transport.Body.Contains("熟悉不代表理解") && transport.Body.Contains("解释深度错觉") &&
                transport.Body.Contains(op.Model) && transport.Body.Split(new[]{"data:image/png;base64"},StringSplitOptions.None).Length>2,
                "Three semantic checks then a question with the configured model and changing slides");
            Check(transport.Body.Contains("回看帧，距本次唤醒") && transport.Body.Contains("当前帧，距本次唤醒"),
                "Scheduled real OCR question has rolling visual history across three observation requests");
            var old=page.Last;
            DismissAndSleep();await Step(11);
            Check(old.Png.Length>0&&old.Png.All(v=>v==0)&&app.WindowNotes.Frame==null&&app.LessonCount==0&&app.SavedCount==1&&transport.Calls==4,"Sleep clears frames and keeps compact notes");
            op.TextOnly=true;page=new ClassPage();idle=false;
            transport.Payload=Reply("这种错觉还有别的例子吗？");
            app.WakeNow();await Step(9);
            app.ApplyAction(ActionId.Ask);await Next();
            Check(s.Question!=null && transport.Calls==5 && !transport.Body.Contains("input_image") &&
                transport.Body.Contains("解释深度错觉") && transport.Body.Contains("熟悉不代表理解") &&
                transport.Body.Contains("为什么解释时才会发现自己卡住了呢") && page.Last.Png.Length==0,
                "Matching OCR restores summary and previous questions without an extra request or image");
            DismissAndSleep();page=new ClassPage{Private=true};app.WakeNow();await Step(16);
            Report($"INFO  synthetic privacy screen {s.Paused}, hidden={app.WindowNotes.Hidden}, HTTP={transport.Calls} text={app.WindowNotes.Current.Page}");
            Check(s.Paused && app.WindowNotes.Hidden && app.LessonCount==0 && app.SavedCount==1 && transport.Calls==5,"Sensitive text stops the question clock before a request");
            app.SleepNow();page=new ClassPage{Other=true};app.WakeNow();await Step(8);
            transport.Delay=new TaskCompletionSource<bool>();
            app.ApplyAction(ActionId.Ask);await Next(.375,false);
            Check(transport.Calls==6 && app.BusyQuestion && app.SavedCount==1 &&
                !transport.Body.Contains("熟悉不代表理解") && !transport.Body.Contains("解释深度错觉"),
                "Different material sends no previous history to the cloud");
            page.Current=false;page=new ClassPage();await Next(.375,false);
            transport.Delay.SetResult(true);
            await Task.Delay(80);
            Check(s.Question==null&&s.Phase==Phase.Reading&&!app.BusyQuestion&&app.WindowNotes.Samples==0,"Switching pages drops a late response");
            app.EndStudy();transport.Delay=null;page=new ClassPage{Teaching=true};
            op.Model="custom-question";app.WakeNow();
            await Step(50);
            double verified=app.VerifiedTime;
            Check(verified>=15 && verified<16 && app.LessonCount==1 && transport.Body.Contains("gpt-6.2-sol") &&
                !transport.Body.Contains("input_image"),"Use Sol for semantic judgment even with a custom question model");
            app.SleepNow();await Step(12);app.WakeNow();await Step(9);
            Check(app.VerifiedTime==verified && s.Elapsed>=verified && s.Elapsed<verified+4 && transport.Calls==7,
                "Same topic restores only confirmed time, excluding sleep");
            transport.Payload=Reply("我能现在提问吗？",learning:false,summary:"不能保留的记录");
            for(int n=0;n<135 && transport.Calls<8;n++)await Next();
            Check(s.Paused && s.Question==null && s.Elapsed==verified && app.LessonCount==1,
                "Rejected segment rolls back to the last accepted time and never asks");
            excluded=true;await Step(40);
            Check(s.Elapsed==verified && app.LessonCount==1 && app.WindowNotes.Frame==null,
                "Private window pauses without losing accepted lesson notes");
            transport.Payload=Reply("能换个说法讲给我听吗？");
            excluded=false;page=new ClassPage{Teaching=true,LongLecture=true};
            for(int n=0;n<530 && s.Question==null;n++)await Next();
            Check(s.Phase==Phase.Asking && s.Elapsed>=180 && transport.Body.Contains("熟悉不代表理解") &&
                !transport.Body.Contains("不能保留的记录") && transport.Body.Contains("custom-question"),
                "Question only after 180 effective seconds, with accepted history across windows");
            s.Finish(clock,true);
            await Step(53);
            Check(s.Phase==Phase.Reading && s.Elapsed<21 && transport.Body.Contains("能换个说法讲给我听吗"),
                "A new interval starts at zero and carries earlier questions");
            app.EndStudy();
            op.Interval=Session.DynamicInterval;op.Model=OpenAiReader.DefaultModel;
            app.State.Interval=op.Interval;
            transport.Payload=Reply("能举一个你自己的例子吗？",timing:"boundary");
            page=new ClassPage{Teaching=true,LongLecture=true};app.WakeNow();
            await Step(155);
            Check(s.Phase==Phase.Reading && s.Elapsed<60 && s.Elapsed>53 && app.LessonCount==1,
                "Dynamic clock ignores a boundary during the first minute");
            for(int n=0;n<16 && s.Active==null;n++)await Next();
            Report($"INFO  adaptive question {s.Phase}, elapsed={s.Elapsed}, lesson={app.LessonCount}, status={app.Art.ScreenStatus}");
            Check(s.Phase==Phase.Asking && s.Elapsed>=60 && s.Elapsed<64 && transport.Body.Contains("动态共学"),
                "Sol may interrupt at a complete concept before three minutes");
            app.EndStudy();
            transport.Payload=Reply("我能现在就打断吗？",timing:"wait");
            page=new ClassPage{Teaching=true,LongLecture=true};app.WakeNow();await Step(501);
            Check(s.Phase==Phase.Reading && s.Elapsed>180 && app.VerifiedTime>=180,
                "A developing explanation continues past three minutes, even if the model supplied a question");
            transport.Payload=Reply("这一步和前面的例子有什么关系？",timing:"review");
            for(int n=0;n<170 && s.Question==null;n++)await Next();
            Check(s.Phase==Phase.Asking && s.Elapsed>=240 && s.Question.Text.Contains("前面的例子"),
                "Wait for a later review opportunity after an unfinished argument");
            app.EndStudy();
            transport.Payload=Reply("这里还没讲完吗？",timing:"wait");
            page=new ClassPage{Teaching=true,LongLecture=true};app.WakeNow();await Step(228);
            Check(s.Phase==Phase.Reading && s.Elapsed>80 && app.LessonCount==2,"No interruption during a continuing argument");
            transport.Payload=Reply("刚才那个例子是怎么说明这个原理的？");
            page.NewSlide=true;
            // Observe the publication itself. By the end of the old fixed wait
            // the question may already be floating over the next segment.
            for(int n=0;n<22 && s.Active==null;n++)await Next();
            Report($"INFO  slide change at {s.Elapsed:F2}s, phase {s.Phase}, visible {s.Bubbles.Count}");
            Check(s.Phase==Phase.Asking && s.Elapsed>80 && s.Elapsed<95,
                "A settled slide transition triggers a fresh decision between minute checks");
            DismissAndSleep();
            page=new ClassPage();op.Source=Mode.Local;app.WakeNow();await Step(10);
            app.ApplyAction(ActionId.Ask);await Next();
            var pending=s.Active;
            await Step(24);
            Check(s.Phase==Phase.Reading && s.Active==pending && s.Paused && s.Elapsed<1 && app.WindowNotes.LastAt>pending.Born,
                "Unchanged local material cannot start another automatic question");
            app.ApplyAction(ActionId.Ask);await Next();
            Check(s.Bubbles.Count==2 && s.Fusion!=null,"Two real OCR questions from the same lesson propose a fusion");
            app.Art.Over=ActionId.Talk;await Step(17);
            Check(!s.Merging && s.Bubbles.Count==2 && app.Art.Air.Orb.Expanded>.98,"Hover prevents early fusion and expands just one question");
            app.Art.Over=ActionId.None;await Step(25);
            Check(s.Bubbles.Count==1 && s.Active.Joined && s.Question.Text.Contains("选对答案"),
                "Releasing hover completes the local fusion without a third question");
            DismissAndSleep();page=new ClassPage();op.Source=Mode.Cloud;app.WakeNow();await Step(10);
            int before=transport.Calls;
            transport.Payload=Reply("为什么要控制光照呀？");
            app.ApplyAction(ActionId.Ask);await Next();await Step(24);
            int sourceId=s.Active.Id;
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            string merged="只想看光照的影响，为什么要控制温度呀？";
            string payload=json.Serialize(new {is_learning=true,timing="boundary",topic="光照实验",summary="光照和温度的影响",
                ask=true,kind="what_if",question="如果温度不同，结果会变吗？",merge_first=sourceId,merge_second=0,
                merge_kind="cause",merge_question=merged});
            transport.Payload=json.Serialize(new {status="completed",output=new[]{
                new {type="message",content=new[]{new {type="output_text",text=payload}}}}});
            app.ApplyAction(ActionId.Ask);await Next();await Step(20);
            Check(s.Active.Joined && s.Question.Text==merged && transport.Calls==before+2 &&
                transport.Body.Contains("merge_question") && !transport.Body.Contains("input_image"),
                "Two simulated text-only requests produce the suggested rewrite without a third call");
            app.SleepNow();app.Close();
        }
    }
}
