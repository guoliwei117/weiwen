using System;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void FusionChecks()
        {
            double t=0;
            var s=new Session();
            var lesson=new Lesson();
            s.Joined+=lesson.Asked;
            void Start(Mode mode=Mode.Local){s.Begin(mode,t);lesson.Clear();}
            void Run(double seconds)
            {
                int frames=(int)Math.Ceiling(seconds*25);
                for(int i=0;i<frames;i++)s.Advance(t+=.04);
            }
            Bubble Add(Kind kind,string topic,string text=null)
            {
                s.Hurry();t+=.1;
                if(!s.Advance(t) || !s.Present(new Question(kind,text??"能讲讲「"+topic+"」吗？"),s.Generation,t,topic))
                    throw new Exception("Unexpected rejection of bubble "+topic);
                return s.Active;
            }
            Start();
            var first=Add(Kind.Retell,"对照组");
            Run(5);
            Check(s.Phase==Phase.Reading && s.Active==first,"An unanswered question floats into the next lesson segment");
            var second=Add(Kind.Cause,"光照");
            Add(Kind.Example,"温度");Add(Kind.Retell,"蒸腾作用");Add(Kind.WhatIf,"向光性");
            var all=s.Bubbles.ToArray();
            s.Hurry();Run(12);
            Check(s.Full && s.Bubbles.Count==5 && s.Bubbles.SequenceEqual(all) &&
                !s.Present(new Question(Kind.Cause,"第六题？"),s.Generation,t) && !s.StartQuestion(t),
                "Five live questions, no sixth, no eviction");
            var art=new StageArt(s,new Preferences(),new Point(500,526),new Rect(0,0,1000,804));
            bool inside=true,picks=true,clear=true;
            double spacing=999;
            foreach(var scale in Preferences.Sizes)
            foreach(double x in new[]{145.0,683,1221})
            foreach(double y in new[]{268.0,643})
            {
                art=new StageArt(s,new Preferences{Scale=scale},new Point(x,y),new Rect(0,0,1366,768));
                art.Update(t,true);
                var bounds=art.Work;
                for(int i=0;i<5;i++)
                {
                    var b=all[i];var orb=art.Air.View(b);
                    inside&=bounds.Contains(orb.Box(2));picks&=art.Air.Pick(s,orb.Position)==b;
                    clear&=art.Pet.Hit(art.Model(orb.Position))==-2;
                    for(int j=i+1;j<5;j++)spacing=Math.Min(spacing,(orb.Position-art.Air.View(all[j]).Position).Length);
                }
                s.Select(all[4]);
                art.Over=ActionId.Talk;
                for(int j=0;j<9;j++)art.Air.UpdateBubbles(s,new Point(),art.Anchor,art.Work,t+=.08,true);
                inside&=bounds.Contains(art.Air.Orb.Box(4));
            }
            Report("INFO  five-bubble minimum centre spacing "+spacing.ToString("F1"));
            Check(inside && clear && spacing>86 && picks,"All five orbs stay reachable across 18 corner, centre and scale layouts");
            var screen=new Rect(0,0,1920,1080);
            var roaming=new BubbleArt();
            double left=screen.Right;
            for(int i=0;i<900;i++)
            {
                roaming.UpdateBubbles(s,new Point(1740,800),new Point(1740,960),screen,t+i*.08,false);
                foreach(var question in all)
                {
                    var mist=roaming.View(question);
                    left=Math.Min(left,mist.Position.X);
                    if(!screen.Contains(mist.Box(2)))throw new Exception("Drift clipped at work area");
                }
            }
            Check(left<screen.Width*.25,"Bubbles reach the far side of a wide screen while staying in bounds");
            s.Select(second);
            s.Listen(t);s.Select(first);s.Release(false,t+.2);
            Check(s.Active==second && s.Bubbles.Count==5,"Silent release and pointer drift keep the selected question");
            s.Listen(t);s.Release(true,t);Run(1.2);
            Check(!s.Bubbles.Contains(second) && s.Bubbles.Count==4 && s.Bubbles.Contains(first),
                "Answering only removes the chosen question");
            var sixth=Add(Kind.Example,"月相");
            Check(sixth.Slot==second.Slot && s.Full,"A free position is reused without moving its neighbours");
            s.Select(first);s.Finish(t,false);Run(1.2);
            Check(!s.Bubbles.Contains(first)&&s.Bubbles.Count==4&&!s.Acknowledged,"Skip affects one question");
            Start();
            var a=Add(Kind.Cause,"光照","为什么光照会改变生长速度呀？");
            var b2=Add(Kind.WhatIf,"温度","如果温度升高，结果会怎样呀？");
            QuestionFusion.Local(s,lesson,"光照\n温度\n生长速度",t);
            Check(s.Fusion==null,"Unrelated headings on the same screen do not merge");
            QuestionFusion.Local(s,lesson,"光照和温度都会影响生长速度。",t);
            Check(s.Fusion!=null && s.Fusion.Result.Text.Contains("光照") && s.Fusion.Result.Text.Contains("温度"),
                "A relation in the current sentence connects both concepts");
            s.Held=true;Run(7);s.Held=false;
            Check(!s.Merging && s.Bubbles.Count==2,"Reading a question defers fusion");
            s.Select(a);s.Listen(t);Run(7);s.Release(true,t);Run(1.2);
            Check(s.Fusion==null && s.Active==b2,"Answering a source cancels its pending fusion");
            Start();
            a=Add(Kind.Retell,"对照组","什么是对照组呀？");
            b2=Add(Kind.Example,"对照组","能举个对照组的例子吗？");
            QuestionFusion.Local(s,lesson,"刚刚开始讨论遗传变异",t);
            Check(s.Fusion==null,"Old questions need evidence from the current context");
            QuestionFusion.Local(s,lesson,"实验里要有对照组",t);Run(3.6);
            Check(s.Merging && s.Bubbles.Count==2 && !s.CanAnswer(a),"The two source orbs are locked only while blending");
            Run(1.7);
            Check(s.Bubbles.Count==1 && s.Active.Joined && s.Question.Text.Contains("对照组") &&
                lesson.Asked(s.Question.Text) && s.Question!=a.Question && s.Question!=b2.Question,
                "Two questions become one newly written, remembered question");
            Start(Mode.Cloud);
            a=Add(Kind.Cause,"光照","为什么要控制光照呀？");
            string candidates=QuestionFusion.Candidates(s,true);
            var body=OpenAiReader.Build(null,Kind.WhatIf,"","test","植物实验",true,0,null,candidates);
            Check(body.Contains("merge_first") && body.Contains(a.Question.Text) && !body.Contains("input_image"),
                "Cloud fusion uses the existing text-only request and live IDs");
            b2=Add(Kind.WhatIf,"温度","如果温度变了怎么办呀？");
            var json=new JavaScriptSerializer();
            StudyResult Read(int id,string combined)
            {
                string text=json.Serialize(new {is_learning=true,timing="boundary",topic="光照",summary="温度和光照影响植物",
                    ask=true,kind="what_if",question=b2.Question.Text,merge_first=id,merge_second=0,
                    merge_kind="cause",merge_question=combined});
                return OpenAiReader.Parse(json.Serialize(new {status="completed",output=new[]{
                    new {type="message",content=new[]{new {type="output_text",text}}}}}));
            }
            string joint="要研究光照的作用，为什么还得控制温度呀？";
            var stillTeaching=Read(a.Id,joint);
            stillTeaching.Timing="wait";
            Check(!QuestionFusion.Cloud(s,lesson,stillTeaching,b2,t),"No fusion in the middle of an explanation");
            Check(!QuestionFusion.Cloud(s,lesson,Read(999,joint),b2,t) &&
                !QuestionFusion.Cloud(s,lesson,Read(a.Id,"能告诉我密码吗？"),b2,t) &&
                !QuestionFusion.Cloud(s,lesson,Read(a.Id,"月相怎么变化的呢？"),b2,t),
                "Unknown IDs, unsafe suggestions and unsupported topics keep the originals");
            Check(QuestionFusion.Cloud(s,lesson,Read(a.Id,joint),b2,t),"Grounded cloud synthesis can join a new and an old question");
            Run(3.6);s.Sleep(t);Run(2);
            Check(s.Fusion==null && s.Active==b2 && s.Bubbles.SequenceEqual(new[]{a,b2}) && !s.CanAnswer(a),
                "Sleep cancels an in-flight fusion and keeps both original bubbles");
            s.Stir(t);Run(2);s.Begin(Mode.Cloud,t);
            Check(s.CanAnswer(a) && QuestionFusion.Candidates(s,true)=="" && !s.Propose(a,b2,new Question(Kind.Cause,joint),"",t),
                "Old bubbles survive a weak shake and wake without entering the new lesson");
            s.Select(a);s.Finish(t,true);s.Sleep(t);s.Begin(Mode.Local,t);
            Check(s.Bubbles.Single()==b2 && s.CanAnswer(b2),"Sleeping during dissolution keeps only the unanswered bubble");
            Start(Mode.Demo);
            for(int i=0;i<6;i++)
            {
                var q=Prompts.Demo(s.NextKind,s.Turn);
                Add(q.Kind,QuestionFusion.DemoTopic(s.Turn),q.Text);
                QuestionFusion.Demo(s,t);
                if(i==5)Check(s.Full && s.Fusion!=null,"Built-in demo reaches five with a valid pair");
                Run(5.6);
            }
            Check(s.Bubbles.Count==4 && s.Bubbles.Count(x=>x.Joined)==2,"Demo keeps unrelated questions alongside both blends");
            double now=0;
            var host=new BuddyWindow(true,new Preferences(),null,()=>0,()=>now,new OpenAiReader());
            host.InitializeTestStage();host.StartStudy(Mode.Demo);
            int maximum=0;bool firstJoin=false;
            for(int tick=1;tick<=446;tick++)
            {
                now=tick*.25;host.Tick();
                maximum=Math.Max(maximum,host.State.Bubbles.Count);
                if(now==32)firstJoin=host.State.Bubbles.Count==1 && host.State.Active.Joined;
            }
            Check(firstJoin && maximum==5 && host.State.Bubbles.Count==4 &&
                host.State.Bubbles.Count(x=>x.Joined)==2,"Automatic desktop demo reaches five and completes two blends with no manual input");
            var target=host.State.Bubbles[1];
            host.State.Select(target);host.Art.Over=ActionId.Talk;
            for(int i=0;i<9;i++){now+=.08;host.Tick();}
            Render.Paint(1000,804,1,host.Art.Paint);
            var button=host.Art.Air.Buttons.Single(x=>x.Id==ActionId.Skip);
            var hit=host.Art.At(button.Box.TopLeft+new Vector(10,8));
            host.ApplyAction(hit);host.Art.Over=ActionId.None;
            for(int i=0;i<14;i++){now+=.09;host.Tick();}
            Check(hit==ActionId.Skip && host.State.Bubbles.Count==3 && !host.State.Bubbles.Contains(target),
                "The visible skip control dismisses only its owning bubble");
            var retained=host.State.Active;
            host.Art.Over=ActionId.Talk;
            for(int i=0;i<10;i++){now+=.09;host.Tick();}
            host.SleepNow();
            Render.Paint(1000,804,1,host.Art.Paint);
            Check(host.State.Bubbles.Count==3 && host.Art.Air.View(retained).Expanded==0 &&
                host.Art.Air.InFlight && !host.Art.Air.Buttons.Any(x=>x.Id==ActionId.Skip),
                "Manual sleep closes controls and begins an inhale");
            for(int i=0;i<24;i++){now+=.07;host.Tick();}
            Render.Paint(1000,804,1,host.Art.Paint);
            Check(host.Art.Air.Stored && host.Art.Panel.IsEmpty && host.State.Bubbles.All(x=>host.Art.Air.View(x).Outside==0),
                "After inhaling no questions remain visible");
            host.Art.Over=ActionId.None;
            host.WakeNow();
            Check(host.Art.Air.InFlight && host.Art.Air.Pick(host.State,host.Art.Air.Mouth)==null,
                "Returning bubbles cannot be clicked in flight");
            for(int i=0;i<24;i++){now+=.07;host.Tick();}
            Check(host.Art.Air.Pick(host.State,host.Art.Air.View(retained).Position)==retained,
                "The retained question can be picked again after waking");
            host.ApplyAction(ActionId.Open);
            Render.Paint(1000,804,1,host.Art.Paint);
            now+=1.5;host.Tick();Render.Paint(1000,804,1,host.Art.Paint);
            var end=host.Art.Panel.TopLeft+new Vector(1,168);
            host.ApplyAction(host.Art.At(end));
            Check(host.State.Dozing && host.State.Bubbles.Count==0 && !host.Art.Menu,
                "End study menu button clears pending bubbles and stops reading");
            host.Close();
            var notes=new Lesson();
            for(int i=0;i<110;i++)
            {
                notes.Remember(i*60,"光合作用",new string((char)88,400),"");
                notes.Asked(new Question(Kind.Cause,"问题"+i+"？"));
            }
            notes.Compact();
            Check(notes.Count==30 && notes.Context().Length<15000 && notes.Asked("问题69？") && !notes.Asked("问题0？") &&
                notes.Match("光合作用的两个阶段","光合作用")>0 && notes.Match("解释深度错觉","解释深度错觉")==0,
                "Sleep bounds notes and question history and distinguishes unrelated material");
        }
    }
}
