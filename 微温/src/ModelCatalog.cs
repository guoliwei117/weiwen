using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal sealed partial class OpenAiReader
    {
        // Current general-purpose families come first. A saved custom name always wins.
        public const string DefaultModel="gpt-6.2-sol";
        public static readonly string[] Presets={
            "gpt-6.3-astra",DefaultModel,"gpt-6.1-terra","gpt-6-luna",
            "gpt-6.2-astra","gpt-6.1-sol","gpt-6-astra","gpt-6-sol",
            "gpt-5.6-sol","gpt-5.6-terra","gpt-5.6-luna","gpt-5.5","gpt-5.4","gpt-5.4-mini"
        };
        internal static string Description(string id)
        {
            switch(id)
            {
                case "gpt-6.3-astra": return "GPT-6.3 Astra  ·  旗舰推理，适合复杂概念和难题";
                case "gpt-6.2-sol": return "GPT-6.2 Sol  ·  通用推理，适合跟读和梳理因果";
                case "gpt-6.1-terra": return "GPT-6.1 Terra  ·  擅长看图，适合课件和图表";
                case "gpt-6-luna": return "GPT-6 Luna  ·  成本较低，适合日常陪读";
                default:return "可直接输入模型 ID。图文共读需要图片输入和结构化输出。";
            }
        }

        internal static Dictionary<string,object> RequestOptions(string model,bool probe)
        {
            var data=new Dictionary<string,object>{{"model",model},{"store",false}};
            // Astra and Sol require reasoning. Leave provider-specific model options alone.
            var alias=Regex.Replace(model,@"-\d{4}-\d{2}-\d{2}$","");
            bool thinking=alias=="gpt-6.3-astra" || alias=="gpt-6.2-sol" || alias=="gpt-6.2-astra" ||
                alias=="gpt-6.1-sol" || alias=="gpt-6-astra" || alias=="gpt-6-sol";
            bool direct=alias=="gpt-6.1-terra" || alias=="gpt-6-luna";
            if(thinking||direct)data["reasoning"]=new {effort=thinking?"low":"none"};
            data["max_output_tokens"]=thinking?(probe?384:1400):(probe?64:450);
            return data;
        }

        // /models reports identifiers and access, not support for vision or JSON schema.
        // Hide clearly unrelated endpoints. Keep unfamiliar future and provider-specific IDs.
        static readonly Regex OtherTask=new Regex(
            @"(?:^|[.\-:/_])(?:image|images|embedding|embeddings|tts|realtime|live|audio|transcribe|whisper|dall-e|sora|moderation|search-preview|codex|cyber|babbage|davinci)(?:$|[.\-:/_\d])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex ModelNumber=new Regex(@"^gpt-(\d{1,4})(?:\.(\d{1,4}))?",RegexOptions.IgnoreCase);
        static readonly Regex SnapshotSuffix=new Regex(@"-\d{4}-\d{2}-\d{2}$");
        static int VersionKey(string model)
        {
            var m=ModelNumber.Match(model);
            return !m.Success?0:10000*int.Parse(m.Groups[1].Value)+(m.Groups[2].Success?int.Parse(m.Groups[2].Value):0);
        }
        internal static string[] ParseModels(string payload)
        {
            try
            {
                var result=new JavaScriptSerializer{MaxJsonLength=524288}.DeserializeObject(payload);
                var rows=Items(result,"data");
                var list=rows.Select(o=>Field(o,"id") as string)
                    .Where(id=>Preferences.ValidModelId(id) && !OtherTask.IsMatch(id))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(id=>SnapshotSuffix.IsMatch(id))
                    .ThenByDescending(VersionKey)
                    .ThenBy(id=>Array.IndexOf(Presets,id)>=0?Array.IndexOf(Presets,id):int.MaxValue)
                    .ThenBy(id=>id,StringComparer.OrdinalIgnoreCase).ToArray();
                if(list.Length==0)throw new StudyException("接口没有返回共读候选模型。可使用预设或手动输入。");
                return list;
            }
            catch(StudyException){throw;}
            catch(Exception){throw new StudyException("无法识别模型列表，可使用预设或手动输入。");}
        }
        public async Task<string[]> ListModelsAsync(Preferences options,CancellationToken ct)
        {
            var reply=await SendAsync(options,null,ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            return ParseModels(reply);
        }
    }
}
