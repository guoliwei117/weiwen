using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal static partial class Checks
    {
        static string WireLine(string kind,string text)
        {
            var j=new JavaScriptSerializer();
            var part=new {type="output_text",text=j.Serialize(new {kind,text})};
            return j.Serialize(new {status="completed",output=new[]{new {type="message",content=new[]{part}}}});
        }
        sealed class AnswerHandler:HttpMessageHandler
        {
            public int Sent;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
            {
                var body=await req.Content.ReadAsStringAsync().ConfigureAwait(false);
                bool first=++Sent==1;
                Check(first?req.RequestUri.AbsolutePath=="/api/v1/audio/transcriptions" && body.Contains("RIFF") &&
                    body.Contains("gpt-transcribe"):req.RequestUri.AbsolutePath=="/api/v1/responses" &&
                    body.Contains("提取") && body.Contains("对照组") && body.Contains("刚才的解释") && body.Contains("看懂"),
                    first?"Dialogue uploads WAV to the configured host":"Dialogue submits transcript, question and context");
                return new HttpResponseMessage{Content=new StringContent(first?"{\"text\":\"要主动提取\"}":WireLine("ask","那看懂的时候呢？"))};
            }
        }
        static void ResponsePreview()
        {
            var s=new Session();var p=new Preferences{Source=Mode.Cloud,Dialogue=true};
            var art=new StageArt(s,p,new System.Windows.Point(420,460),new System.Windows.Rect(0,0,550,520));
            s.Begin(Mode.Cloud,0);s.StartQuestion(.1);s.Present(new Question(Kind.Cause,"看懂的东西，怎么一开口就讲不出来了？"),s.Generation,.2);
            void Run(int start,int end){for(int i=start;i<end;i++)art.Update(i*.04,false);}
            Run(5,62);s.Listen(2.48);Run(62,90);s.Digest(3.6);Run(90,111);
            Render.Paint(550,520,1,art.Paint);
            Check(art.Air.Buttons.Any(x=>x.Id==ActionId.CancelResponse),"Processing offers cancellation");
            s.Respond(new ResponseLine("got","噢，看到答案能认出来，合上书就得自己把它想起来了。"),4.44);
            // Paint the first response frame so the previous caption can fade out.
            Run(111,112);
            Render.Paint(550,520,1,art.Paint);
            Run(112,124);
            System.IO.File.WriteAllBytes("build/response.png",Render.Png(Render.Paint(550,520,1,art.Paint)));
        }
        static void DialogueChecks()
        {
            var panel=new SettingsPanel(new Preferences{Source=Mode.Cloud,ApiKey="fake"});
            Preferences saved=null;
            panel.Persist=x=>saved=x;
            panel.DialogueBox.IsChecked=true;Invoke(panel.SaveButton);
            Check(saved!=null && saved.Dialogue,"Settings enable speech only on explicit selection");
            panel.AddressBox.Text="https://another.invalid/v1";
            Check(panel.DialogueBox.IsChecked==false,"Changing endpoints clears voice consent");
            panel.Clear();
            var s=new Session();s.Begin(Mode.Cloud,0);s.StartQuestion(1);
            s.Present(new Question(Kind.Cause,"看懂为什么不够？"),s.Generation,2);
            var p=new Preferences{Endpoint="https://example.invalid/api/v1",Source=Mode.Cloud,ApiKey="fake"};
            Check(!s.Semantic(p),"Dialogue is opt-in");
            p.Dialogue=true;Check(s.Semantic(p),"Dialogue enabled for new cloud questions");
            var b=s.Active;
            s.Listen(4);s.Digest(5);
            var wave=Voice.Wave(new byte[]{1,2,3,4},4,16000);
            Check(wave.Length==48 && BitConverter.ToInt32(wave,24)==16000 && wave[44]==1,"WAV sample rate and payload");
            var handler=new AnswerHandler();
            using(var http=new HttpClient(handler))
            {
                var line=new OpenAiReader(http).AnswerAsync(p,wave,b,"对照组","刚才的解释",CancellationToken.None).GetAwaiter().GetResult();
                Check(handler.Sent==2 && wave.All(x=>x==0),"Audio cleared after transcription");
                s.Respond(line,6);
            }
            Check(s.Active==b && b.FollowUp && b.Previous.Contains("提取") && s.CanAnswer(b),"Follow-up stays in its original slot");
            s.Listen(8);s.Digest(9);
            var stop=OpenAiReader.DecodeLine(WireLine("contrast","还能再具体些吗？"),true,"");
            Check(!stop.Asking && !stop.Text.Contains("？"),"Reject a second follow-up");
            s.Respond(stop,10);s.Advance(19);s.Advance(21);
            Check(s.Bubbles.Count==0,"Reply dissolves after display");
            s.StartQuestion(22);s.Present(new Question(Kind.Cause,"为什么？"),s.Generation,23);
            s.Listen(24);s.Digest(25);s.Respond(ResponseLine.Retry("没听清"),26);s.Advance(31);
            Check(s.CanAnswer(s.Active),"Retry keeps original question");
            s.Listen(32);s.Digest(33);s.CancelReply(34);
            Check(s.CanAnswer(s.Active),"Cancelling processing restores question");
            s.Listen(35);s.Digest(36);s.Respond(new ResponseLine("rest","先休息一下吧。"),37);
            Check(s.QuietUntil==127,"Rest pauses automatic requests for 90 seconds");
            s.Sleep(38);s.Begin(Mode.Cloud,39);
            Check(!s.Semantic(p) && s.Reply==null && s.QuietUntil==0,"Retained bubbles never upload speech");
        }
    }
}
