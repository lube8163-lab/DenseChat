using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace DenseChat {
internal static class Platform {
    public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    public const string FileName="Qwen3.8-27B-Q4_K_M.gguf";
    public const long Bytes=16810714592;
    public const string Hash="3fcd6dc9d5e83704bf9007845227319b185d5c9e1726d0343f23031b1daa6b48";
    public const string Url="https://huggingface.co/kabe0515/memt-Qwen3.8-27b-nf4-gguf/resolve/9819ed9c19dfd0d1ca832fb4823f0cfdcf73d918/"+FileName;
    [StructLayout(LayoutKind.Sequential)] struct Memory { public uint size,load; public ulong total,available,tf,af,tv,av,ex; }
    [DllImport("kernel32",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Memory x);
    [DllImport("kernel32")] static extern bool IsProcessorFeaturePresent(uint f);
    internal static int CpuBlocks(bool fast,int total,int free){
        int minimum=fast?11250:11060;
        if(total<12160||free<minimum)
            throw new InvalidOperationException(string.Format("{0}は RTX 5070 12 GB、空き VRAM {1:N0} MiB 以上が必要です。現在 {2:N0} MiB。",fast?"高速（実験）":"通常",minimum,free));
        return !fast||free>=11500?7:free>=11350?10:12;
    }
    public static string SelectGPU(bool fast,out int blocks) {
        var m=new Memory(); m.size=(uint)Marshal.SizeOf(m);
        if(!GlobalMemoryStatusEx(ref m)) throw new Win32Exception();
        if(m.available/1048576<15800 || m.total/1048576<31000) throw new Exception("RAM は 32 GiB、空き 15,800 MiB 以上が必要です。現在の空き "+(m.available/1048576)+" MiB");
        if(!IsProcessorFeaturePresent(41)) throw new Exception("この版には AVX-512F 対応 CPU と OS が必要です。");
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe"),
            "--query-gpu=name,uuid,memory.total,memory.free,temperature.gpu --format=csv,noheader,nounits") {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(start)) {
            if(!p.WaitForExit(8000)){p.Kill();p.WaitForExit();throw new Exception("GPU の応答がありません。");}
            var g=p.StandardOutput.ReadToEnd().Split('\n').Select(t=>t.Split(',').Select(q=>q.Trim()).ToArray())
                .Where(x=>x.Length==5 && x[0]=="NVIDIA GeForce RTX 5070").ToList();
            if(g.Count!=1)throw new Exception("RTX 5070（12 GB）を 1 枚識別できる環境が必要です。");
            var a=g[0];
            blocks=CpuBlocks(fast,int.Parse(a[2]),int.Parse(a[3]));
            if(int.Parse(a[4])>=83)throw new Exception("GPU が高温です。冷えてから再試行してください。");
            return a[1];
        }
    }
    public static string Hex(byte[] bytes) {return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
    public static void Check(Stream input,Stream output,long expected,string wanted,Action<string> progress,CancellationToken ct) {
        var buf=new byte[4*1024*1024]; long n=0; int status=-1;
        using(var sha=new SHA256Cng()) {
            for(;;){
                ct.ThrowIfCancellationRequested();
                int len=input.Read(buf,0,buf.Length);
                if(len==0)break;
                n+=len;if(n>expected)throw new IOException("指定の重みより大きいデータです。");
                sha.TransformBlock(buf,0,len,null,0);
                if(output!=null)output.Write(buf,0,len);
                int now=(int)(n*100/expected);
                if(now!=status){status=now;progress((output==null?"重みを照合中  ":"取得・照合中  ")+now+" %");}
            }
            sha.TransformFinalBlock(buf,0,0);
            ct.ThrowIfCancellationRequested();
            if(n!=expected||Hex(sha.Hash)!=wanted)throw new IOException("容量または SHA-256 が異なります。README 記載の重みを選んでください。");
        }
    }
    public static void Store(Stream input,string path,long n,string hash,Action<string> progress,CancellationToken ct){
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".part";
        if(File.Exists(path))throw new IOException("保存先には既にファイルがあります。");
        bool owned=false;
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                owned=true;
                Check(input,f,n,hash,progress,ct);
                f.Flush(true);
            }
            ct.ThrowIfCancellationRequested(); File.Move(tmp,path);owned=false;
        }finally{if(owned)File.Delete(tmp);}
    }
    public static bool Trusted(Uri u){
        var host=u.DnsSafeHost;
        return u.Scheme=="https"&&u.Port==443&&u.UserInfo==""&&(host=="huggingface.co"||host.EndsWith(".huggingface.co",StringComparison.Ordinal)||host.EndsWith(".hf.co",StringComparison.Ordinal));
    }
    public static string Local(string f){
        var path=Path.GetFullPath(f);
        if(path.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)throw new IOException("PC 内の固定ドライブを選んでください。");
        return path;
    }
    internal static HttpWebRequest DownloadRequest(Uri uri){
        if(!Trusted(uri))throw new IOException("許可されていない転送先です。");
        // The direct compiler can inherit legacy TLS defaults. Use TLS 1.2 for the download.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(uri);
        req.AllowAutoRedirect=false;req.Proxy=null;
        req.Timeout=30000;req.ReadWriteTimeout=60000;req.UserAgent="DenseChat/0.4.0";
        return req;
    }
    public static void Fetch(string path,Action<string> progress,CancellationToken ct){
        path=Local(path);
        if(File.Exists(path))throw new IOException("上書きはできません。新しい保存先を指定してください。");
        if(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace<17L*1073741824L)throw new IOException("保存先に 17 GiB 以上の空きが必要です。");
        var uri=new Uri(Url);
        for(int i=0;i<7;i++){
            ct.ThrowIfCancellationRequested();
            if(!Trusted(uri))throw new IOException("許可されていない転送先です。");
            var req=DownloadRequest(uri);
            using(ct.Register(req.Abort))
            using(var r=(HttpWebResponse)req.GetResponse()){
                if((int)r.StatusCode>=300&&(int)r.StatusCode<400){uri=new Uri(uri,r.Headers["Location"]);continue;}
                if(r.StatusCode!=HttpStatusCode.OK||(r.ContentLength>=0&&r.ContentLength!=Bytes))throw new IOException("取得元が指定サイズのファイルを返しませんでした。");
                Store(r.GetResponseStream(),path,Bytes,Hash,progress,ct);return;
            }
        }
        throw new IOException("転送回数が多すぎます。");
    }
}
}
