using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WeiWen
{
    internal static class Prompts
    {
        static readonly string[][] Samples = {
            new [] {
                "我还是有点绕，什么叫「解释深度错觉」呀？",
                "我读着明明很熟，怎么一合上书就解释不出来了？",
                "如果只让我选出正确答案，我还能发现自己哪里没懂吗？",
                "我好像也有这种错觉。你有过一讲才发现没懂的经历吗？"
            },
            new [] {
                "对照组这三个字我认识，能换个说法讲给我听吗？",
                "只看这盆花长高了，还不能知道是光照帮的忙吗？",
                "如果两组除了光照，连温度也不一样，会怎么样呀？",
                "要是拿养花做例子，哪一盆算对照组呀？"
            }
        };
        public static Question Demo(Kind kind, int turn)
        {
            return new Question(kind, Samples[(turn/4)%Samples.Length][(int)kind]);
        }

        static readonly Regex HanSpaces = new Regex(@"(?<=[\p{IsCJKUnifiedIdeographs}])\s+(?=[\p{IsCJKUnifiedIdeographs}])", RegexOptions.Compiled);
        static readonly Regex PunctSpaces = new Regex(@"\s+([，。、？！：；”」）])|([“「（])\s+", RegexOptions.Compiled);
        static readonly Regex Bad = new Regex(@"密码|验证码|通行密钥|银行卡|信用卡|登录账号|access.token|api[ _-]?key|sk-[a-z0-9_-]{12,}|https?://|@\w+\.",RegexOptions.IgnoreCase);
        static readonly Regex Ui = new Regex(@"^(上一页|下一页|推荐程度|具体场景|目\s?录|^实验步骤$|更多|标题|作者|关闭|记录|编辑|下载|分享|设置|帮助|首页|本节|打开|显示|提交|保存|取消|选择|搜索|复制|右键|选项|开始|返回|刷新|参考文献|文件|第[零一二三四五六七八九十0-9]+[章页]|Copyright|Table of Contents|Abstract|Introduction|References|Page \d+)$", RegexOptions.IgnoreCase);
        internal static string Prepare(string line)
        {
            string s=HanSpaces.Replace(line.Trim(),"");
            s=PunctSpaces.Replace(s,"$1$2");
            s=Regex.Replace(s,@"^[#·•▪\s\d.\-、:：*]+","").Trim();
            return s;
        }
        static string ClipConcept(string s)
        {
            s=Regex.Replace(s.Trim(' ','：',':','“','”','「','」','《','》','。','、'),@"^(?:这里的|所谓的?|我们常说的|什么是|这就是|比如|例如|认识|了解|关于|浅谈|理解|今天我们来了解|名词解释|从前面提到的|第[一二三四五六七八九十0-9]+[节章]\s*)","");
            if(s.Length<2 || s.Length>24 || (s.Length>13 && Regex.IsMatch(s,@"[\u4e00-\u9fff]"))) return null;
            if(Ui.IsMatch(s)||Bad.IsMatch(s)||Regex.IsMatch(s,@"[|:：/？?。，！；、,<>…=\\()\[\]（）]|\d{7}|(?:我|我们|你|他们|可以|怎样|什么|如何|为什么|以及|这种|这个|不会|我们要|当|如果|有些|大多数|一个|然后|由于|进行|需要|通过|每当|因为|下列|如图|为了)|[的了呢吧呀]$")) return null;
            if(!Regex.IsMatch(s,@"[\u4e00-\u9fff]{2}|[A-Za-z]{3}")) return null;
            return s;
        }
        internal static string Concept(string input)
        {
            if(string.IsNullOrWhiteSpace(input)) return null;
            var lines=input.Split('\n').Take(100).Select(Prepare).Where(x=>x.Length>1 && x.Length<300 && !Bad.IsMatch(x)).ToList();
            var choices=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            string joined=string.Join(" ",lines);
            Action<string,double> add = (s,w) =>
            {
                var k=ClipConcept(s);
                if(k==null) return;
                int reps=Regex.Matches(joined,Regex.Escape(k),RegexOptions.IgnoreCase).Count;
                double score=w+Math.Min(3,reps-1)*1.19+(k.Length>=3 && k.Length<=8 ? 1:0);
                if(Regex.IsMatch(k,@"(?:效应|错觉|定律|反应|现象|理论|作用|机制|系统|模型|实验|对照组|法则|偏差|函数|变量|算法|循环|原理|结构|定理)$"))score+=4;
                if(Regex.IsMatch(k,@"(?:课堂|课程|第.+讲|频道|播放|教学|课件|课程视频|直播间|精选|目录|视频|课呈)$"))score-=8;
                double old;
                if(!choices.TryGetValue(k,out old)||old<score) choices[k]=score;
            };
            for(int i=0;i<lines.Count;i++)
            {
                var s=lines[i];
                var first=Math.Max(0,2.1-i*.5);
                foreach(Match m in Regex.Matches(s,"[「“《【\\\"]([^”」》】\\\"]{2,24})[”」》】\\\"]")) add(m.Groups[1].Value,8.5);
                foreach(Match m in Regex.Matches(s,@"(?:^|[。；，、：])\s*([^。，；：、]{2,18}?)(?:是指|是(?:一种|一个|指|当|把|由|用来|在)|指的是|被称为|又称|意味着|定义为|[:：]|\s*[(（][A-Za-z])")) add(m.Groups[1].Value,12+first);
                foreach(Match m in Regex.Matches(s,@"(?:^|[。；，、：])([\u4e00-\u9fff]{2,11}?)(?:是|会使|使得|导致|决定了|分为|能够|可以|的作用|的特点|的原理|的意义|的定义|的过程)")) add(m.Groups[1].Value,7.5+first);
                if(Regex.IsMatch(s,@"^[\u4e00-\u9fff]{2,12}$|^[A-Za-z][A-Za-z \-]{2,22}$")) add(s,6+first);
                var en=Regex.Match(s,@"^([A-Za-z][A-Za-z -]{1,21}?) (?:is|are|means|refers to|enables|causes)\b",RegexOptions.IgnoreCase);
                if(en.Success) add(en.Groups[1].Value,11+first);
                foreach(Match m in Regex.Matches(s,@"([\u4e00-\u9fff]{1,7}(?:效应|错觉|定律|反应|现象|理论|作用|机制|方法|系统|模型|实验|对照组|关系|法则|偏差|函数|变量|算法|循环|原理|能力|过程|结构))")) add(m.Groups[1].Value,5);
            }
            return choices.OrderByDescending(v=>v.Value).Select(v=>v.Key).FirstOrDefault();
        }
        internal static Match CauseLink(string clean)=>Regex.Match(clean,@"(?:^|[。；， ])(?:因为|由于)?([^，。？！；, ]{3,12})(?:，?所以|，?因而|，?因此|会导致|使得|导致|会让)([^，。？！；, ]{2,12})(?:[，。？！；, ]|$)");
        static readonly Regex Hollow=new Regex(@"背后的(道理|原理)|为什么会起作用|为什么呀[？?]|请(说明|分析|简述|解释)|有何(影响|意义)|为什么会产生这样的影响|请你回答");
        public static int Quality(Question q,string evidence)
        {
            if(q==null || q.Text.Length>42 || Hollow.IsMatch(q.Text) || Bad.IsMatch(q.Text))return 0;
            int score=1;
            if(Regex.IsMatch(q.Text,"我|咱|可是|还不|怎么就|难道|那不|不是|可刚才|明明"))score+=3;
            if(q.Text.Length>=12 && q.Text.Length<=32)score++;
            for(int i=0;i+2<q.Text.Length;i++)
                if(evidence.Contains(q.Text.Substring(i,3))){score+=3;break;}
            return score;
        }
        public static Question Select(string input,int turn,Func<string,bool> asked=null,string resolvedCause="")
        {
            if(string.IsNullOrWhiteSpace(input) || Bad.IsMatch(input))return null;
            var kinds=new List<Kind>{Kind.Cause,Kind.Retell,Kind.Example};
            if(resolvedCause.Length>0 && input.Contains(resolvedCause))kinds.Remove(Kind.Cause);
            if(Regex.IsMatch(input,"如果|假如|只有|当.{2,12}时|解释深度错觉"))kinds.Add(Kind.WhatIf);
            return kinds.Select(k=>FromText(input,k,turn)).Where(q=>q!=null && Quality(q,input)>0 && !(asked?.Invoke(q.Text)??false))
                .OrderByDescending(q=>Quality(q,input)+(q.Kind==Kind.Cause?12:q.Kind==Kind.WhatIf?8:
                    q.Kind==Kind.Example && Regex.IsMatch(input,"定义为|是指|意味着")?3:0)).FirstOrDefault();
        }

        internal static Question FromText(string input, Kind kind, int turn)
        {
            if(string.IsNullOrWhiteSpace(input)) return null;
            var lines = input.Split('\n').Select(Prepare).Where(x=>!Bad.IsMatch(x)).ToArray();
            string clean=string.Join(" ",lines);
            if(Regex.Matches(clean,@"[A-Za-z\u4e00-\u9fff]").Count<6) return null;
            var term=Concept(string.Join("\n",lines));
            if(term=="解释深度错觉" || term=="熟悉性错觉")
            {
                if(kind==Kind.Retell) return new Question(kind,"我还是有点绕，什么叫「"+term+"」呀？");
                if(term=="解释深度错觉") return Demo(kind,0);
            }
            if(kind==Kind.Cause)
            {
                var link=CauseLink(clean);
                if(!link.Success)return null;
                string a=link.Groups[1].Value,b=Regex.Replace(link.Groups[2].Value,@"^(就会|会|就)","");
                if(a.Contains("按钮") && Regex.IsMatch(a,"都|多|全部") && b.Contains("难找"))return new Question(kind,"按钮都摆出来了，我不是应该更好找吗？");
                return new Question(kind,"从「"+a+"」到「"+b+"」，我漏了哪一步？");
            }
            if(kind==Kind.WhatIf)
            {
                Match condition=Regex.Match(clean,@"(?:只有|当|如果|假如)([^，,。？！； ]{2,12}?)(?:的时候|的情况下|时|，|,|才)");
                if(condition.Success) return new Question(kind,"如果「"+condition.Groups[1].Value+"」这个条件不成立，结果会变吗？");
            }
            if(term!=null)
            {
                string subject="「"+term+"」";
                string[] one = {
                    "我还没读懂，"+subject+"换成你的话怎么说呀？",
                    null,
                    "说到"+subject+"，换个什么条件，结果就会不一样呀？",
                    "你能给我讲个生活里和"+subject+"有关的例子吗？"
                };
                string[] two = {
                    "刚才那个"+subject+"，你会怎么讲给第一次听的人呀？",
                    null,
                    "我有点好奇，什么情况下就不能用"+subject+"来解释了？",
                    "要是在我们身边找，哪件事能帮我理解"+subject+"呀？"
                };
                return new Question(kind, (turn/4%2==0?one:two)[(int)kind]);
            }
            // When no short term can be extracted, ground in an actual clause, never invent a topic.
            string fragment=Regex.Split(clean,@"[，。！？；\n,;]+").Select(s=>s.Trim()).FirstOrDefault(s=>s.Length>=6 && s.Length<=16 && !s.Contains("…") && !Bad.IsMatch(s) && Regex.IsMatch(s,@"[\u4e00-\u9fff]{4}"));
            if(fragment==null) return null;
            string[] follow={
                "「"+fragment+"」这句我没懂，能换个说法吗？",
                null,
                "「"+fragment+"」在什么情况下会不一样呀？",
                "「"+fragment+"」这句，能用个例子讲给我听吗？"
            };
            return new Question(kind,follow[(int)kind]);
        }
    }
}
