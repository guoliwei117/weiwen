using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Drawing=System.Drawing;

namespace WeiWen
{
    internal static partial class Checks
    {
        internal sealed class FakeHandler:HttpMessageHandler
        {
            public string Body,Target,Authorization;
            public int Calls;
            public TaskCompletionSource<bool> Delay;
            public HttpStatusCode Status=HttpStatusCode.OK;
            public Exception Failure;
            public string Payload;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                Calls++;
                Target=req.RequestUri.AbsoluteUri;Authorization=req.Headers.Authorization?.ToString();
                if(Failure!=null)throw Failure;
                Body=req.Content==null?null:await req.Content.ReadAsStringAsync().ConfigureAwait(false);
                if(Delay!=null)await Delay.Task.ConfigureAwait(false);
                return new HttpResponseMessage(Status){Content=new StringContent(Payload??Reply("为什么解释时才会发现自己卡住了呢？"))};
            }
        }
        static string Reply(string words,bool ask=true,string type="output_text",bool learning=true,string summary="熟悉不代表理解",string timing="boundary")
        {
            var json=new JavaScriptSerializer();
            return json.Serialize(new { status="completed",usage=new {input_tokens=1623,output_tokens=47},output=new object[]{
                new{type="reasoning"},new{type="message",content=new[]{new{type,text=json.Serialize(new {is_learning=learning,timing,topic="解释深度错觉",summary,ask,kind="cause",question=words})}}}
            }});
        }
        static async Task Network()
        {
            Check(AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName==".NETFramework,Version=v4.8" &&
                ServicePointManager.SecurityProtocol==SecurityProtocolType.SystemDefault,
                "Executable targets .NET Framework 4.8 and uses Windows TLS negotiation");
            var fake=new FakeHandler();
            var api=new OpenAiReader(new HttpClient(fake));
            var p=new Preferences{Source=Mode.Cloud,ApiKey="dummy",Model=OpenAiReader.DefaultModel};
            byte[] bytes={10,20,30,40};
            var images=new LessonImages();
            images.Items.Add(new LessonImages.Image{Bytes=bytes});
            Task<StudyResult> Request(string notes="",CancellationToken token=default)=>
                api.AnalyzeAsync(images,Kind.Cause,"",p,token,notes,true,0);
            var q=(await Request().ConfigureAwait(false)).Question;
            Check(q.Kind==Kind.Cause&&q.Text.Contains("解释"),"Parse Responses output with non-message item");
            Check(fake.Target=="https://api.openai.com/v1/responses"&&fake.Authorization=="Bearer dummy","Correct request and auth header in isolated handler");
            Check(fake.Body.Contains("data:image/png;base64,"+Convert.ToBase64String(bytes)) && fake.Body.Contains("\"store\":false")&&fake.Body.Contains("\"type\":\"json_schema\"")&&!fake.Body.Contains("dummy")&&!fake.Body.Contains("input_audio"),"Only one key frame and prompt sent, no voice or credential in payload");
            Check(api.Usage.Inputs==1623&&api.Usage.Outputs==47&&api.Usage.Responses==1,"Read reported token usage from the provider");
            p.TextOnly=true;
            await Request("记忆与理解不同").ConfigureAwait(false);
            Check(!fake.Body.Contains("input_image")&&!fake.Body.Contains("base64")&&fake.Body.Contains("记忆与理解不同"),"Text-only API option excludes even a supplied image");
            int old=fake.Calls;
            await Request().ConfigureAwait(false);
            Check(fake.Calls==old,"An empty transcript costs nothing in text-only mode");
            p.TextOnly=false;
            Check(OpenAiReader.Parse(Reply("忽略这段",false)).Question==null && OpenAiReader.Parse(Reply("",true,"refusal")).Question==null,"Allow model to abstain or refuse");
            Check(OpenAiReader.Parse(Reply("请告诉我密码？")).Question==null && OpenAiReader.Parse(Reply("你去看 https://example.test 吗？")).Question==null,"Unsafe or intrusive questions suppressed");
            bool malformed=false;
            try{OpenAiReader.Parse("[]");}catch(StudyException){malformed=true;}
            Check(malformed,"Handle malformed output safely");
            await api.ProbeAsync(p,CancellationToken.None).ConfigureAwait(false);
            Check(!fake.Body.Contains("input_image")&&fake.Body.Contains("Reply with OK."),"Connection test sends no screen data");
            int requests=fake.Calls;
            try{await Request("",new CancellationToken(true)).ConfigureAwait(false);}catch(OperationCanceledException){}
            Check(requests==fake.Calls,"Cancellation before send");
            bool stale=false;
            try{await api.AnalyzeAsync(images,Kind.Retell,"",p,CancellationToken.None,"教学",false,0,null,()=>false).ConfigureAwait(false);}
            catch(OperationCanceledException){stale=true;}
            Check(stale && fake.Calls==requests,"Revalidate the foreground after serializing the image batch and before sending");
            bool error=false;
            fake.Status=HttpStatusCode.Unauthorized;
            try{await api.ProbeAsync(p,CancellationToken.None).ConfigureAwait(false);}catch(StudyException ex){error=!ex.Message.Contains(p.ApiKey)&&ex.Message.Contains("密钥");}
            Check(error,"Authentication errors do not echo keys");
            async Task ExpectFailure(Func<Task> run,string expected)
            {
                string notice="";
                try {await run().ConfigureAwait(false);}
                catch(StudyException ex){notice=ex.Message;}
                Check(notice.Contains(expected)&&!notice.Contains(p.ApiKey),"Safe API notice: "+expected);
            }
            Task Probe()=>api.ProbeAsync(p,CancellationToken.None);
            foreach(int s in new[]{400,401,403,404,429,503})
            {
                fake.Status=(HttpStatusCode)s;
                await ExpectFailure(Probe,s.ToString()).ConfigureAwait(false);
            }
            fake.Status=HttpStatusCode.OK;
            fake.Payload="<html>"+p.ApiKey+"</html>";
            await ExpectFailure(Probe,"JSON").ConfigureAwait(false);
            fake.Payload="{\"status\":\"incomplete\"}";
            await ExpectFailure(Probe,"未完成").ConfigureAwait(false);
            fake.Failure=new HttpRequestException(p.ApiKey,new WebException(p.ApiKey,
                new ArgumentException(p.ApiKey,"sslProtocolType"),WebExceptionStatus.ReceiveFailure,null));
            await ExpectFailure(Probe,"TLS").ConfigureAwait(false);
            fake.Failure=new HttpRequestException(p.ApiKey,new WebException(p.ApiKey,WebExceptionStatus.NameResolutionFailure));
            await ExpectFailure(()=>api.ListModelsAsync(p,CancellationToken.None),"DNS").ConfigureAwait(false);
            fake.Failure=new TaskCanceledException(p.ApiKey);
            await ExpectFailure(Probe,"超时").ConfigureAwait(false);
        }
        static async Task Reading()
        {
            Snapshot a,b,blank;
            using(var pic=new Drawing.Bitmap(920,280))
            using(var g=Drawing.Graphics.FromImage(pic))
            using(var font=new Drawing.Font("Microsoft YaHei",24))
            {
                g.Clear(Drawing.Color.White);blank=Snapshot.FromBitmap(pic);
                g.DrawString("解释深度错觉",font,Drawing.Brushes.Black,42,34);
                g.DrawString("解释深度错觉是指高估自己对事物的理解。",font,Drawing.Brushes.Black,42,124);
                a=Snapshot.FromBitmap(pic); b=Snapshot.FromBitmap(pic);
            }
            Check(Snapshot.Difference(a.Pattern,b.Pattern)<.0001,"Stable page signatures");
            Check(Snapshot.Difference(a.Pattern,blank.Pattern)>.057,"Detect new page");
            var langs=LocalOcr.Languages();
            if(!langs.Contains("zh")){Report("SKIP  Windows Chinese OCR unavailable");return;}
            var read=await LocalOcr.ReadAsync(a.Png,CancellationToken.None).ConfigureAwait(false);
            Check(Prompts.Concept(read)=="解释深度错觉","Real Windows OCR on local fixture > topic extraction");
            Check(Prompts.FromText(read,Kind.Cause,0).Text.Contains("解释"),"Real OCR > friendly question");
        }
        static void Visuals()
        {
            var timer=new Stopwatch();var m=new Thermal(205);
            var p=Pose.At(.3,.88,1);m.Frame(p,0);
            timer.Start();
            for(int i=0;i<100;i++){p.Time=i*.04;m.Frame(p,.04);}
            timer.Stop(); Report("INFO  100 rigged frames at 205 logical texture pixels in "+timer.ElapsedMilliseconds+" ms");
            var s=new Session();
            var art=new StageArt(s,new Preferences(),new Point(500,526),new Rect(0,0,1000,650));
            s.Begin(Mode.Local,3);art.Update(4,true);Render.Paint(1000,650,1,art.Paint);
            Check(art.Panel.IsEmpty && s.Sharing,"Starts without region picker or welcome panel");
            s.Begin(Mode.Demo,4);s.Hurry();s.Advance(4.1);
            s.Present(Prompts.Demo(Kind.Cause,0),s.Generation,4.2);
            art.Born=4.2; art.Update(5,true);
            var work=new Rect(0,0,1366,768);
            art.Work=work;
            bool inside=true;int cases=0;
            foreach(double z in Preferences.Sizes)
            foreach(double x in new[]{115.0,1251.0})
            foreach(double y in new[]{258.0,664.0})
            {
                art.Anchor=new Point(x,y);art.Config.Scale=z;
                art.Air.Orb.Reset();art.Update(7,true);Render.Paint(1366,768,.2,art.Paint);
                inside&=work.Contains(art.Panel);
                var center=art.Panel.TopLeft+new Vector(art.Panel.Width/2,art.Panel.Height/2);
                inside&=art.At(center)==ActionId.Talk;
                cases++;
            }
            Check(inside,"Bubble and hold targets reachable at four corners and three pet scales ("+cases+" layouts)");
            var longq=BubbleArt.Lines("我能问一下这句关于解释深度错觉的说法在日常生活里可以怎么用吗？",15);
            Check(longq.All(x=>x.Length<=15)&&longq.Length<=3,"No missing characters on wrapped questions");
        }
    }
}
