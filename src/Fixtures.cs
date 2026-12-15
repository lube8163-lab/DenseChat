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
            Session.Capacity(6144,2048,8192);
            try{Session.Capacity(6145,2048,8192);throw new Exception("overflow");}catch(InvalidOperationException){passed++;}
            File.WriteAllText(Path.Combine(Platform.Home,"selftest.txt"),"passed "+passed);
        }catch(Exception e){File.WriteAllText(Path.Combine(Platform.Home,"selftest.txt"),e.ToString());Environment.ExitCode=1;}
        finally{File.Delete(target);Directory.Delete(temp);}
    }
}
}
