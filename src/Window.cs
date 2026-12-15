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

[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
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
    static readonly Color Ink=Color.FromArgb(24,43,56), Sea=Color.FromArgb(0,111,104), Pale=Color.FromArgb(238,245,243), Mist=Color.FromArgb(245,248,250);
    readonly Session client=new Session();
    readonly string plan;
    protected override bool ShowWithoutActivation{ get{return plan!=null;} }
    string path="",history="";
    bool active,closePending,validCache;
    readonly List<Turn> turns=new List<Turn>();
    internal class Turn {public string user,answer; public bool canceled,limited,streaming;}
    readonly Label file=new Label(),status=new Label(),metric=new Label();
    readonly TextBox input=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=500000,BorderStyle=BorderStyle.None};
    readonly TranscriptBox transcript=new TranscriptBox{MaxLength=Int32.MaxValue,BorderStyle=BorderStyle.None,ReadOnly=true,DetectUrls=false,BackColor=Color.White,HideSelection=false};
    readonly ComboBox context=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=94};
    readonly NumericUpDown output=new NumericUpDown{Minimum=1,Maximum=8192,Value=2048,Width=86,ThousandsSeparator=true};
    readonly CheckBox showThoughts=new CheckBox{Text="思考も表示",Checked=true,AutoSize=true};
    readonly Button send=Button("送信",112,true),stop=Button("停止",112),choose=Button("GGUF を選択",146,true),fetch=Button("モデルを取得",142),clear=Button("新しい会話",126),speed=Button("速度確認",114);
    readonly Font textFont=new Font("Yu Gothic UI",11.5f),labelFont=new Font("Yu Gothic UI",10,FontStyle.Bold),header=new Font("Segoe UI",18,FontStyle.Bold);
    CancellationTokenSource cancel;
    static Button Button(string name,int width,bool solid=false){
        var b=new Button{Text=name,Width=width,Height=36,FlatStyle=FlatStyle.Flat,ForeColor=solid?Color.White:Sea,
            BackColor=solid?Sea:Pale,Margin=new Padding(4,3,4,3),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;return b;
    }
    static FlowLayoutPanel Flow(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,2,0,0)};}
    static Label Caption(string t){return new Label{Text=t,AutoSize=true,Margin=new Padding(6,6,4,0),ForeColor=Ink};}
    static TableLayoutPanel Grid(params float[] cols){
        var g=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=cols.Length,RowCount=1};
        g.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        foreach(float x in cols)g.ColumnStyles.Add(x<0?new ColumnStyle(SizeType.Percent,-x):new ColumnStyle(SizeType.Absolute,x));
        return g;
    }
    void Build(){
        SuspendLayout();
        Text="Dense Chat  0.2.0    ·    Qwen3.8 27B";BackColor=Mist;ForeColor=Ink;Font=new Font("Yu Gothic UI",10f);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1010,780);MinimumSize=new Size(940,640);StartPosition=FormStartPosition.CenterScreen;
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(22,10,22,12)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int v in new[]{59,52,48,-1,47,112,36})grid.RowStyles.Add(v<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,v));
        Controls.Add(grid);
        var top=Grid(184,-100,262);
        top.Controls.Add(new Label{Text="Dense Chat",Font=header,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
        top.Controls.Add(new Label{Text="Qwen3.8  27B     /     RTX 5070     ·     ローカル",ForeColor=Sea,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
        var actions=Flow();actions.Padding=new Padding(0,8,0,0);actions.Controls.AddRange(new Control[]{clear,speed});top.Controls.Add(actions);
        grid.Controls.Add(top,0,0);
        var model=Grid(158,158,-100);model.BackColor=Color.White;model.Padding=new Padding(6,4,6,4);
        file.Dock=DockStyle.Fill;file.TextAlign=ContentAlignment.MiddleLeft;file.AutoEllipsis=true;
        file.Text="手元の GGUF を選択してください。";
        choose.Anchor=fetch.Anchor=AnchorStyles.Left;model.Controls.Add(choose);model.Controls.Add(fetch);model.Controls.Add(file);
        grid.Controls.Add(model,0,1);
        var settings=Flow();settings.Padding=new Padding(0,7,0,0);
        context.Items.AddRange(new object[]{"8,192","2,048"});context.SelectedIndex=0;
        showThoughts.Margin=new Padding(24,5,0,0);
        settings.Controls.AddRange(new Control[]{Caption("文脈"),context,Caption("思考 ＋ 回答の上限"),output,Caption("トークン"),showThoughts});
        grid.Controls.Add(settings,0,2);
        var box=new Panel{BackColor=Color.White,Padding=new Padding(18,14,12,12),Dock=DockStyle.Fill,Margin=Padding.Empty};
        transcript.Font=textFont;transcript.Dock=DockStyle.Fill;box.Controls.Add(transcript);grid.Controls.Add(box,0,3);
        metric.TextAlign=ContentAlignment.MiddleLeft;metric.Dock=DockStyle.Fill;metric.ForeColor=Sea;metric.AutoEllipsis=true;
        metric.Text="Ctrl ＋ Enter で送信　　Enter で改行";grid.Controls.Add(metric,0,4);
        var bottom=Grid(-100,132);bottom.BackColor=Color.White;bottom.Padding=new Padding(12,9,6,8);
        input.Dock=DockStyle.Fill;input.Font=textFont;bottom.Controls.Add(input);
        var buttons=Flow();buttons.FlowDirection=FlowDirection.TopDown;buttons.Controls.AddRange(new Control[]{send,stop});bottom.Controls.Add(buttons);
        grid.Controls.Add(bottom,0,5);
        status.Dock=DockStyle.Fill;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
        status.Text="推論はこの PC 内で実行します。モデルの取得時だけ外部へ接続します。";
        grid.Controls.Add(status,0,6);
        choose.Click+=(o,e)=>{using(var d=new OpenFileDialog{Filter="GGUF モデル|*.gguf",FileName=Platform.FileName,CheckFileExists=true})if(d.ShowDialog(this)==DialogResult.OK)SelectModel(d.FileName);};
        fetch.Click+=async(o,e)=>await Download();
        clear.Click+=(o,e)=>NewChat();
        speed.Click+=async(o,e)=>{if(MessageBox.Show(this,"専用の文脈 2,048 で暖機し、333 入力から 192 ID を生成します。\n会話は保持し、次の発言時に履歴を再処理します。","速度確認",MessageBoxButtons.OKCancel)==DialogResult.OK)await Execute("main","",true);};
        input.KeyDown+=async(o,e)=>{if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(send.Enabled)await Execute("chat",input.Text);}};
        send.Click+=async(o,e)=>await Execute("chat",input.Text);
        stop.Click+=(o,e)=>Cancel();
        showThoughts.CheckedChanged+=(o,e)=>Render();
        FormClosing+=(o,e)=>{if(active){e.Cancel=true;closePending=true;Cancel();}};
        FormClosed+=(o,e)=>{client.Dispose();textFont.Dispose();header.Dispose();labelFont.Dispose();};
        Render();SetBusy(false);ResumeLayout(true);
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
        path=name;validCache=false;file.Text=Path.GetFileName(name);status.Text="最初の送信時に重みを検証します。";SetBusy(false);
    }
    void NewChat(){
        history="";input.Clear();turns.Clear();validCache=false;Render();
        metric.Text="新しい会話　 ·　 Ctrl ＋ Enter で送信";status.Text="送信する履歴は空です。";if(plan==null)input.Focus();
    }
    void SetBusy(bool value){
        active=value;
        choose.Enabled=clear.Enabled=fetch.Enabled=context.Enabled=output.Enabled=!value;
        send.Enabled=speed.Enabled=!value&&path.Length>0;
        stop.Enabled=value;
        input.Enabled=!value;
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
        transcript.Text="";
        if(turns.Count==0){
            Line("この PC で会話を始める\n\n",Sea,header);
            Line("1    手元の Qwen3.8-27B-Q4_K_M.gguf を選びます。\n       ファイルがない場合のみ「モデルを取得」を使います。\n\n2    下の入力欄に質問を書き、Ctrl ＋ Enter で送信します。\n       初回はファイルを確認し、GPU と RAM に重みを読み込みます。\n\n3    途中で止めても、届いた内容から続けて質問できます。\n       会話はこのウィンドウを閉じるまで保持します。\n\nご使用前に同梱の「利用条件.txt」と README.txt をご確認ください。",Ink,textFont);
            return;
        }
        foreach(var t in turns){
            Line("あなた\n",Sea,labelFont);Line(t.user+"\n\n",Ink,textFont);
            int end=t.answer.IndexOf("</think>",StringComparison.Ordinal);
            if(showThoughts.Checked){Line("思考\n",Color.SlateGray,labelFont);Line((end<0?t.answer:t.answer.Substring(0,end))+(end<0&&t.streaming?"":"\n"),Color.SlateGray,textFont);}
            else if(end<0&&!t.canceled&&!t.limited)Line("思考中…\n",Color.SlateGray,labelFont);
            if(end>=0){Line("回答\n",Sea,labelFont);Line(t.answer.Substring(end+8).TrimStart(),Ink,textFont);}
            if(t.canceled||t.limited)Line(t.canceled?"\n［停止］":"\n［回答上限］",Color.DarkOrange,labelFont);
            if(!t.streaming)Line("\n\n",Ink,textFont);
        }
        transcript.SelectionStart=transcript.TextLength;transcript.ScrollToCaret();
    }
    void Progress(string text){Invoke((Action)(()=>{if(!cancel.IsCancellationRequested)status.Text=text;}));}
    void Finish(){
        SetBusy(false);cancel.Dispose();cancel=null;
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
                transcript.WriteDisplay(()=>Line(turn.answer.Substring(old),thought?Color.SlateGray:Ink,textFont));
                transcript.ScrollToCaret();
            }
        }
        metric.Text=string.Format("入力 {0:N0}   ·   生成 {1:N0} / {2:N0}   ·   初表示 {3:N2} 秒",sample.input,sample.count,sample.limit,sample.firstMs/1000);
        status.Text=turn.answer.Contains("</think>")?"回答を表示しています…":"思考中…";
        if(stopAfter>0&&sample.count>=stopAfter)stop.PerformClick();
    }
    async Task Execute(string name,string message,bool diagnostic=false,int stopAfter=0,string raw=null) {
        if(active||(!diagnostic&&raw==null&&string.IsNullOrWhiteSpace(message)))return;
        var s=new Sample{name=name,startMs=Session.Now,limit=diagnostic?192:(int)output.Value};
        int ctx=diagnostic?2048:SizeTokens;
        cancel=new CancellationTokenSource();var ct=cancel.Token;SetBusy(true);
        var turn=new Turn{user=message,answer=""};
        status.Text="準備中…";bool started=false;
        try{
            await Task.Run(()=>{
                client.Ensure(path,ctx,Progress,ct);
                if(diagnostic){
                    validCache=false;
                    Progress("速度確認のため暖機中…");
                    var w=new Sample{name="warm",prompt="Give three examples of units of time.",startMs=Session.Now,limit=8};
                    client.Generate(w,true,v=>{},ct);
                    if(client.Audit)results.Add(w);
                    Thread.Sleep(1000);ct.ThrowIfCancellationRequested();
                    s.startMs=Session.Now;s.prompt=SpeedText();Progress("速度確認中　333 入力 → 192 出力");
                }else{
                    s.prompt=raw??client.Render(history,message);s.reuse=validCache&&history.Length>0;
                }
                client.Generate(s,diagnostic,v=>{
                    Invoke((Action)(()=>{
                        if(ct.IsCancellationRequested)return;
                        if(diagnostic){metric.Text="速度確認　"+v.count+" / 192";return;}
                        if(!started){started=true;turn.streaming=true;turns.Add(turn);input.Text="";Render();}
                        StreamToView(turn,v,stopAfter);
                    }));
                    ct.ThrowIfCancellationRequested();
                },ct);
            });
            ct.ThrowIfCancellationRequested();
            if(!diagnostic){
                if(!started){turns.Add(turn);input.Clear();}
                turn.streaming=false;turn.answer=s.text;turn.limited=s.stop!="eos";history=s.prompt+s.text;validCache=true;
                Render();
            }
            status.Text=diagnostic?"固定長の診断が完了しました。次の送信時は会話の全履歴を処理します。":
                (s.stop=="eos"?"回答が完了しました。":"思考・回答の上限に達しました。")+"　入力 "+s.input.ToString("N0")+" ／ 文脈 "+ctx.ToString("N0");
            metric.Text=(diagnostic?"固定試験　":"")+s.Metric();
        }catch(Exception ex){
            double before=Session.Now;
            if(ct.IsCancellationRequested && started && !closePending && !diagnostic){
                s.erased=await Task.Run(()=>client.ClearCanceled());
            }
            if(s.erased<=0)await Task.Run(()=>client.Reset());
            s.cancelMs=Session.Now-before;validCache=false;
            if(started){history=s.prompt+turn.answer;turn.streaming=false;turn.canceled=true;Render();}
            if(ct.IsCancellationRequested){
                s.stop="cancel";s.endMs=Session.Now-s.startMs;s.text=turn.answer;
                status.Text="停止しました。次の送信時は受信済みの履歴から再構築します。";
            }else{
                status.Text=ex.Message;
                if(client.Audit)throw;
                MessageBox.Show(this,ex.Message,"処理できませんでした",MessageBoxButtons.OK,MessageBoxIcon.None);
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
                if(id=="new"){clear.PerformClick();if(history.Length>0||turns.Count!=0)throw new Exception("clear");continue;}
                input.Text=(string)a["message"];
                string raw=a.ContainsKey("raw")?(string)a["raw"]:null;
                if(a.ContainsKey("suffix"))raw=history+(string)a["suffix"];
                if(a.ContainsKey("same"))raw=results[results.Count-1].prompt;
                await Execute(id,input.Text,id=="main",Session.Int(a,"cancel"),raw);
                if(a.ContainsKey("snapshot")){
                    Snapshot(Path.Combine(dest,"app.png"));
                }
                if(results.Count==0||results.Last().name!=id)throw new InvalidOperationException("No result");
                if(id!="main"&&history!=results.Last().prompt+results.Last().text)throw new InvalidOperationException("display state");
                if(results.Last().text.Contains("</think>")&&id!="main"&&!transcript.Text.Contains("回答\n"))throw new InvalidOperationException("body presentation");
                if(id!="main"&&turns.Last().answer!=results.Last().text)throw new InvalidOperationException("partial state");
            }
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
        Application.Run(new Window(null));
    }
}
}

