using System;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Drawing=System.Drawing;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void Modes()
        {
            var fixture=new SettingsPanel(new Preferences());
            Preferences confirmed=null;
            fixture.Persist=(p)=>confirmed=p;
            Check(fixture.ModelBox.Items.Count>=3 && fixture.ModelBox.IsEditable,"Model menu supports presets and free entry");
            fixture.KeyBox.Password="unit-test-only";
            fixture.ModelBox.SelectedIndex=1;
            fixture.TextOnlyBox.IsChecked=true;
            Invoke(fixture.DesktopButton);Invoke(fixture.SaveButton);
            Check(confirmed!=null&&confirmed.Model==OpenAiReader.Presets[1]&&confirmed.WholeDesktop&&confirmed.TextOnly,"Save model, full desktop scope and text-only preference");
            Check(new Preferences().Source==Mode.Local&&!new Preferences().WholeDesktop,"Default local foreground capture");
            Check(ScreenArea.Private("weixin","")&&ScreenArea.Private("Chrome","登录")&&ScreenArea.Private("KeePassXC","Vault"),"Suppress known private surfaces");
            Check(!ScreenArea.Private("msedge","公开课 | 什么是光合作用")&&ScreenArea.Identity("00:21 / 10:04 概率论")==ScreenArea.Identity("00:26 / 10:04 概率论"),"Player clock does not reset heat");
            var sensitive=new Reading("密码登录\n验证码 123456");
            Check(sensitive.Sensitive&&!sensitive.Useful,"Sensitive OCR data is suppressed");
            fixture.Clear();
            var privateWindow=new Drawing.Rectangle(-400,300,1600,750);
            var covered=new[]{new Drawing.Rectangle(-100,200,700,1000),new Drawing.Rectangle(-250,210,290,460)};
            var exposed=ScreenArea.Uncovered(privateWindow,covered).ToArray();
            Check(exposed.Any(r=>r.Contains(1050,564))&&exposed.Any(r=>r.Contains(-380,405))&&
                !exposed.Any(r=>r.Contains(380,679))&&exposed.Sum(r=>r.Width*r.Height)==1600*750-700*750-150*370,
                "Mask the exposed strips of a private window even with its center covered");
            Check(!ScreenArea.Uncovered(privateWindow,new[]{privateWindow}).Any(),"Fully occluded content cannot blank the lecture");
        }
        static void SuspendChecks()
        {
            var pose=Pose.At(1,.68,1);
            for(int grab=-1;grab<=3;grab++)
            {
                var rig=new Rig();
                rig.Update(pose,0);
                var start=grab<0?rig.Head.XY:rig.Limbs[grab].Tip.XY;
                var rests=rig.Limbs.Select(l=>l.Tip).ToArray();
                rig.Grab(grab,start);
                double minX=1000,maxX=-1000,lengthError=0,drop=0;
                bool finite=true;
                for(int f=0;f<112;f++)
                {
                    rig.Drag(start+new Vector(53*Math.Sin(f*.15)*Ink.Smooth((75-f)/15.0),grab<0?-50:-76)*Ink.Smooth(f/18.0));
                    rig.Update(pose,1/60.0);
                    minX=Math.Min(minX,rig.Pelvis.X);maxX=Math.Max(maxX,rig.Pelvis.X);
                    foreach(var b in rig.Limbs)
                    {
                        var d=b.Length();
                        lengthError=Math.Max(lengthError,Math.Abs(1-b.Stretch));
                        drop=Math.Max(drop,b.Tip.Y);
                        finite&=d>14&&d<96&&b.Tip.Y<214&&b.Tip.X<201;
                    }
                }
                Report("INFO  pin "+grab+" swing="+(maxX-minX).ToString("F1")+" residual="+lengthError.ToString("F2")+" max foot y="+drop.ToString("F1"));
                Check(finite && maxX-minX>10 && lengthError<.69,"Suspension "+grab+" swing and bounded strain");
                if(grab==-1)Check(drop>165 && (rig.Dynamics.Grip.XY-start+new Vector(0,7)).Length<.1,"Lift by head pins the head and lets legs dangle");
                rig.Release();
                for(int i=0;i<130;i++) rig.Update(pose,1/60.0);
                Check(!rig.Dynamics.Active && rig.Limbs.Select((b,i)=>(b.Tip-rests[i]).Length).Max()<.09,"Release "+grab+" returns to the seated pose");
            }
        }
        static void FogChecks()
        {
            var orb=new Mist();var tip=new Point(948,408);
            var basePt=new Point(992,586);var work=new Rect(0,0,1100,740);
            var q=Prompts.Demo(Kind.WhatIf,0);
            void At(int i,bool hover=false,Phase phase=Phase.Asking)=>orb.Update(tip,basePt,work,q,phase,i*.04,0,hover,false);
            At(0);var start=orb.Position;
            for(int i=1;i<52;i++) At(i);
            Check((orb.Position-start).Length>81 && orb.Expanded==0,"Detach from hot crown without showing text");
            var pos=orb.Position;for(int i=52;i<98;i++)At(i);
            Check((orb.Position-pos).Length>8&&orb.Contains(orb.Position,2),"Detached mist moves with a small circular hit area");
            pos=orb.Position;
            for(int i=98;i<125;i++)At(i,true);
            Check(orb.Focused&&orb.Expanded>.992&&(pos-orb.Position).Length<.01,"Hover stops drift and reveals the question");
            Check(work.Contains(orb.Box(2))&&orb.Contains(pos+new Vector(90,19),2),"Expanded reading and press target stay reachable");
            for(int i=125;i<166;i++)At(i,false,Phase.Listening);
            Check(orb.Focused&&(pos-orb.Position).Length<.01,"Captured push-to-talk remains fixed off pointer");
            for(int i=166;i<210;i++)At(i);
            Check(!orb.Focused&&orb.Expanded<.05 && (pos-orb.Position).Length>6,"After pointer leaves, text hides and floating resumes");
            // Hover as soon as the rising bubble becomes interactive. Time
            // spent reading must not advance its remaining flight.
            orb.Reset();
            for(int i=0;i<=26;i++)At(i);
            pos=orb.Position;
            for(int i=27;i<90;i++)At(i,true);
            Check((pos-orb.Position).Length<.01,"Early hover freezes the rising bubble");
            double maxStep=0;
            for(int i=90;i<130;i++)
            {
                At(i);maxStep=Math.Max(maxStep,(orb.Position-pos).Length);pos=orb.Position;
            }
            Check(maxStep<7&&!orb.Focused,"Early release returns to flight without jumping");
        }
        static async Task VideoChecks()
        {
            using(var page=new Drawing.Bitmap(1920,1080))
            using(var g=Drawing.Graphics.FromImage(page))
            using(var font=new Drawing.Font("Microsoft YaHei",20,Drawing.GraphicsUnit.Pixel))
            {
                g.Clear(Drawing.Color.FromArgb(40,46,76));
                g.DrawString("为什么做实验要设置对照组",font,Drawing.Brushes.White,809,912);
                var view=Snapshot.FromBitmap(page,true,false);
                Check(view.PixelWidth==1920 && view.PixelHeight==1080 && view.Png.Length==0,
                    "1080p local and text-only modes keep no image for upload");
                if(LocalOcr.Languages().Contains("zh"))
                {
                    var caption=await LocalOcr.ScanAsync(view,CancellationToken.None).ConfigureAwait(false);
                    Report("INFO  small subtitle: "+caption.Captions);
                    Check(caption.Captions.Contains("对照组"),"Read a 20px Chinese subtitle on a 1080p lecture");
                }
                view.Discard();
            }
            using(var page=new Drawing.Bitmap(3840,2160))
            {
                var view=Snapshot.FromBitmap(page,true,false);
                Check(view.PixelWidth==2304 && view.PixelHeight==1296 && view.LocalPixels.Length==2304*1296*4,"Cap 4K OCR working set");
                var raster=view.LocalPixels;
                view.Discard();
                Check(view.LocalPixels==null&&raster.All(v=>v==0),"Cancelled scan clears its local pixels");
            }
            var memory=new ReadingMemory();
            var state=new Session{Interval=30};state.Begin(Mode.Local,0);
            string[] lines={"解释深度错觉","我们可能把眼熟误当成理解","一旦需要向别人解释","才发现有些步骤还没想清楚","讲给别人听会暴露知识的缺口"};
            string languages=LocalOcr.Languages();
            bool ocr=languages.Contains("zh");
            bool trigger=false;
            for(int f=0;f<lines.Length;f++)
            {
                using(var pic=new Drawing.Bitmap(1600,900))
                using(var g=Drawing.Graphics.FromImage(pic))
                using(var font=new Drawing.Font("Microsoft YaHei",32))
                {
                    g.Clear(Drawing.Color.FromArgb(34+f*26,33+f*16,58+f*13));
                    g.FillEllipse(Drawing.Brushes.LightPink,140+f*170,161,315,315);
                    g.DrawString("心理学课堂",font,Drawing.Brushes.White,68,53);
                    var len=g.MeasureString(lines[f],font).Width;
                    g.FillRectangle(Drawing.Brushes.Black,0,689,1600,130);
                    g.DrawString(lines[f],font,Drawing.Brushes.White,(1600-len)/2,720);
                    var snap=Snapshot.FromBitmap(pic,true,true);
                    if(f==0)
                    using(var blob=new MemoryStream(snap.Png))
                    using(var resized=Drawing.Image.FromStream(blob))
                        Check(resized.Width==1280 && resized.Height==720,"Downsample 16:9 frame to 1280 by 720");
                    var reading=ocr?await LocalOcr.ScanAsync(snap,CancellationToken.None).ConfigureAwait(false):new Reading(lines[f],lines[f]);
                    if(ocr&&f==0)Check(snap.LocalPixels==null,"Discard local OCR pixels as soon as the bitmap has been read");
                    Report("INFO  caption "+f+": "+reading.Captions);
                    memory.Add(snap,reading,f*7.3);
                    for(int tick=1;tick<=73;tick++)trigger|=state.Advance(f*7.3+tick*.1);
                }
            }
            string context=memory.Notes(30.1);
            Check(!trigger && state.Remaining>143,"Even an old 30-second option cannot ask before 180 seconds");
            for(int tick=366;tick<=1799;tick++)trigger|=state.Advance(tick*.1);
            Check(!trigger,"No question at 179.9 seconds");
            trigger=state.Advance(180.01);
            Check(trigger&&memory.Ready(30.1,Mode.Local,false)&&memory.SeenMotion(30.1),"Continuous video motion never blocks the question timer");
            Check(context.Contains("解释深度错觉") && context.Contains("向别人解释")&&context.Length<=12000,"Keep recently seen captions even after the slide changes");
            var question=memory.AskLocal(30.1,Kind.Cause,0);
            Report("INFO  local video question: "+question?.Text);
            Check(question!=null && question.Text.Contains("解释"),"Ground a question in a previously spoken caption");
            memory.Result(true);memory.Result(true);
            Check(memory.Quiet,"Unchanged passages do not trigger endless questions");
            var frame=memory.Frame;memory.Clear();
            Check(!memory.Ready(31,Mode.Local,false)&&memory.Notes(31)==""&&frame.Png.All(v=>v==0),"Clear the previous window's snapshot and captions");
        }
    }
}

