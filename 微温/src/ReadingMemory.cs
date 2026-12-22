using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WeiWen
{
    internal sealed class Reading
    {
        public readonly string Page, Captions;
        public readonly bool Sensitive,StudyContent;
        // A readable toolbar or thumbnail alone does not indicate a lesson.
        static readonly Regex Lesson=new Regex(
            @"公开课|课程|课堂|课件|讲义|教程|教学|讲座|论文|教科书|第[零一二三四五六七八九十百\d]+[章讲节课]|\b(?:lecture|lesson|tutorial|textbook|course|chapter|mooc)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Explanation=new Regex(
            @"是指|指的是|定义为|意味着|因为|因此|导致|举例|例如|为什么|对照组|[\u4e00-\u9fff]{2}(?:定律|定理|理论|错觉|效应|作用|原理|机制|实验|算法|公式)|\b(?:refers to|defined as|theorem|because|therefore|for example)\b",
            RegexOptions.IgnoreCase);
        public static bool IsStudyTitle(string title)=>Lesson.IsMatch(title) ||
            Regex.IsMatch(title,@"\.(?:pdf|pptx?|epub)\b",RegexOptions.IgnoreCase);
        static bool Passage(string line,bool subtitle)
        {
            // Allow article text and captions even when there is no explicit course title.
            int han=Regex.Matches(line,@"[\u4e00-\u9fff]").Count;
            return han>=(subtitle?10:20) || (han>=9 && Regex.IsMatch(line,@"[，。？！；]")) ||
                Regex.Matches(line,@"\b[A-Za-z]+\b").Count>=(subtitle?5:7);
        }
        static readonly Regex Risk=new Regex(@"验证码|验证.{0,4}[0-9oilsb]{4,8}|短信码|verificationcode|one[- ]?time(?:code|password)|动态口令|身份验证器|一次性密码|收款账户|银行卡号|信用卡号|支付密码|私钥|助记词|输入密码|密码登录|[a-z0-9_.-]+@[a-z0-9.-]+\.(com|cn|org|edu|io)|(?:sk|rk|ghp)[-_][A-Za-z0-9_-]{12,}|(?<!\d)\d{11,19}(?!\d)|password\s*[:=]|api[ _-]?key\s*[:=]|access[ _-]?token\s*[:=]", RegexOptions.IgnoreCase);
        static readonly Regex Interface=new Regex(@"^(?:喜欢|关注|播放|评论|收藏|投币|弹幕|转发|点赞|倍速|高清|下载|放映|展开|全屏|退出全屏|哔哩哔哩|下一页|上一页|关闭|Microsoft Edge|登录|在线|Bilibili|YouTube|分享|视频|更多|设置|帮助|稍后再看|播放列表|搜索|字幕|赞|录制|一键三连|文件|编辑|视图|主页|我的|推荐|简介)$|(?:https?://|www\.|\.com/|按住气泡|右键设置|本机共读|桌面共读|云端共读|按住和我说|按住说话|试一题|收起评论|发个弹幕|发送弹幕|点赞投币|打开客户端|一键三连|进入全屏|可见范围|跳过广告|正在观看)",RegexOptions.IgnoreCase);
        public Reading(string page,string captions="")
        {
            string all=string.Join("\n",(page??"").Split('\n').Select(Prompts.Prepare));
            // Windows OCR may split one Han character into its individual radicals.
            string check=Regex.Replace(all+"\n"+(captions??""),@"[ \t\u3000]+","")
                .Replace("讠正","证").Replace("言正","证").Replace("石马","码")
                .Replace("宀必","密");
            Sensitive=Risk.IsMatch(check);
            Page=Sensitive?"":Clean(all); Captions=Sensitive?"":Clean(captions);
            var visible=Page+"\n"+Captions;
            StudyContent=Lesson.IsMatch(visible) || Explanation.IsMatch(visible) ||
                Captions.Split('\n').Any(line=>Passage(line,true)) || Page.Split('\n').Any(line=>Passage(line,false));
        }
        static string Clean(string text)
        {
            return string.Join("\n",(text??"").Split('\n').Select(Prompts.Prepare)
                .Where(l=>l.Length>=3 && !Interface.IsMatch(l) && !Risk.IsMatch(l) &&
                    Regex.Matches(l,@"[\u4e00-\u9fffA-Za-z]").Count>=3)
                .Distinct().Take(55));
        }
        public bool Useful=>Page.Length>=6 || Captions.Length>=6;
        public static readonly Reading Empty=new Reading("");
    }

    // A bounded, per-window memory; the newest snapshot replaces and clears its predecessor.
    // Continuous video is allowed to change. There is no "both frames must match" gate.
    internal sealed class ReadingMemory
    {
        sealed class Line
        {
            public double At;public string Words;public bool Caption;
        }
        const double WindowSeconds=20*60;
        readonly List<Line> recent=new List<Line>();
        internal const double VisualSeconds=180;
        readonly LessonImages images=new LessonImages();
        public void ExpireImages(double now)
        {
            double cutoff=now-VisualSeconds;
            images.ExpireBefore(cutoff);
            if(Frame!=null && LastAt>=0 && LastAt<cutoff)
            {
                Array.Clear(Frame.Png,0,Frame.Png.Length);
                LastAt=-100;
            }
        }
        // UI thread owns the rolling cache. Only independent copies go to HTTP workers.
        public LessonImages RequestImages(bool include,double end,double segmentStart,bool asking)
        {
            ExpireImages(end);
            if(!include || Hidden)return new LessonImages();
            double from=asking?end-VisualSeconds:Math.Max(segmentStart,end-VisualSeconds);
            var result=images.CopyRange(from,end,segmentStart);
            // Static slides may have only an older identical keyframe. Include a fresh
            // sample so the model can distinguish the current screen from past slides.
            if(Frame!=null && LastAt>=0 && LastAt>=from && LastAt<=end &&
                (result.Items.Count==0 || result.Items.Last().At<segmentStart))
                result.Add(Frame,LastAt,1);
            return result;
        }
        public Snapshot Frame {get;private set;}
        public Reading Current {get;private set;}=Reading.Empty;
        public double LastAt {get;private set;}=-100;
        public double LastChange {get;private set;}=-100;
        public double LastBoundary {get;private set;}=-100;
        static readonly Regex Conclusion=new Regex(@"本节小结|总结一下|综上所述|由此可见|这就是|下[一个]+(?:节|章|知识点)|\b(?:in summary|to sum up|in conclusion|next chapter)\b", RegexOptions.IgnoreCase);
        public bool AtBoundary(double now,double since)=>LastBoundary>=since && now-LastBoundary<=22 &&
            now-LastChange>=1.2;
        public int Samples {get;private set;}
        public int Shifts {get;private set;}
        // Ignore player clocks, punctuation, repeated captions and small OCR jitter.
        readonly Queue<string> passages=new Queue<string>();
        static readonly Regex Noise=new Regex(@"[^一-龥a-z]+",RegexOptions.Compiled);
        double progressAt=double.NegativeInfinity;
        bool advanced;
        public bool Stalled(double now)=>Quiet || now-progressAt>=10;
        public bool MayAsk(double now)=>advanced && !Stalled(now);
        bool NewText(Reading notes)
        {
            bool changed=false;
            foreach(string line in (notes.Page+"\n"+notes.Captions).Split('\n'))
            {
                string s=Noise.Replace(line.ToLowerInvariant(),"");
                if(s.Length<6)continue;
                if(s.Length>180)s=s.Substring(0,180);
                bool similar=false;
                foreach(var old in passages)
                {
                    if(old.Contains(s)){similar=true;break;}
                    if(Math.Abs(s.Length-old.Length)>2)continue;
                    int different=0;
                    for(int i=0;i<Math.Min(old.Length,s.Length) && different<=2;i++)
                        if(old[i]!=s[i])different++;
                    if(different<=2){similar=true;break;}
                }
                if(similar)continue;
                passages.Enqueue(s);
                if(passages.Count>160)passages.Dequeue();
                changed=true;
            }
            return changed;
        }
        public int Asked {get;private set;}
        public bool EmptyResponse {get;private set;}
        public bool Hidden {get;private set;}
        public bool SeenMotion(double now)=>Shifts>=2 && now-LastChange<12;
        // Local OCR can only confirm explicit explanations. Never infer user confusion from a pause.
        string pendingCause="",pendingEffect="";
        public bool Curious=>pendingCause.Length>0;
        public bool FollowLocal(string material)
        {
            if(Hidden || string.IsNullOrWhiteSpace(material))return false;
            if(Curious && (material.Contains(pendingCause) || material.Contains(pendingEffect)) &&
                Regex.IsMatch(material,"原因是|这是因为|也就是说|具体来说|这是由于"))
            {
                resolvedCause=pendingCause;pendingCause=pendingEffect="";
                return true;
            }
            if(Curious && !material.Contains(pendingCause) && !material.Contains(pendingEffect))
                pendingCause=pendingEffect="";
            var link=Prompts.CauseLink(material.Replace('\n',' '));
            if(link.Success && link.Groups[1].Value!=resolvedCause)
            {
                pendingCause=link.Groups[1].Value;pendingEffect=link.Groups[2].Value;
            }
            return false;
        }
        string resolvedCause="";
        public void FinishTurn()
        {
            // Keep a difference signature and the page counters. A new turn needs fresh OCR.
            pendingCause=pendingEffect="";
            // Keep earlier keyframes for the next question, even across turns.
            if(Frame!=null)Array.Clear(Frame.Png,0,Frame.Png.Length);
            LastAt=-100;
        }
        public void Clear()
        {
            Frame?.Discard();
            images.Dispose();Frame=null;pendingCause=pendingEffect=resolvedCause="";Current=Reading.Empty;recent.Clear();Samples=Asked=Shifts=0;
            passages.Clear();advanced=false;progressAt=double.NegativeInfinity;
            LastAt=LastChange=LastBoundary=-100;EmptyResponse=false;Hidden=false;
        }
        public void Add(Snapshot frame, Reading notes,double now)
        {
            if(notes.Sensitive)
            {
                frame.Discard();Clear();Hidden=true;
                return;
            }
            ExpireImages(now);
            Hidden=false;
            double change=Frame==null?0:Snapshot.Difference(Frame.Pattern,frame.Pattern);
            bool newWords=notes.Captions.Length>=5 && notes.Captions!=Current.Captions;
            bool novel=(Frame==null || newWords || notes.Page!=Current.Page) && NewText(notes);
            // Large visual cuts can carry a diagram-only lesson in vision mode.
            bool visual=Frame!=null && frame.Png.Length>0 && !notes.Useful && !Current.Useful && change>.26;
            if(Frame==null)progressAt=now;
            else if(novel || visual)
            {
                advanced=true;progressAt=now;Asked=0;EmptyResponse=false;
            }
            // A small diagram or lecturer may move on an otherwise static slide.
            if(Frame!=null && (change>.014 || novel))
            {
                LastChange=now;Shifts++;
            }
            if(Frame!=null && (change>.34 || (newWords || notes.Page!=Current.Page) &&
                (change>.26 || Conclusion.IsMatch(notes.Captions+"\n"+notes.Page))))LastBoundary=now;
            if(Frame==null || LastAt<0 || images.Items.Count==0 || newWords || notes.Page!=Current.Page || change>.004 ||
                (frame.Png.Length>0 && !frame.Png.SequenceEqual(Frame.Png)))
                images.Add(frame,now,Math.Max(change,newWords?.35:0));
            Frame?.Discard();Frame=frame;Current=notes;
            Samples++; LastAt=now;
            recent.RemoveAll(x=>now-x.At>WindowSeconds);
            string topic=Prompts.Concept(notes.Page);
            var subtitles=notes.Captions.Split('\n');
            var passage=new List<string>();
            if(!string.IsNullOrEmpty(topic))passage.Add(topic);
            if(notes.Captions.Length>0)passage.AddRange(subtitles);
            if(notes.Captions.Length<6)passage.AddRange(notes.Page.Split('\n').Where(s=>s.Length>5).Take(3));
            foreach(string words in passage)
            {
                string line=words.Substring(0,Math.Min(words.Length,122));
                if(line.Length<3)continue;
                var last=recent.LastOrDefault(x=>x.Words==line);
                bool caption=subtitles.Contains(words);
                if(last!=null){last.At=now;last.Caption|=caption;continue;}
                recent.Add(new Line{Words=line,At=now,Caption=caption});
            }
            if(recent.Count>4096)recent.RemoveRange(0,recent.Count-4096);
        }
        public bool Ready(double now,Mode mode,bool textOnly)
        {
            return !Hidden && Frame!=null && now-LastAt<7.8 &&
                ((mode==Mode.Cloud && !textOnly) || Current.Useful || recent.Any(x=>now-x.At<18 && x.Words.Length>=5));
        }
        public bool Quiet=>Asked>=1 || EmptyResponse;
        public void Result(bool found){advanced=false;if(found)Asked++;else EmptyResponse=true;}
        public string Notes(double now,double since=double.NegativeInfinity)
        {
            var keep=recent.Where(x=>now-x.At<=WindowSeconds && x.At>=since).OrderBy(x=>x.At).Select(x=>x.Words).ToList();
            var full=string.Join("\n",keep);
            if(!SeenMotion(now)&&Current.Page.Length>full.Length)full=Current.Page;
            return Lesson.Excerpt(full,24000);
        }
        public Question AskLocal(double now,Kind kind,int turn,Func<string,bool> asked=null)
        {
            string notes=Notes(now,now-90);
            if(SeenMotion(now))
            {
                // In video, a persistent channel name or player title is not evidence for a concept.
                var spoken=string.Join("\n",recent.Where(x=>x.Caption&&now-x.At<=90).OrderBy(x=>x.At).Select(x=>x.Words));
                if(spoken.Length>5 && Prompts.Concept(spoken)!=null)
                {
                    var focused=Prompts.Select(spoken,turn,asked,resolvedCause);
                    if(focused!=null)return focused;
                }
                return Prompts.Select(notes,turn,asked,resolvedCause);
            }
            return Prompts.Select(Current.Page.Length>6?Current.Page:notes,turn,asked,resolvedCause);
        }
    }
}
