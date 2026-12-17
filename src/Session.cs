using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DenseChat {
internal class Sample {
    public string mode, prompt, name, text="", stop="interrupted";
    public int input, limit, count, cached, predicted, reused;
    public bool truncated, reuse;
    public List<int> ids=new List<int>();
    public List<double> idMs=new List<double>(), displayMs=new List<double>();
    public double startMs,firstMs,bodyMs,lastMs,endMs,engineMs,throughput,serverRate;
    public int proposed,accepted,erased;
    public double cancelMs;
    public string Metric(){
        return string.Format("{0:N1} tok/s   ·   {1:N0} ID   ·   初表示 {2:N2} 秒   ·   完了 {3:N2} 秒",throughput,count,firstMs/1000,endMs/1000);
    }
}

internal sealed class Session:IDisposable {
    public static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=8388608};
    public static readonly Stopwatch Life=Stopwatch.StartNew();
    public static double Now {get{return Life.Elapsed.TotalMilliseconds;}}
    public bool Audit, Stock;
    public bool Fast {get;private set;}
    public int Blocks {get;private set;}=7;
    public bool Compact {get{return Blocks>7;}}
    public string Mode {get{return !Fast?"通常":Compact?"高速（実験） CPU分担増 "+Blocks:"高速（実験）";}}
    public void ChangeMode(bool fast){
        if(Fast==fast)return;
        Reset();
        Blocks=7;Fast=fast;
    }
    public string LastError="";
    public List<string> Log=new List<string>();
    public List<Map> Boot=new List<Map>();
    string host,key;
    int ctx;
    Process server;
    FileStream model;
    IntPtr job;
    readonly object gate=new object();
    [DllImport("kernel32",SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attr,string name);
    [DllImport("kernel32",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
    [DllImport("kernel32",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr j,int t,byte[] b,int n);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr p,ref int s,bool sort,int family,int kind,uint reserved);
    static bool OwnPort(int port,int pid){
        int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
        if(size<=0)return false;
        IntPtr buf=Marshal.AllocHGlobal(size);
        try{
            if(GetExtendedTcpTable(buf,ref size,false,2,3,0)!=0)return false;
            int count=Marshal.ReadInt32(buf);
            for(int j=0;j<count;j++){
                int i=4+24*j;
                if(Marshal.ReadInt32(buf,i+4)==0x0100007F && 256*Marshal.ReadByte(buf,i+8)+Marshal.ReadByte(buf,i+9)==port && Marshal.ReadInt32(buf,i+20)==pid)return true;
            }
            return false;
        }finally{Marshal.FreeHGlobal(buf);}
    }
    volatile HttpWebRequest pending;
    // Abort the HTTP stream, then drain the server queue through the erase action.
    public void CancelStream(){
        var request=pending;
        if(request!=null)request.Abort();
    }
    public int ClearCanceled(){
        try{
            if(server==null || server.HasExited || !OwnPort(new Uri(host).Port,server.Id))return -1;
            using(var r=Open("/slots/0?action=erase",new { },4500))
            using(var f=new StreamReader(r.GetResponseStream(),Encoding.UTF8)){
                var answer=Json.Deserialize<Map>(f.ReadToEnd());
                if(r.StatusCode==HttpStatusCode.OK && answer.ContainsKey("id_slot") &&
                    Int(answer,"id_slot")==0 && Int(answer,"n_erased")>0)return Int(answer,"n_erased");
            }
        }catch(Exception){}
        return -1;
    }
    public void Abort(){ lock(gate){if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}} }
    public void Reset(){
        lock(gate) {
            if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}
            if(server!=null){
                try{if(!server.HasExited)server.Kill();}catch(InvalidOperationException){}
                server.WaitForExit();server.Dispose();server=null;
            }
            ctx=0;
        }
    }
    public void Dispose(){Reset();if(model!=null){model.Dispose();model=null;}}
    void ReadLog(object sender,DataReceivedEventArgs e){
        if(e.Data==null)return;
        if(Audit)lock(Log)Log.Add(e.Data.Replace(key,"(key)"));
        if(e.Data.IndexOf("error",StringComparison.OrdinalIgnoreCase)>=0)LastError=e.Data.Replace(key,"(key)");
    }
    public static void Capacity(int n,int requested,int ctx){
        if(requested<=0||n<1||(long)n+requested>ctx)
            throw new InvalidOperationException(string.Format("枠が足りません。履歴を含む入力 {0:N0} ＋ 思考・回答 {1:N0} で {2:N0} 必要です（現在 {3:N0}）。自動で削除しません。",n,requested,(long)n+requested,ctx));
    }
    public void Ensure(string path,int size,Action<string> status,CancellationToken ct){
        if(size!=2048&&size!=8192)throw new ArgumentException("対応する文脈は 2,048 または 8,192 です。");
        if(Fast&&(Stock||size!=8192))throw new InvalidOperationException("高速（実験）は文脈 8,192 専用です。設定を確認してください。");
        path=Platform.Local(path);
        if(model!=null&&model.Name!=path)Dispose();
        if(server!=null&&!server.HasExited&&ctx==size&&OwnPort(new Uri(host).Port,server.Id))return;
        Reset();
        var a=new Map{{"begin",Now},{"ctx",size},{"standard",Stock}};Boot.Add(a);
        if(model==null) {
            FileStream f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
            try{
                if(f.Length!=Platform.Bytes)throw new IOException("非対応です。Qwen3.8-27B-Q4_K_M.gguf（16,810,714,592 バイト）を指定してください。");
                Platform.Check(f,null,Platform.Bytes,Platform.Hash,status,ct);
                model=f;
            }catch{f.Dispose();throw;}
        }
        a["checked"]=Now;
        status("RTX 5070 にモデルを配置しています…");
        int blocks;
        var uuid=Platform.SelectGPU(Fast,out blocks);
        Blocks=blocks;a["mode"]=Mode;a["blocks"]=Blocks;
        if(Fast){
            string rank=Path.Combine(Platform.Home,"engine","rank.txt");
            using(var f=File.OpenRead(rank))
            using(var sha=new SHA256Cng())
                if(f.Length!=1625429||Platform.Hex(sha.ComputeHash(f))!="2e008996ec1749c1276d66d24770c1a5e913c7028bee179b2642fe03af82a481")
                    throw new IOException("高速モードの語彙表が異なります。ZIP を再展開してください。");
        }
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        host="http://127.0.0.1:"+port;
        byte[] secret=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(secret);
        key=Platform.Hex(secret);
        string wd=Path.Combine(Platform.Home,Stock?"control":"engine");
        string binaries=Fast?Path.Combine(Platform.Home,"fast"):wd;
        var start=new ProcessStartInfo(Path.Combine(binaries,Stock?"llama-server.exe":"Dense-Engine.exe"),
            "-m \""+path+"\" --threads-http 2 --host 127.0.0.1 --port "+port+" --offline --no-ui --no-slots --spec-type draft-mtp -c "+size+
            " -np 1 -b 512 -ub 256 -t 8 -tb 8 -fa auto -lm none -ctk f16 -ctv f16 -cram 0 --no-context-shift -fit off --log-verbosity 4 -dev CUDA0 -sm none "+
            (Stock?"-ngl 44":@"-ngl 999 -ot ^blk\.[0-9]+\.ffn_(gate|up|down)\.weight$=CPU")+
            " --spec-draft-n-max "+(Fast?"4":"2")+" --spec-draft-n-min 1 --spec-draft-p-min 0 --spec-draft-type-k f16 --spec-draft-type-v f16 --spec-draft-sampling greedy"){
            WorkingDirectory=wd,CreateNoWindow=true,UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true,
            StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8};
        var env=start.EnvironmentVariables;
        foreach(var k in env.Keys.Cast<string>().ToList())
            if(new[]{"DENSE_","DENSE15","DENSE16","P17_","D22_","V21","LLAMA_","GGML_","HF_","CUDA_","OMP_","KMP_"}.Any(prefix=>k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))env.Remove(k);
        env["PATH"]=(Fast?binaries+";":"")+wd+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        env["CUDA_VISIBLE_DEVICES"]=uuid; env["CUDA_DEVICE_ORDER"]="PCI_BUS_ID";env["LLAMA_API_KEY"]=key;
        if(!Stock) {
            env["DENSE_V4_ROW4"]="1";env["DENSE_V4_TAIL"]="split";env["DENSE_STREAM_UP"]="1";
            env["DENSE_UP_PREFETCH_MIB"]=Fast?"101":"98";env["DENSE_COMPACT_FFN"]="1";
            env["DENSE_QCPU"]="1";env["DENSE_FUSE"]="2";
            int pivot=size==2048?30:33;
            env["DENSE_CHANNEL_BLOCKS"]=string.Join(",",Enumerable.Range(0,64).Select(i=>i<pivot?0:i==pivot?(size==2048?24:61):Blocks));
        }
        lock(gate){
            ct.ThrowIfCancellationRequested();
            job=CreateJobObject(IntPtr.Zero,null);
            byte[] limits=new byte[144];limits[17]=0x20; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE, x64
            if(job==IntPtr.Zero||!SetInformationJobObject(job,9,limits,limits.Length))throw new Win32Exception();
            server=new Process{StartInfo=start};server.ErrorDataReceived+=ReadLog;server.OutputDataReceived+=ReadLog;
            LastError="";a["launch"]=Now;
            try{server.Start();}catch{server.Dispose();server=null;throw;}
            if(!AssignProcessToJobObject(job,server.Handle))throw new Win32Exception();
            a["pid"]=server.Id;
            server.BeginOutputReadLine();server.BeginErrorReadLine();
        }
        while(Now-Convert.ToDouble(a["launch"])<180000){
            ct.ThrowIfCancellationRequested();
            if(server.HasExited)throw new Exception("エンジンが終了しました（"+server.ExitCode+"）。ドライバー、VC++ x64、空き容量を確認してください。"+LastError);
            if(OwnPort(port,server.Id)){
                try{
                    using(var req=Open("/health",null,1500)){
                        if(req.StatusCode==HttpStatusCode.OK){
                            {
                                if(NoKey())throw new Exception("ローカル認証を確認できません。");
                            }
                            a["ready"]=Now;ctx=size;return;
                        }
                    }
                }catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();}
            }
            Thread.Sleep(90);
        }
        throw new TimeoutException("エンジンの準備がタイムアウトしました。"+LastError);
    }
    bool NoKey(){
        try{using(var r=Open("/tokenize",new {content="ok"},3000,false)){return true;}}
        catch(WebException e){
            using(var r=e.Response as HttpWebResponse){
                if(r!=null && r.StatusCode==HttpStatusCode.Unauthorized)return false;
                throw;
            }
        }
    }
    HttpWebResponse Open(string route,object body,int timeout,bool auth=true){
        var req=(HttpWebRequest)WebRequest.Create(host+route);req.Proxy=null;req.AllowAutoRedirect=false;
        req.Timeout=timeout;req.ReadWriteTimeout=timeout;req.ServicePoint.Expect100Continue=false;
        if(route=="/completion")pending=req;
        if(auth)req.Headers["Authorization"]="Bearer "+key;
        if(body!=null){
            req.Method="POST";req.ContentType="application/json";
            byte[] b=Encoding.UTF8.GetBytes(Json.Serialize(body));req.ContentLength=b.Length;
            using(var stream=req.GetRequestStream())stream.Write(b,0,b.Length);
        }
        return (HttpWebResponse)req.GetResponse();
    }
    Map Call(string route,object body){
        using(var r=Open(route,body,30000))
        using(var s=new StreamReader(r.GetResponseStream(),Encoding.UTF8))return Json.Deserialize<Map>(s.ReadToEnd());
    }
    public static string NormalizeInput(string message){
        message=message.Replace("\r\n","\n").Replace('\r','\n');
        if(string.IsNullOrWhiteSpace(message))throw new ArgumentException("質問を入力してください。");
        if(message.Contains("<|im_start|>")||message.Contains("<|im_end|>")||message.Contains("<|endoftext|>"))
            throw new ArgumentException("会話の区切り記号はメッセージに含められません。");
        return message;
    }
    internal const string UserStart="<|im_start|>user\n", ReplyStart="<|im_end|>\n<|im_start|>assistant\n<think>\n";
    internal static string RestoreInput(string history,string message,string t){
        // This pinned GGUF applies |trim to the user slot. Only missing whitespace at
        // its edges can be restored. Never search the system prompt for a loose match.
        int i=t.IndexOf(UserStart,StringComparison.Ordinal);
        int j=i+UserStart.Length,k=t.Length-ReplyStart.Length;
        if(i<0||j>=k||!t.EndsWith(ReplyStart,StringComparison.Ordinal)||
           t.IndexOf("<|im_end|>",j,StringComparison.Ordinal)!=k)
            throw new InvalidDataException("会話の区切りを確認できません。送信を止めました。");
        string body=t.Substring(j,k-j);
        if(!string.Equals(body,message,StringComparison.Ordinal)){
            int pos=message.IndexOf(body,StringComparison.Ordinal);
            if(pos<0||!string.IsNullOrWhiteSpace(message.Substring(0,pos))||
                !string.IsNullOrWhiteSpace(message.Substring(pos+body.Length)))
                throw new InvalidDataException("テンプレートが入力の本文を変更しました。送信を止めました。");
        }
        return (history.Length==0?t.Substring(0,i):history+"<|im_end|>\n")+UserStart+message+ReplyStart;
    }
    public int RestoredWhitespace;
    public string Render(string history,string message){
        message=NormalizeInput(message);
        var t=(string)Call("/apply-template",new{messages=new[]{new {role="user",content=message}},add_generation_prompt=true})["prompt"];
        var result=RestoreInput(history,message,t);
        if(Audit&&!t.Contains(message))RestoredWhitespace++;
        return result;
    }
    public static int Int(Map m,string k){return m.ContainsKey(k)?Convert.ToInt32(m[k]):0;}
    public void Generate(Sample s,bool force,Action<Sample> update,CancellationToken ct) {
        try{GenerateCore(s,force,update,ct);}
        finally{pending=null;}
    }
    void GenerateCore(Sample s,bool force,Action<Sample> update,CancellationToken ct){
        var a=(System.Collections.ICollection)Call("/tokenize",new{content=s.prompt,add_special=true,parse_special=true})["tokens"];
        s.mode=Mode;s.input=a.Count;Capacity(a.Count,s.limit,ctx);
        if(force && s.name=="main"&&s.input!=333)throw new Exception("固定試験の入力 ID 数が不正です。");
        ct.ThrowIfCancellationRequested();
        s.engineMs=Now-s.startMs;
        using(var res=Open("/completion",new {prompt=s.prompt,n_predict=s.limit,temperature=0,stream=true,seed=24068,cache_prompt=s.reuse,ignore_eos=force,return_tokens=true},240000))
        using(var stream=new StreamReader(res.GetResponseStream(),new UTF8Encoding(false,true))){
            string line;
            while((line=stream.ReadLine())!=null){
                var ms=Now-s.startMs;ct.ThrowIfCancellationRequested();
                if(!line.StartsWith("data:"))continue;
                var x=Json.Deserialize<Map>(line.Substring(5));
                if(x.ContainsKey("error"))throw new Exception("推論を完了できませんでした。入力とメモリの上限を確認してください。");
                if(x.ContainsKey("tokens"))foreach(object id in (System.Collections.IEnumerable)x["tokens"]){s.ids.Add(Convert.ToInt32(id));s.idMs.Add(ms);}
                s.count=s.ids.Count;
                string piece=x.ContainsKey("content")?(string)x["content"]:"";
                if(!string.IsNullOrEmpty(piece)){
                    s.text+=piece;
                    if(s.firstMs==0)s.firstMs=ms;

                    int pos=s.text.IndexOf("</think>",StringComparison.Ordinal);
                    if(s.bodyMs==0&&pos>=0&&s.text.Substring(pos+8).Trim().Length>0)s.bodyMs=ms;
                    update(s);
                    s.displayMs.Add(Now-s.startMs);
                }
                if((bool)x["stop"]){
                    s.endMs=Now-s.startMs;s.lastMs=s.idMs.Count>0?s.idMs.Last():s.endMs;
                    s.predicted=Int(x,"tokens_predicted");s.cached=Int(x,"tokens_cached");
                    s.stop=(string)x["stop_type"];s.truncated=(bool)x["truncated"];
                    var t=(Map)x["timings"];s.reused=Int(t,"cache_n");s.serverRate=Convert.ToDouble(t["predicted_per_second"]);
                    s.proposed=Int(t,"draft_n");s.accepted=Int(t,"draft_n_accepted");
                    if(s.idMs.Count>1&&s.lastMs>s.idMs[0])s.throughput=1000*(s.count-1)/(s.lastMs-s.idMs[0]);
                    if(s.truncated)throw new Exception("履歴の切り詰めを検出したため終了しました。");
                    return;
                }
            }
            throw new IOException("応答が途中で切れました。");
        }
    }
}
}
