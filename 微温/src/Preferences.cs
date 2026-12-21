using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

namespace WeiWen
{
    internal sealed class Preferences
    {
        public const string OpenAI="https://api.openai.com/v1";
        public string Endpoint=OpenAI;
        public string ApiKey="";
        public string Model=OpenAiReader.DefaultModel;
        public bool Remember=false;
        public bool TextOnly=false;
        public bool Dialogue=false;
        public bool WholeDesktop=false;
        // Never silently reuse a v1 region-only consent as automatic foreground observation.
        public int Format=3;
        public Mode Source=Mode.Local;
        public int Interval=Session.DynamicInterval;
        public double Scale=1.28;
        public static readonly int[] Times={Session.DynamicInterval,180,300};
        public static readonly double[] Sizes={1.0,1.28,1.65};
        public Preferences Copy() => (Preferences)MemberwiseClone();
        public static Uri Address(string s)
        {
            Uri uri;
            if(string.IsNullOrWhiteSpace(s) || !Uri.TryCreate(s.Trim(),UriKind.Absolute,out uri) ||
               uri.UserInfo!="" || uri.Query!="" || uri.Fragment!="" ||
               !(uri.Scheme=="https" || (uri.Scheme=="http" && uri.IsLoopback)))
                throw new StudyException("请使用 HTTPS 接口地址，本机服务可用 HTTP");
            string path=uri.AbsolutePath.TrimEnd('/');
            if(path.Length==0) path="/v1";
            if(!path.EndsWith("/responses",StringComparison.Ordinal)) path+="/responses";
            return new Uri(uri.GetLeftPart(UriPartial.Authority)+path);
        }
        [ScriptIgnore] public Uri Target => Address(Endpoint);
        [ScriptIgnore] public Uri ModelListTarget=>new Uri(Target,"models");
        [ScriptIgnore] public bool Official => Target==Address(OpenAI);
        [ScriptIgnore] public string Name => Official?"OpenAI":Target.IdnHost;
        [ScriptIgnore] public string EffectiveKey=>string.IsNullOrEmpty(ApiKey)&&Official ?
            (Environment.GetEnvironmentVariable("OPENAI_API_KEY")??"").Trim():ApiKey;
        public static bool ValidModelId(string name)=>!string.IsNullOrWhiteSpace(name) && name.Length<=120 &&
            Regex.IsMatch(name,@"\A[\w.\-:/]+\z");
        public void Validate()
        {
            if(Source!=Mode.Local && Source!=Mode.Cloud) throw new StudyException("请选择共读方式");
            if(Array.IndexOf(Times,Interval)<0 || Array.IndexOf(Sizes,Scale)<0) throw new StudyException("请检查提问间隔和尺寸");
            Address(Endpoint);
            if(!ValidModelId(Model))
                throw new StudyException("请检查模型名称");
            if(Source==Mode.Cloud && string.IsNullOrWhiteSpace(EffectiveKey)) throw new StudyException("请填写 API Key，或选择本机识字");
            if(!string.IsNullOrEmpty(ApiKey)&&Regex.IsMatch(ApiKey,@"[^\x21-\x7E]")) throw new StudyException("请检查密钥中是否有空格或换行");
        }
        static string ConfigPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WeiWen","settings.bin");
        static readonly byte[] Purpose=Encoding.UTF8.GetBytes("WeiWen.settings.v1");
        internal byte[] Encode()
        {
            var persisted=Copy();
            if(!Remember) persisted.ApiKey="";
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(persisted));
            try {return ProtectedData.Protect(bytes,Purpose,DataProtectionScope.CurrentUser);}
            finally {Array.Clear(bytes,0,bytes.Length);}
        }
        public void Save()
        {
            string file=ConfigPath;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var data=Encode();
            File.WriteAllBytes(file+".part",data);
            if(File.Exists(file)) File.Replace(file+".part",file,null);
            else File.Move(file+".part",file);
        }
        internal static Preferences Decode(byte[] data)
        {
            byte[] bytes=ProtectedData.Unprotect(data,Purpose,DataProtectionScope.CurrentUser);
            try
            {
                string json=Encoding.UTF8.GetString(bytes);
                var p=new JavaScriptSerializer().Deserialize<Preferences>(json);
                if(!json.Contains("\"Format\":3"))
                {
                    if(!json.Contains("\"Format\":2"))p.Source=Mode.Local;
                    p.Interval=Session.DynamicInterval;
                    if(p.Official)p.Model=OpenAiReader.DefaultModel;
                    p.Format=3;
                }
                if(!p.Remember) p.ApiKey="";
                if(p.Source==Mode.Cloud && p.EffectiveKey.Length==0) p.Source=Mode.Local;
                p.Validate(); return p;
            }
            finally{Array.Clear(bytes,0,bytes.Length);}
        }
        public static Preferences Load()
        {
            try {if(File.Exists(ConfigPath)) return Decode(File.ReadAllBytes(ConfigPath));}
            catch(Exception) { /* A different Windows account or a damaged file must revert to offline. */ }
            return new Preferences();
        }
    }
}
