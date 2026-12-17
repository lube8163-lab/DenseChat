using System;
using System.IO;
using System.Threading;
using System.Text;
namespace DenseChat {
internal static class Fixtures {
    public static void Check(){
        var temp=Path.Combine(Platform.Home,"probe-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        int passed=0;
        string target=Path.Combine(temp,"fixture.tmp");
        try{
            Action<bool> test=v=>{if(!v)throw new Exception("fixture "+passed);passed++;};
            string abc="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
            Action<string,CancellationToken> store=(s,c)=>Platform.Store(new MemoryStream(Encoding.ASCII.GetBytes(s)),target,3,abc,t=>{},c);
            foreach(var t in new[]{"ab","abcd","axc","cancel"}){
                try{store(t,new CancellationToken(t=="cancel"));throw new Exception("accepted invalid");}
                catch(IOException){}catch(OperationCanceledException){}
                test(Directory.GetFiles(temp).Length==0);
            }
            store("abc",CancellationToken.None);test(File.ReadAllText(target)=="abc");
            try{store("xyz",CancellationToken.None);throw new Exception("overwrite");}catch(IOException){}
            test(File.ReadAllText(target)=="abc");
            test(Platform.Trusted(new Uri(Platform.Url)));
            test(Platform.Trusted(new Uri("https://cas-bridge.xethub.hf.co/a")));
            foreach(string f in new[]{"http://huggingface.co/a","https://huggingface.co.example.org","https://example.org@huggingface.co","https://127.0.0.1/x"})test(!Platform.Trusted(new Uri(f)));
            test(Platform.CpuBlocks(false,12227,11060)==7);
            test(Platform.CpuBlocks(true,12227,11500)==7);
            test(Platform.CpuBlocks(true,12227,11499)==10);
            test(Platform.CpuBlocks(true,12227,11350)==10);
            test(Platform.CpuBlocks(true,12227,11349)==12);
            test(Platform.CpuBlocks(true,12227,11250)==12);
            foreach(bool fast in new[]{true,false}){
                try{Platform.CpuBlocks(fast,12227,fast?11249:11059);throw new Exception("low VRAM");}
                catch(InvalidOperationException){passed++;}
            }
            Session.Capacity(6144,2048,8192);
            try{Session.Capacity(6145,2048,8192);throw new Exception("overflow");}catch(InvalidOperationException){passed++;}
            string pre="<|im_start|>system\ncontext<|im_end|>\n";
            foreach(string raw in new[]{"自己紹介して\r\n","  質問です \n\n    a  b \t \r\n","\t code\r    indented\n\n","hello","　全角　","hello\r\n\r\nworld"}){
                string msg=Session.NormalizeInput(raw);
                test(!msg.Contains("\r"));
                string t=pre+Session.UserStart+msg.Trim()+Session.ReplyStart;
                string slot=Session.UserStart+msg+Session.ReplyStart;
                test(Session.RestoreInput("",msg,t)==pre+slot);
                test(Session.RestoreInput("prior",msg,t)=="prior<|im_end|>\n"+slot);
            }
            foreach(string raw in new[]{"<|im_start|>","x<|im_end|>","<|endoftext|>"," \t\r\n　"}){
                try{Session.NormalizeInput(raw);test(false);}catch(ArgumentException){test(true);}
            }
            foreach(string bad in new[]{Session.UserStart+"x"+Session.ReplyStart,Session.UserStart+"x<|im_end|>y"+Session.ReplyStart,Session.UserStart+"x y","x y"+Session.ReplyStart}){
                try{Session.RestoreInput("","x y",bad);test(false);}catch(InvalidDataException){test(true);}
            }
            using(var meter=new Meter()){
                var sample=new Sample{count=2,idMs={500,500}};
                meter.Begin(false,8192,0);meter.Observe(sample,false);
                test(meter.Rate==0&&!meter.CanSave);
                sample.count=5;sample.idMs.AddRange(new double[]{1000,1000,1500});
                meter.Observe(sample,true);
                test(meter.Rate==4.0&&meter.Points==2&&meter.CanSave);
                meter.Reset();test(!meter.CanSave&&meter.Points==0);
            }
            File.WriteAllText(Path.Combine(Platform.Home,"selftest.txt"),"passed "+passed);
        }catch(Exception e){File.WriteAllText(Path.Combine(Platform.Home,"selftest.txt"),e.ToString());Environment.ExitCode=1;}
        finally{File.Delete(target);Directory.Delete(temp);}
    }
}
}
