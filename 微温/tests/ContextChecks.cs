using System;
using System.Linq;
using System.Windows;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void ContextChecks()
        {
            var lesson=new Lesson();
            var json=new JavaScriptSerializer();
            StudyResult Segment(string disposition,string question="",string alt="")
            {
                var data=new {is_learning=true,timing="boundary",topic="对照组",summary="区分自然好转与药物的作用",
                    stage="案例",understanding="好转可能与药物无关",gap="好转能说明药物有效吗",
                    disposition,ask=true,question,kind="cause",alt_question=alt,alt_kind="cause"};
                return OpenAiReader.Parse(json.Serialize(new {status="completed",output=new[]{new {type="message",
                    content=new[]{new {type="output_text",text=json.Serialize(data)}}}}}));
            }
            var hold=Segment("hold","药物有效吗？");
            lesson.Observe(hold);
            Check(lesson.Choose(hold)==null && lesson.Context().Contains("好转能说明"),"Hold a gap across observations without a question");
            var ready=Segment("ready","药物为什么会起作用呀？","可吃了药就好转了，还不能说明药物有效吗？");
            Check(lesson.Choose(ready)==ready.Alternative,"Prefer a concrete misconception over a generic cause");
            lesson.Asked(ready.Alternative);
            Check(lesson.Choose(ready)==null && lesson.Choose(Segment("ready","我该去哪里买电影票呢？"))==null,"Suppress repeats and unrelated alternatives");
            var resolved=Segment("resolved","药物有效吗？");
            lesson.Observe(resolved);
            Check(lesson.Choose(resolved)==null && lesson.Gap=="" && lesson.Context().Contains("好转可能"),"Later explanation clears pending doubt and keeps understanding");
            for(int i=0;i<21;i++)lesson.Teach("对照组","听懂第"+i+"次");
            var restored=new Lesson();
            restored.Load(new Entry{Taught=lesson.Teachings(),Understanding=lesson.Understanding,Stage=lesson.Stage});
            var body=OpenAiReader.Build(null,Kind.Cause,restored.Context(),"fixture","课件",true,0);
            Check(restored.Teachings().Length==20 && !body.Contains("听懂第0次") && body.Contains("听懂第20次") &&
                body.Contains("好转可能") && body.Contains("alt_question") && !body.Contains("优先采用"),"Bounded shared memory enters the next active prompt without a forced kind");
            restored.Clear();
            Check(!restored.Context().Contains("听懂第"),"Reset clears personal teaching context");
            var definition="光合作用是指绿色植物利用光能合成有机物的过程。";
            Check(Prompts.FromText(definition,Kind.Cause,0)==null && Prompts.Select(definition,0)?.Kind==Kind.Example,
                "A definition alone never forces a cause");
            string illusion="解释深度错觉\n一讲给别人听，就发现自己没懂。";
            var first=Prompts.Select(illusion,0);
            var second=Prompts.Select(illusion,1,t=>t==first.Text);
            Check(first.Kind==Kind.Cause && second.Kind==Kind.WhatIf,"A concrete alternative remains available for the illusion example");
            string cause="信息过多会导致注意力分散。";
            var memory=new ReadingMemory();
            memory.FollowLocal(cause);
            Check(memory.Curious && memory.FollowLocal("注意力分散，这是因为要同时处理很多内容。") && !memory.Curious,
                "Local explicit explanation clears a related doubt");
            using(var image=new System.Drawing.Bitmap(80,60))
            {
                memory.Add(Snapshot.FromBitmap(image),new Reading("光合作用的基本原理"),0);
                memory.Add(Snapshot.FromBitmap(image),new Reading("自然界中的绿色植物"),750);
                Check(memory.Notes(750).Contains("光合作用") && !memory.Notes(1201).Contains("光合作用"),
                    "OCR survives minute 12 and expires beyond minute 20");
                memory.Clear();
            }
            var state=new Session();state.Begin(Mode.Cloud,0);state.SetPause(false,0);
            var art=new StageArt(state,new Preferences(),new Point(700,460),new Rect(0,0,960,600));
            art.Puzzled=true;art.Update(2,true);double focus=art.LastPose.Focus;
            art.Puzzled=false;art.RealizedAt=2;art.Update(2.32,true);
            Check(focus>.3 && art.LastPose.Focus<.1 && art.LastPose.Nodding>.5,"Pending gap gathers heat and resolution nods");
        }
    }
}
