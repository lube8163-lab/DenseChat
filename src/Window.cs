using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using Map=System.Collections.Generic.Dictionary<string,object>;

[assembly: AssemblyVersion("0.4.0.0")]
[assembly: AssemblyFileVersion("0.4.0.0")]
[assembly: AssemblyTitle("Dense Chat")]
namespace DenseChat {
internal sealed class TranscriptBox:RichTextBox {
    internal int RejectedDeletes;
    protected override void WndProc(ref Message m){
        const int WM_CLEAR=0x0303;
        if(m.Msg==WM_CLEAR&&ReadOnly){
            // A read-only transcript cannot accept a selection deletion.
            RejectedDeletes++;m.Result=IntPtr.Zero;return;
        }
        base.WndProc(ref m);
    }
    public void WriteDisplay(Action update){
        // Synchronous UI-thread edits only. Never await or pump messages here.
        ReadOnly=false;
        try{update();ClearUndo();}
        finally{ReadOnly=true;}
    }
}

internal sealed partial class Window:Form {
    readonly Session client=new Session();
    readonly string plan;
    protected override bool ShowWithoutActivation{ get{return plan!=null;} }
    string path="",history="";
    bool active,closePending,validCache;
    readonly List<Turn> turns=new List<Turn>();
    internal class Turn {public string user,answer,stats,mode; public bool pending,canceled,limited,streaming;}
    readonly TextBox input=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=500000,BorderStyle=BorderStyle.None};
    readonly TranscriptBox transcript=new TranscriptBox{MaxLength=Int32.MaxValue,BorderStyle=BorderStyle.None,ReadOnly=true,DetectUrls=false,BackColor=Color.White,HideSelection=false};
    readonly ComboBox context=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=94};
    readonly NumericUpDown output=new NumericUpDown{Minimum=1,Maximum=8192,Value=2048,Width=86,ThousandsSeparator=true};
    CancellationTokenSource cancel;
    void Wire(){
        choose.Click+=(o,e)=>{using(var d=new OpenFileDialog{Filter="GGUF モデル|*.gguf",FileName=Platform.FileName,CheckFileExists=true})if(d.ShowDialog(this)==DialogResult.OK)SelectModel(d.FileName);};
        fetch.Click+=async(o,e)=>await Download();
        modeButton.Click+=(o,e)=>{
            if(active)return;
            if(!client.Fast){
                if(SizeTokens!=8192){Error("高速（実験）には「設定」で文脈 8,192 を選んでください。");return;}
                if(plan==null&&MessageBox.Show(this,
                    "生成時に 8 層の FFN を省き、最大 4 候補を検証します。\n回答や精度が変わり、誤りや繰り返しが増えることがあります。速度は保証されません。\n\n文脈は 8,192 専用です。会話は保持し、次の送信時に全履歴を処理します。\n高速（実験）に切り替えますか？",
                    "高速（実験）",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            }
            SwitchMode(!client.Fast);
        };
        clear.Click+=(o,e)=>NewChat();
        speed.Click+=async(o,e)=>{if(MessageBox.Show(this,client.Mode+"（文脈 "+BenchContext.ToString("N0")+"）で暖機し、333 入力から 192 トークンを生成します。\n会話は保持し、次の発言時に履歴を再処理します。","速度テスト",MessageBoxButtons.OKCancel)==DialogResult.OK)await Execute("main","",true);};
        input.KeyDown+=async(o,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(send.Enabled)await Execute("chat",input.Text);}};
        send.Click+=async(o,e)=>await Execute("chat",input.Text);
        stop.Click+=(o,e)=>Cancel();
        showThoughts.CheckedChanged+=(o,e)=>Render();
        FormClosing+=(o,e)=>{if(active){e.Cancel=true;closePending=true;Cancel();}};
        FormClosed+=(o,e)=>{client.Dispose();clock.Dispose();tips.Dispose();textFont.Dispose();header.Dispose();labelFont.Dispose();smallFont.Dispose();};

    }
    public Window(string planFile){
        plan=planFile;if(plan!=null){Opacity=0;ShowInTaskbar=false;client.Audit=true;}
        Build();
        if(plan=="__layout")Shown+=(o,e)=>LayoutTest();
        else if(plan!=null)Shown+=async(o,e)=>await RunChecks();
    }
    int SizeTokens{get{return context.SelectedIndex==0?8192:2048;}}
    void SelectModel(string name){
        if(path!=name)client.Dispose();
        path=name;validCache=false;file.Text=Path.GetFileName(name);status.Text="最初の送信時にモデルを照合して読み込みます。";
        status.ForeColor=Ui.Mid;Settings(false);Render();SetBusy(active);
        if(plan==null&&!active&&Visible)input.Focus();
    }
    int BenchContext{get{return client.Fast?8192:2048;}}
    void SwitchMode(bool fast){
        if(active)return;
        client.ChangeMode(fast);validCache=false;
        bench=null;meter.Reset();Summary();Render();SetBusy(false);
        tips.SetToolTip(status,null);status.ForeColor=fast?Ui.Warn:Ui.Mid;
        status.Text=fast?"高速（実験）　8 層の FFN を省略します。回答と精度が変わる可能性があります。":"通常に戻しました。次の送信時に全履歴を処理します。";
        if(plan==null)input.Focus();
    }
    void NewChat(){
        client.ChangeMode(false);SetBusy(false);
        history="";bench=null;Summary();input.Clear();turns.Clear();validCache=false;Render();
        meter.Reset();save.Enabled=false;status.ForeColor=Ui.Mid;status.Text="送信する履歴は空です。";if(plan==null)input.Focus();
    }
    void SetBusy(bool value){
        active=value;
        choose.Enabled=clear.Enabled=fetch.Enabled=modeButton.Enabled=output.Enabled=!value;
        context.Enabled=!value&&!client.Fast;
        speed.Enabled=!value&&path.Length>0;
        stop.Enabled=stop.Visible=value;send.Visible=!value;
        save.Enabled=!value&&meter.CanSave;
        back.Enabled=!value;
        input.Enabled=path.Length>0;input.ReadOnly=value;
        RefreshComposer();
    }
    void Cancel(){
        if(!active||cancel==null)return;
        cancel.Cancel();client.CancelStream();if(closePending)client.Abort();stop.Enabled=false;status.Text="停止しています…";
    }
    void Line(string s,Color color,Font f){
        transcript.SelectionStart=transcript.TextLength;transcript.SelectionLength=0;transcript.SelectionColor=color;transcript.SelectionFont=f;transcript.AppendText(s);
    }
    void Render(){transcript.WriteDisplay(RenderContent);}
    void RenderContent(){
        transcript.Text=string.Empty;
        if(bench!=null){RenderBenchmark();return;}
        if(turns.Count==0){
            Line("›  DENSE CHAT    /    LOCAL SESSION\n\n",Sea,labelFont);
            bool ready=path.Length>0;
            Line(ready?"何を試してみますか？\n":"ローカルモデルを選択\n",Ink,header);
            Line(ready?"質問を送ると、ここに応答が流れます。\n":"「GGUF を選択」から手元のモデルを開きます。\n",Ui.Mid,textFont);
            Line(ready?"「速度テスト」で 333 入力・192 出力の固定条件も測れます。":"ファイルがない場合のみ「モデルを取得」を使います。",Ui.Mid,textFont);
            return;
        }
        int number=0;
        foreach(var t in turns){
            Line("›  YOU    /    "+(++number).ToString("00")+(t.mode==null?"":"    "+t.mode)+"\n",Ui.Violet,labelFont);
            Line(t.user+(t.user.EndsWith("\n",StringComparison.Ordinal)?"\n":"\n\n"),Ink,textFont);
            if(t.pending){
                Line("›  QWEN    /    27B\n",Sea,labelFont);
                Line("入力を処理しています…",Ui.Mid,textFont);
                continue;
            }
            int end=t.answer.IndexOf("</think>",StringComparison.Ordinal);
            if(showThoughts.Checked){
                Line("·  THINKING\n",Ui.Low,labelFont);
                Line((end<0?t.answer:t.answer.Substring(0,end))+(end<0&&t.streaming?"":"\n"),Ui.Mid,textFont);
            }
            if(end>=0){
                Line("›  QWEN    /    27B",Sea,labelFont);
                Line((t.stats??"")+"\n",Ui.Mid,smallFont);
                Line(t.answer.Substring(end+8).TrimStart('\r','\n'),Ink,textFont);
            }else if(!showThoughts.Checked){
                Line("›  QWEN    /    27B\n",Sea,labelFont);
                Line(t.streaming?"思考中…":"思考のみ",Ui.Mid,textFont);
            }
            if(t.canceled||t.limited)Line(t.canceled?"\n［停止］":"\n［回答上限］",Ui.Warn,textFont);
            if(!t.streaming)Line("\n\n",Ink,textFont);
        }
        transcript.SelectionStart=transcript.TextLength;transcript.ScrollToCaret();
    }
    void Progress(string text){Invoke((Action)(()=>{if(!cancel.IsCancellationRequested){status.Text=text;meter.Loading(text);if(bench!=null&&!text.Contains("%"))BenchStatus(text);}}));}
    void Finish(){
        clock.Stop();SetBusy(false);cancel.Dispose();cancel=null;
        if(closePending)BeginInvoke((Action)Close);else if(plan==null)input.Focus();
    }
    async Task Download(){
        if(MessageBox.Show(this,"Hugging Face から指定の重み 16.81 GB を取得します。\n取得にはインターネット接続と空き 17 GiB が必要です。\nREADME と配布元の利用条件をご確認ください。","モデルの取得",MessageBoxButtons.OKCancel,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        using(var d=new SaveFileDialog{OverwritePrompt=false,Filter="GGUF モデル|*.gguf",FileName=Platform.FileName}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            string dest=d.FileName;
            cancel=new CancellationTokenSource();SetBusy(true);
            try{
                status.Text="取得を開始しています…";
                await Task.Run(()=>Platform.Fetch(dest,Progress,cancel.Token));SelectModel(dest);
            }catch(Exception e){status.Text=cancel.IsCancellationRequested?"取得を中止しました。":"取得失敗　"+e.Message;}
            finally{Finish();}
        }
    }
    readonly List<Sample> results=new List<Sample>();
    static string SpeedText(){
        using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("speed.txt"))
        using(var r=new StreamReader(f,Encoding.UTF8))return r.ReadToEnd();
    }
    void StreamToView(Turn turn,Sample sample,int stopAfter){
        if(cancel.IsCancellationRequested)return;
        int old=turn.answer.Length;
        turn.answer=sample.text;
        if(turn.answer.IndexOf("</think>",StringComparison.Ordinal)>=0 && old<=turn.answer.IndexOf("</think>",StringComparison.Ordinal)+8)Render();
        else {
            bool thought=!turn.answer.Contains("</think>");
            if(!thought||showThoughts.Checked){
                // Append only the delivered fragment. Never clear a selection per token.
                transcript.WriteDisplay(()=>Line(turn.answer.Substring(old),thought?Ui.Mid:Ink,textFont));
                transcript.ScrollToCaret();
            }
        }
        status.Text=turn.answer.Contains("</think>")?"回答を表示しています…":"思考中…";
        if(stopAfter>0&&sample.count>=stopAfter)stop.PerformClick();
    }
    async Task Execute(string name,string message,bool diagnostic=false,int stopAfter=0,string raw=null) {
        if(active)return;
        status.ForeColor=Ui.Mid;tips.SetToolTip(status,null);
        if(!diagnostic&&raw==null){
            try{message=Session.NormalizeInput(message);}
            catch(ArgumentException e){Error(e.Message);return;}
        }
        double click=Session.Now;
        var s=new Sample{name=name,startMs=click,limit=diagnostic?192:(int)output.Value};
        int ctx=diagnostic?BenchContext:SizeTokens;
        cancel=new CancellationTokenSource();var ct=cancel.Token;SetBusy(true);
        meter.Begin(diagnostic,ctx,s.startMs);clock.Start();
        var turn=new Turn{user=message,answer="",pending=true};
        string draft=input.Text;
        if(!diagnostic){bench=null;Summary();turns.Add(turn);input.Clear();Render();}
        else SetBench(new BenchReport{phase="測定を準備しています…"});
        status.Text="準備中…";bool started=false;
        try{
            await Task.Run(()=>{
                client.Ensure(path,ctx,Progress,ct);
                Invoke((Action)(()=>{
                    turn.mode=client.Fast?(client.Compact?"FAST EXP   /   CPU+"+client.Blocks:"FAST EXP"):"NORMAL";
                    meter.Fast=client.Fast;meter.Blocks=client.Blocks;
                    Summary();
                }));
                if(diagnostic){
                    validCache=false;
                    Progress("速度テストのため暖機中…");
                    var w=new Sample{name="warm",prompt="Give three examples of units of time.",startMs=Session.Now,limit=8};
                    client.Generate(w,true,v=>{},ct);
                    if(client.Audit)results.Add(w);
                    Thread.Sleep(1000);ct.ThrowIfCancellationRequested();
                    s.startMs=Session.Now;s.prompt=SpeedText();Progress("速度テスト中　333 入力 → 192 出力");
                }else{
                    Progress("入力と履歴を処理しています…");
                    s.prompt=raw??client.Render(history,message);s.reuse=validCache&&history.Length>0;
                }
                client.Generate(s,diagnostic,v=>{
                    Invoke((Action)(()=>{
                        if(ct.IsCancellationRequested)return;
                        meter.Observe(v,false);
                        if(diagnostic)return;
                        if(!started){started=true;turn.pending=false;turn.streaming=true;Render();}
                        StreamToView(turn,v,stopAfter);
                    }));
                    ct.ThrowIfCancellationRequested();
                },ct);
            });
            ct.ThrowIfCancellationRequested();
            if(!diagnostic){
                turn.pending=false;
                turn.stats=string.Format("     {0:N2} tok/s   ·   {1:N0} tok   ·   {2:N2} s",s.throughput,s.count,s.endMs/1000);
                turn.streaming=false;turn.answer=s.text;turn.limited=s.stop!="eos";history=s.prompt+s.text;validCache=true;
                Render();
            }
            else BenchDone(s,click);
            status.Text=diagnostic?"会話の履歴は保持しています。次の送信時に再処理します。":
                (s.stop=="eos"?"回答が完了しました。":"思考・回答の上限に達しました。")+(s.bodyMs>0?"　本文開始 "+(s.bodyMs/1000).ToString("N2")+" 秒":"")+
                (s.proposed>0?"　 ·　MTP "+s.accepted+" / "+s.proposed+" 採用":"");
            meter.Observe(s,true);
        }catch(Exception ex){
            double before=Session.Now;
            if(ct.IsCancellationRequested && started && !closePending && !diagnostic){
                s.erased=await Task.Run(()=>client.ClearCanceled());
            }
            if(client.Fast||s.erased<=0)await Task.Run(()=>client.Reset());
            s.cancelMs=Session.Now-before;validCache=false;
            if(started){history=s.prompt+turn.answer;turn.streaming=false;turn.canceled=true;Render();}
            else if(!diagnostic){turns.Remove(turn);input.Text=draft;input.SelectionStart=input.TextLength;Render();}
            else SetBench(null);
            if(ct.IsCancellationRequested){
                s.stop="cancel";s.endMs=Session.Now-s.startMs;s.text=turn.answer;
                if(started)meter.Stopped(s.endMs);else meter.Reset();
                status.Text=started?"停止しました。次の送信時は受信済みの履歴から再構築します。":"停止しました。";
            }else{
                meter.Reset();Error(ex.Message);
                if(client.Audit)throw;
            }
        }finally{if(client.Audit)results.Add(s);Finish();}
    }
    async Task RunChecks(){
        string dest=Path.GetDirectoryName(Path.GetFullPath(plan));
        var report=new Map{{"boot",client.Boot},{"samples",results}};
        try{
            var m=Session.Json.Deserialize<Map>(File.ReadAllText(plan));
            client.Stock=Convert.ToBoolean(m["standard"]);
            SelectModel((string)m["path"]);
            foreach(Map a in (System.Collections.IEnumerable)m["steps"]){
                string id=(string)a["name"];
                if(id=="fast"||id=="normal"){
                    string prior=history;
                    if(client.Fast!=(id=="fast"))modeButton.PerformClick();
                    if(client.Fast!=(id=="fast")||prior!=history||validCache||meter.CanSave||context.Enabled==client.Fast)
                        throw new Exception("mode transition");
                    continue;
                }
                if(id=="new"){clear.PerformClick();if(history.Length>0||turns.Count!=0||client.Fast)throw new Exception("clear");continue;}
                input.Text=(string)a["message"];
                string raw=a.ContainsKey("raw")?(string)a["raw"]:null;
                if(a.ContainsKey("suffix"))raw=history+(string)a["suffix"];
                if(a.ContainsKey("same"))raw=results[results.Count-1].prompt;
                await Execute(id,input.Text,id=="main",Session.Int(a,"cancel"),raw);
                if(a.ContainsKey("snapshot")){
                    string tag=a["snapshot"] as string??"app";
                    if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"\A[a-z0-9-]{1,40}\z"))throw new ArgumentException("image name");
                    Snapshot(Path.Combine(dest,tag+".png"));
                    if(!meter.CanSave||Math.Abs(meter.Rate-results.Last().throughput)>1e-8)throw new InvalidOperationException("meter");
                    meter.Export(Path.Combine(dest,tag+"-speed.png"));
                    if(a.ContainsKey("thoughts")){
                        showThoughts.Checked=true;Snapshot(Path.Combine(dest,tag+"-thoughts.png"));showThoughts.Checked=false;
                    }
                }
                if(results.Count==0||results.Last().name!=id)throw new InvalidOperationException("No result");
                if(id!="main"&&history!=results.Last().prompt+results.Last().text)throw new InvalidOperationException("display state");
                if(results.Last().text.Contains("</think>")&&id!="main"&&!transcript.Text.Contains("QWEN    /    27B"))throw new InvalidOperationException("body presentation");
                if(id!="main"&&turns.Last().answer!=results.Last().text)throw new InvalidOperationException("partial state");
                if(id=="main"){
                    if(!back.Visible||!transcript.Text.Contains("DECODE")||!transcript.Text.Contains("LATENCY"))
                        throw new InvalidOperationException("benchmark result");
                    string prior=history;
                    back.PerformClick();
                    if(bench!=null||history!=prior||back.Visible||save.Enabled)throw new InvalidOperationException("chat restore");
                }
            }
            report["restored"]=client.RestoredWhitespace;
            report["rejectedDeletes"]=transcript.RejectedDeletes;
            if(transcript.RejectedDeletes!=0||!transcript.ReadOnly)throw new InvalidOperationException("transcript edit state");
            report["ok"]=true;
        }catch(Exception e){report["error"]=e.ToString();Environment.ExitCode=1;}
        finally{
            report["finishMs"]=Session.Now;
            client.Dispose();
            File.WriteAllText(Path.Combine(dest,"actual.json"),Session.Json.Serialize(report));
            File.WriteAllLines(Path.Combine(dest,"service.log"),client.Log);
            Close();
        }
    }
    [STAThread] static void Main(string[] args) {
        var started=Session.Now;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&args[0]=="--layout"&&Environment.GetEnvironmentVariable("DENSE_VERIFY")=="local"){Application.Run(new Window("__layout"));return;}
        if(args.Length==1&&args[0]=="--selftest"){Fixtures.Check();return;}
        if(args.Length==2&&args[0]=="--verify"){
            if(Environment.GetEnvironmentVariable("DENSE_VERIFY")!="local"){Environment.ExitCode=2;return;}
            var dir=Path.GetDirectoryName(Platform.Local(args[1]));
            if(new[]{"service.log","actual.json","app.png"}.Any(x=>File.Exists(Path.Combine(dir,x)))){Environment.ExitCode=3;return;}
            Application.Run(new Window(args[1]));return;
        }
        using(var win=new Window(null)){
            if(args.Length==2&&args[0]=="--model"){
                try{win.SelectModel(Platform.Local(args[1]));}
                catch(Exception e){win.Error(e.Message);}
            }
            Application.Run(win);
        }
    }
}
}
