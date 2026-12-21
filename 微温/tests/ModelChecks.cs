using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace WeiWen
{
    internal static partial class Checks
    {
        sealed class CatalogHandler:HttpMessageHandler
        {
            internal int Calls;
            internal HttpStatusCode Status=HttpStatusCode.OK;
            internal string Address,Auth;
            internal bool GetOnly;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                ++Calls;
                GetOnly=request.Method==HttpMethod.Get && request.Content==null;
                Address=request.RequestUri.AbsoluteUri;
                Auth=request.Headers.Authorization?.ToString();
                var ids=new[]{"gpt-6-luna","gpt-6.3-astra","gpt-6-luna","gpt-6.3-astra-2026-01-10","gpt-6.2-sol",
                    "gpt-99.1-test","gpt-image-1","gpt-realtime","gpt-4o-mini-tts","text-embedding-3-small","whisper-1",
                    "screen/new-model","bad title","bad\nmodel","<b>",""};
                var json=new JavaScriptSerializer().Serialize(new{data=ids.Select(id=>new{id,created=0}).ToArray()});
                return Task.FromResult(new HttpResponseMessage(Status){Content=new StringContent(json)});
            }
        }
        static void CatalogUi()
        {
            var required=new[]{"gpt-6.3-astra","gpt-6.2-sol","gpt-6.1-terra","gpt-6-luna"};
            Check(OpenAiReader.Presets.Take(4).SequenceEqual(required),"Current general-purpose GPT models appear first");
            Check(OpenAiReader.Presets.Contains("gpt-5.4-mini")&&OpenAiReader.Presets.Contains("gpt-5.5"),"Previous choices remain available");
            foreach(var m in required)
            {
                var images=new LessonImages();
                images.Items.Add(new LessonImages.Image{Bytes=new byte[]{10,20}});
                var body=OpenAiReader.Build(images,Kind.Retell,"",m,"",true,0);
                var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
                var effort=((Dictionary<string,object>)json["reasoning"])["effort"] as string;
                bool thinking=m.EndsWith("astra")||m.EndsWith("sol");
                Check(effort==(thinking?"low":"none") && (int)json["max_output_tokens"]>=(thinking?1000:400) &&
                    (string)json["model"]==m && body.Contains("input_image") && body.Contains("json_schema"),m+" request settings and multimodal payload");
            }
            Check(!OpenAiReader.RequestOptions("custom/compatible",false).ContainsKey("reasoning"),"No unsolicited reasoning option on custom IDs");
            var old=new Preferences{Model="gpt-5.4-mini",ApiKey="dummy",Source=Mode.Cloud};
            Check(Preferences.Decode(old.Encode()).Model==old.Model,"Upgrade keeps a previously saved older model");
            var panel=new SettingsPanel(old);
            Preferences saved=null;
            panel.Persist=opt=>saved=opt;
            var remote=new[]{"gpt-6.3-astra","custom-deployment"};
            panel.FetchModels=(cfg,ct)=>Task.FromResult(remote);
            Invoke(panel.ReloadButton);
            Check(panel.ModelBox.Items.Count==2 && panel.ModelBox.Text==old.Model && panel.Notice.Contains("未列出") &&
                panel.PresetButton.Visibility==Visibility.Visible,"Refresh does not select another model when the old ID is absent");
            panel.ModelBox.SelectedIndex=0;
            Invoke(panel.SaveButton);
            Check(saved!=null && saved.Model=="gpt-6.3-astra" && saved.Source==Mode.Cloud,"Choosing and saving Astra from the refreshed list");
            Invoke(panel.PresetButton);
            Check(panel.ModelBox.Items.Count==OpenAiReader.Presets.Length && panel.ModelBox.Text==saved.Model,
                "Restore built-ins keeps current model");
            panel.ModelBox.Text="";
            Invoke(panel.ReloadButton);
            Check(panel.ModelBox.Items.Count==2,"Refresh can discover model names when the field is empty");
            panel.ModelBox.Text="my-private-snapshot";
            panel.FetchModels=(cfg,ct)=>throw new StudyException("无法获取模型");
            Invoke(panel.ReloadButton);
            Check(panel.ModelBox.Text=="my-private-snapshot"&&panel.ModelBox.Items.Count==2&&panel.ReloadButton.IsEnabled&&panel.Notice.Contains("无法获取"),
                "Provider failure leaves list and manual model unchanged");
            panel.KeyBox.Password="other-key";
            Check(panel.ModelBox.Items.Count==OpenAiReader.Presets.Length && panel.ModelBox.Text=="my-private-snapshot",
                "Changing keys resets account-specific options");
            var wait=new TaskCompletionSource<string[]>();
            CancellationToken previous=default(CancellationToken);
            panel.FetchModels=(cfg,ct)=>{previous=ct;return wait.Task;};
            Invoke(panel.ReloadButton);
            panel.AddressBox.Text="https://example.test/services/v1";
            wait.SetResult(remote);
            Check(previous.IsCancellationRequested&&panel.ModelBox.Items.Count==OpenAiReader.Presets.Length&&
                panel.KeyBox.Password.Length==0&&panel.ReloadButton.IsEnabled,"Provider switch cancels a pending lookup and clears the old credential");
            panel.Clear();
        }
        static async Task CatalogTransport()
        {
            var handler=new CatalogHandler();
            var reader=new OpenAiReader(new HttpClient(handler));
            var config=new Preferences{ApiKey="test-key",Source=Mode.Cloud};
            var models=await reader.ListModelsAsync(config,CancellationToken.None).ConfigureAwait(false);
            Check(handler.GetOnly && handler.Address=="https://api.openai.com/v1/models"&&handler.Auth=="Bearer test-key",
                "Authenticated model listing uses GET only without screen, text or voice");
            Check(models.SequenceEqual(new[]{"gpt-99.1-test","gpt-6.3-astra","gpt-6.2-sol","gpt-6-luna","screen/new-model","gpt-6.3-astra-2026-01-10"}),
                "Discover a future model, deduplicate, order snapshots and skip non-question endpoints");
            config.Endpoint="https://example.test/proxy/v1/responses/";
            await reader.ListModelsAsync(config,CancellationToken.None).ConfigureAwait(false);
            Check(handler.Address=="https://example.test/proxy/v1/models","Preserve configured provider host and path");
            foreach(var payload in new[]{"{}","[]","{\"data\":[]}","{\"data\":[{\"id\":\"gpt-image-1\"}]}","not-json"})
            {
                bool rejected=false;
                try{OpenAiReader.ParseModels(payload);}catch(StudyException){rejected=true;}
                Check(rejected,"Malformed or empty model list does not replace the menu");
            }
            handler.Status=HttpStatusCode.NotFound;
            bool ok=false;
            try{await reader.ListModelsAsync(config,CancellationToken.None).ConfigureAwait(false);}
            catch(StudyException e){ok=e.Message.Contains("预设")&&!e.Message.Contains(config.ApiKey);}
            Check(ok,"Provider without model list gets a safe fallback message");
            int old=handler.Calls;
            config.ApiKey="";
            try{await reader.ListModelsAsync(config,CancellationToken.None).ConfigureAwait(false);}catch(StudyException){}
            Check(old==handler.Calls,"Custom provider never receives a request without its explicit key");
            var test=new FakeHandler();
            var client=new OpenAiReader(new HttpClient(test));
            await client.ProbeAsync(new Preferences{ApiKey="test-key",Model="gpt-6.3-astra"},CancellationToken.None).ConfigureAwait(false);
            Check(test.Body.Contains("\"effort\":\"low\"")&&test.Body.Contains("\"max_output_tokens\":384")&&!test.Body.Contains("input_image"),
                "Astra connection check accounts for reasoning and sends no image");
        }
    }
}
