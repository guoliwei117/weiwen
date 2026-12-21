using System;
using System.Collections.Generic;
using System.Linq;

namespace WeiWen
{
    internal sealed class StudyResult
    {
        public bool Learning;
        public string Timing="wait";
        public bool CanInterrupt(double seconds)=>Learning && Question!=null && seconds>=Session.EarliestOpportunity &&
            (Timing=="boundary" || Timing=="review" && seconds>=Session.ReviewTarget);
        public string Topic="",Summary="";
        public Question Question;
        public MergeSuggestion Merge;
    }

    // A request takes ownership of its own image bytes. The next segment can collect
    // frames during HTTP without sharing mutable arrays with the serializer.
    internal sealed class LessonImages : IDisposable
    {
        internal sealed class Image
        {
            public byte[] Bytes;
            public double At,Novelty;
            public int Weight;
            public void Erase()=>Array.Clear(Bytes,0,Bytes.Length);
        }
        internal readonly List<Image> Items=new List<Image>();
        const int Budget=6*1024*1024;
        int used;
        public void Add(Snapshot snapshot,double at,double novelty)
        {
            if(snapshot.Png.Length==0)return;
            var item=new Image{At=at,Bytes=(byte[])snapshot.Png.Clone(),Novelty=novelty,
                Weight=Math.Max(snapshot.Png.Length,Math.Max(98304,Math.Min(1280*720,snapshot.PixelWidth*snapshot.PixelHeight)/2))};
            Items.Add(item);
            used+=item.Weight;
            // Preserve both endpoints. When motion fills the budget, drop redundant
            // neighbors first, favoring large scene changes and temporal coverage.
            while(used>Budget && Items.Count>2)
            {
                int remove=1;
                double minimum=double.MaxValue;
                for(int i=1;i<Items.Count-1;i++)
                {
                    double value=(Items[i+1].At-Items[i-1].At)*(.1+Items[i].Novelty);
                    if(value<minimum){minimum=value;remove=i;}
                }
                used-=Items[remove].Weight;
                Items[remove].Erase();
                Items.RemoveAt(remove);
            }
        }
        public void Dispose()
        {
            foreach(var item in Items)item.Erase();
            Items.Clear();used=0;
        }
    }

    // Lives from wake to sleep. Keep every approved segment locally as text.
    // A bounded prompt carries the opening, the course progression and recent details.
    internal sealed class Lesson
    {
        readonly List<string> sections=new List<string>(),questions=new List<string>();
        public int Count=>sections.Count;
        public bool Asked(string question)=>questions.Contains(question);
        public void Asked(Question question)=>questions.Add(question.Text);
        public void Clear(){sections.Clear();questions.Clear();}
        public static string Stamp(double time)=>string.Format("{0:00}:{1:00}",(int)time/60,(int)time%60);
        public static string Excerpt(string text,int limit)
        {
            if(text.Length<=limit)return text;
            int part=(limit-4)/3;
            return text.Substring(0,part)+" …"+text.Substring((text.Length-part)/2,part)+" …"+text.Substring(text.Length-part);
        }
        public void Remember(double seconds,string topic,string summary,string notes)
        {
            string entry=(topic+" "+summary).Trim();
            if(string.IsNullOrEmpty(entry))entry=notes;
            if(string.IsNullOrWhiteSpace(entry))return;
            sections.Add(Stamp(seconds)+" "+Excerpt(entry,420));
        }
        public string Context()
        {
            // Keep complete text for typical lessons. Compress older sections before
            // shortening the most recent ones, never just truncate the opening.
            int old=Math.Max(0,sections.Count-10);
            int length=old==0?420:Math.Max(32,Math.Min(420,12000/old));
            int stride=Math.Max(1,(int)Math.Ceiling(old/375.0));
            var keep=new List<string>();
            for(int i=0;i<old;i+=stride)keep.Add(Excerpt(sections[i],length));
            keep.AddRange(sections.Skip(old));
            return string.Join("\n",keep)+"\n已问过的问题（也包括跳过的）\n"+
                string.Join("\n",questions.Skip(Math.Max(0,questions.Count-32)));
        }
    }
}
