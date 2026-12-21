using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WeiWen
{
    internal static partial class Checks
    {
        static async Task ObserveChecks()
        {
            var options=new Preferences();
            Check(options.Interval==Session.DynamicInterval && options.Model=="gpt-6.2-sol","Adaptive timing and Sol are the defaults");
            var review=OpenAiReader.Parse(Reply("能举个例子吗？",timing:"review"));
            Check(!review.CanInterrupt(60) && !review.CanInterrupt(179.9) && review.CanInterrupt(180),
                "Review without a clear break waits for the three-minute target");
            var detector=new ChangeDetector();
            using(var image=new Bitmap(1280,720,PixelFormat.Format32bppRgb))
            {
                using(var g=Graphics.FromImage(image))g.Clear(Color.Black);
                Check(detector.Select(image,0) && !detector.Select(image,.067),"Static duplicate suppressed");
                using(var g=Graphics.FromImage(image))g.FillRectangle(Brushes.White,525,610,105,22);
                Check(detector.Select(image,.134) && !detector.Select(image,.2),"Small subtitle region creates a key frame");
                using(var g=Graphics.FromImage(image))g.FillRectangle(Brushes.Gray,1,1,2,2);
                Check(!detector.Select(image,.267) && detector.Select(image,4.2),"Ignore flicker and refresh a static lesson locally");
            }
            detector.Clear();
            using(var frame=new Bitmap(960,540,PixelFormat.Format32bppRgb))
            {
                var flow=new ReadingMemory();
                var detect=new ChangeDetector();
                for(int i=0;i<4;i++)
                {
                    var box=new Rectangle(120+i*130,42,128,128);
                    frame.Tag=new[]{box};
                    using(var g=Graphics.FromImage(frame)){g.Clear(Color.White);g.FillRectangle(Brushes.DimGray,box);}
                    Check(detect.Select(frame,i)==(i==0),"Moving bubble mask is ignored at "+i);
                    flow.Add(Snapshot.FromBitmap(frame,false,false),new Reading("解释深度错觉是指高估自己对事物的理解。"+i),4*i);
                }
                Check(flow.Stalled(12) && flow.LastChange<0 && !flow.MayAsk(12),"Overlay motion and a ticking clock cannot sustain study");
                flow.Add(Snapshot.FromBitmap(frame,false,false),new Reading("控制变量是指保持其他实验条件相同。"),14);
                Check(flow.MayAsk(14) && flow.Stalled(24),"Novel learning content grants a ten-second activity window");
                flow.Result(true);
                flow.Add(Snapshot.FromBitmap(frame,false,false),new Reading("控制变量是指保持其他实验条件相同。"),15);
                Check(!flow.MayAsk(15) && flow.Quiet,"One question consumes the new content");
                flow.Clear();
            }
            var history=new Lesson();
            for(int i=0;i<180;i++)history.Remember(i*60,"知识点"+i+" ",new string('学',220),"");
            string context=history.Context();
            Check(history.Count==180 && context.Contains("知识点0 ") && context.Contains("知识点90 ") &&
                context.Contains("知识点179 ") && context.Length<18000,"Three-hour lesson retains the opening, middle and latest notes in a bounded prompt");
            history.Clear();
            Check(!history.Context().Contains("知识点") && history.Count==0,"Lesson archive cleared");

            var window=new ReadingMemory();
            using(var image=new Bitmap(320,180))
            {
                for(int i=0;i<30;i++)
                {
                    using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(5+i*7,50,50));
                    window.Add(Snapshot.FromBitmap(image),new Reading("第"+i+"讲 教程内容"),i*5);
                }
                using(var frames=window.TakeImages(true))
                {
                    var json=OpenAiReader.Build(frames,Kind.Cause,"","gpt-6.2-sol",window.Notes(146),false,0);
                    Check(frames.Items.Count==30 && json.Split(new[]{"data:image/png"},StringSplitOptions.None).Length==31 &&
                        json.Contains("第0讲") && json.Contains("第29讲") && json.Contains("仅观察"),
                        "Dynamic multi-image request exceeds 15 frames and preserves earlier OCR");
                    var first=frames.Items[0].Bytes;
                    frames.Dispose();
                    Check(first.All(b=>b==0),"Sent images erased");
                }
                var batch=new LessonImages();
                var pending=Snapshot.FromBitmap(image);
                for(int i=0;i<300;i++)batch.Add(pending,i*.15,.1);
                Check(batch.Items.Count>15 && batch.Items.Count<300 && batch.Items[0].At==0 &&
                    batch.Items.Last().At>44 && batch.Items.Sum(f=>f.Weight)<=6*1024*1024,
                    "Sustained motion bounds upload size without losing the opening and closing frames");
                batch.Dispose();pending.Discard();
                window.Add(Snapshot.FromBitmap(image),new Reading("物理学公开课"),147);
                window.Add(Snapshot.FromBitmap(image),new Reading("验证码 129651"),148);
                using(var frames=window.TakeImages(true))
                    Check(window.Hidden && window.Frame==null && frames.Items.Count==0 && window.Notes(148)=="",
                        "A sensitive frame purges the entire pending image and text batch");
            }
            var watch=Stopwatch.StartNew();
            int captured=0,processed=0;
            double finish=0;
            await Task.Run(()=>FramePump.RunAsync(new Size(1280,720),raw=>{
                if(watch.Elapsed.TotalSeconds>=2.5){finish=watch.Elapsed.TotalSeconds;return false;}
                using(var g=Graphics.FromImage(raw))g.Clear(++captured%2==0?Color.DarkBlue:Color.White);
                return true;
            },async (raw,time)=>{
                processed++;
                await Task.Delay(145).ConfigureAwait(false);
            },CancellationToken.None));
            Report($"INFO  virtual 720p stream {captured} frames in {finish:F2}s = {captured/finish:F2} FPS, {processed} slow consumers");
            Check(captured/finish>=13.0 && captured/finish<=16 && processed>5 && processed<captured*.7,
                "Real-time capture clock is independent of a slower frame processor");
        }
    }
}
