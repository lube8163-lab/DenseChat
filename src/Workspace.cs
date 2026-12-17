using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DenseChat {
internal sealed partial class Window {
    readonly Chip back=new Chip("会話に戻る",110),config=new Chip("設定",90,"config"),save=new Chip("画像を保存",124,"save");
    readonly Chip send=new Chip("送信",102,"send",true),stop=new Chip("停止",102,"stop",true),
        choose=new Chip("GGUF を選択",142,"",true),fetch=new Chip("モデルを取得",134),
        clear=new Chip("新しい会話",131,"add"),speed=new Chip("速度テスト",128,"speed");
    readonly Chip modeButton=new Chip("高速（実験）",122);
    readonly Masthead brand=new Masthead();
    readonly Meter meter=new Meter();
    readonly Timer clock=new Timer{Interval=125};
    readonly ToolTip tips=new ToolTip{AutoPopDelay=12000,ShowAlways=true};
    readonly Label file=new Label(),status=new Label(),metric=new Label(),hint=new Label();
    readonly TableLayoutPanel grid=new TableLayoutPanel();
    readonly Panel frame=new Panel();
    TableLayoutPanel drawer;
    readonly CheckBox showThoughts=new CheckBox{Text="思考を表示",Checked=false,AutoSize=true,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
    readonly Font textFont=new Font(Ui.Sans,12f),labelFont=new Font(Ui.Mono,10.5f,FontStyle.Bold),
        smallFont=new Font(Ui.Mono,9.6f),header=new Font(Ui.Sans,15.5f,FontStyle.Bold);
    static readonly Color Ink=Ui.White,Sea=Ui.Mint;
    static TableLayoutPanel Grid(params float[] cols){
        var g=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=cols.Length,RowCount=1};
        g.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        foreach(float x in cols)g.ColumnStyles.Add(x<0?new ColumnStyle(SizeType.Percent,-x):new ColumnStyle(SizeType.Absolute,x));
        return g;
    }
    static Label Caption(string text){
        return new Label{Text=text,ForeColor=Ui.Mid,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    }
    void Settings(bool expand){
        grid.RowStyles[1].Height=expand?(float)Math.Round(108*DeviceDpi/96d):0;
        drawer.Visible=expand;
        config.Chosen=expand;config.Invalidate();
        grid.PerformLayout();meter.Invalidate();
    }
    void Summary(){
        showThoughts.Visible=bench==null;
        back.Visible=bench!=null;
        modeButton.Text=modeButton.AccessibleName=client.Fast?"通常に戻す":"高速（実験）";
        modeButton.Chosen=client.Fast;modeButton.Invalidate();
        brand.Fast=client.Fast;brand.AccessibleName="Dense Chat   Qwen3.8 27B   Q4_K_M   RTX 5070   MTP "+(client.Fast?"4":"2");brand.Invalidate();
        metric.ForeColor=client.Fast?Ui.Warn:Ui.Mid;
        metric.Text=(client.Fast?(client.Compact?"FAST EXP CPU+"+client.Blocks:"FAST EXP"):"NORMAL")+
            (bench!=null?"  /  BENCH  CTX "+BenchContext.ToString("N0")+"  OUT 192":"  /  CTX "+SizeTokens.ToString("N0")+"  OUT ≤ "+output.Value.ToString("N0"));
        tips.SetToolTip(metric,client.Mode+"　CTX は文脈枠、OUT は思考と回答の合計上限です。");
        tips.SetToolTip(modeButton,client.Fast?"通常に戻す。次の送信時に全履歴を処理します。":"実験機能。8 層の FFN を省略するため回答や精度が変わります。");
    }
    void SaveCard(){
        using(var dialog=new SaveFileDialog{Title="会話を含まない計測画像を保存",Filter="PNG 画像|*.png",DefaultExt="png",
                 FileName="DenseChat-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png",OverwritePrompt=true}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            if(!string.Equals(Path.GetExtension(dialog.FileName),".png",StringComparison.OrdinalIgnoreCase)){
                Error("ファイル名の末尾は .png にしてください。");return;
            }
            try{meter.Export(Platform.Local(dialog.FileName));status.Text="速度の画像を保存しました。会話とファイル名は含みません。";}
            catch(Exception ex){Error("保存できませんでした。"+ex.Message);}
        }
    }
    void Error(string message){status.ForeColor=Ui.Warn;status.Text=message;tips.SetToolTip(status,message);}
    void RefreshComposer(){
        send.Enabled=!active&&path.Length>0&&!string.IsNullOrWhiteSpace(input.Text);
        hint.Visible=input.TextLength==0&&!input.Focused;
        hint.Text=path.Length==0?"モデルを選択すると入力できます":active?"応答を生成しています…":"メッセージを入力";
        frame.Invalidate();
    }
    void Build(){
        SuspendLayout();
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text="Dense Chat   /   Qwen3.8 27B     ·     0.4.0";
        BackColor=Ui.Ground;ForeColor=Ink;Font=new Font(Ui.Sans,10f);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1100,792);MinimumSize=new Size(922,650);StartPosition=FormStartPosition.CenterScreen;
        grid.Dock=DockStyle.Fill;grid.ColumnCount=1;grid.RowCount=7;grid.Padding=new Padding(23,0,23,8);
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int v in new[]{72,108,156,54,-1,92,34})grid.RowStyles.Add(v<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,v));
        Controls.Add(grid);
        var top=Grid(-100,139,136,96);
        top.Controls.Add(brand);top.Controls.Add(clear);top.Controls.Add(speed);top.Controls.Add(config);
        grid.Controls.Add(top,0,0);
        drawer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Ui.Panel,
            Margin=new Padding(0,0,0,12),Padding=new Padding(10,2,10,4)};
        drawer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        drawer.RowStyles.Add(new RowStyle(SizeType.Percent,55));drawer.RowStyles.Add(new RowStyle(SizeType.Percent,45));
        var model=Grid(150,146,-100);
        file.Dock=DockStyle.Fill;file.TextAlign=ContentAlignment.MiddleLeft;file.AutoEllipsis=true;file.ForeColor=Ui.Mid;
        file.Text="Qwen3.8-27B-Q4_K_M.gguf を選択してください";
        model.Controls.Add(choose);model.Controls.Add(fetch);model.Controls.Add(file);drawer.Controls.Add(model,0,0);
        var settings=Grid(48,108,152,116,-100);
        context.Items.AddRange(new object[]{"8,192","2,048"});context.SelectedIndex=0;
        context.FlatStyle=FlatStyle.Flat;output.BorderStyle=BorderStyle.FixedSingle;
        context.BackColor=output.BackColor=Ui.Raised;context.ForeColor=output.ForeColor=Ink;
        context.Anchor=output.Anchor=AnchorStyles.Left;context.Width=92;output.Width=96;
        context.AccessibleName="文脈の上限";output.AccessibleName="思考と回答の合計上限";
        settings.Controls.Add(Caption("文脈"));settings.Controls.Add(context);
        settings.Controls.Add(Caption("思考 ＋ 回答の上限"));settings.Controls.Add(output);
        settings.Controls.Add(Caption("トークン　 ·　履歴は自動で削除しません"));
        drawer.Controls.Add(settings,0,1);grid.Controls.Add(drawer,0,1);
        grid.Controls.Add(meter,0,2);
        var toolbar=Grid(130,-100,127,130);toolbar.Padding=new Padding(3,2,0,0);
        metric.TextAlign=ContentAlignment.MiddleLeft;metric.Dock=DockStyle.Fill;metric.ForeColor=Ui.Mid;metric.AutoEllipsis=true;metric.Font=smallFont;
        showThoughts.ForeColor=Ui.Mid;showThoughts.Anchor=AnchorStyles.Left;save.Height=32;
        var choice=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        showThoughts.Location=new Point(7,15);showThoughts.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        back.Height=32;back.Location=new Point(3,9);back.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        choice.Controls.Add(showThoughts);choice.Controls.Add(back);
        toolbar.Controls.Add(modeButton);toolbar.Controls.Add(metric);toolbar.Controls.Add(choice);toolbar.Controls.Add(save);grid.Controls.Add(toolbar,0,3);
        var box=new Panel{Padding=new Padding(9,15,5,10),Dock=DockStyle.Fill,Margin=Padding.Empty};
        box.Paint+=(o,e)=>Ui.Rule(e.Graphics,Ui.Edge,0,0,box.Width,0);
        transcript.Font=textFont;transcript.BackColor=Ui.Ground;transcript.ForeColor=Ink;transcript.Dock=DockStyle.Fill;
        transcript.ScrollBars=RichTextBoxScrollBars.Vertical;transcript.AccessibleName="チャット履歴";
        box.Controls.Add(transcript);grid.Controls.Add(box,0,4);
        frame.Dock=DockStyle.Fill;frame.Margin=Padding.Empty;frame.Padding=new Padding(39,8,10,8);
        frame.Paint+=(o,e)=>{
            var g=e.Graphics;float s=DeviceDpi/96f;Ui.Canvas(g,s);
            Ui.Rect(g,1,1,frame.Width/s-2,frame.Height/s-2,10,Ui.Panel,input.Focused?Ui.Mint:Ui.Edge);
            Ui.Icon(g,"prompt",23,27,Ui.Mint);
        };
        var bottom=Grid(-100,110);bottom.Margin=new Padding(0);bottom.BackColor=Ui.Panel;
        var field=new Panel{Margin=new Padding(0,7,8,6),Dock=DockStyle.Fill};
        input.Font=textFont;input.Dock=DockStyle.Fill;input.BackColor=Ui.Panel;input.ForeColor=Ink;
        input.AccessibleName="質問　Ctrl と Enter で送信";input.ScrollBars=ScrollBars.None;
        hint.Font=textFont;hint.ForeColor=Ui.Low;hint.BackColor=Ui.Panel;hint.AutoSize=true;hint.Location=new Point(0,1);hint.Cursor=Cursors.IBeam;
        hint.Click+=(o,e)=>{if(input.Enabled)input.Focus();};
        input.Controls.Add(hint);field.Controls.Add(input);bottom.Controls.Add(field);
        var actions=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        send.Left=stop.Left=4;send.Top=stop.Top=17;send.Height=stop.Height=42;
        send.Anchor=stop.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        actions.Controls.Add(send);actions.Controls.Add(stop);bottom.Controls.Add(actions);
        frame.Controls.Add(bottom);grid.Controls.Add(frame,0,5);
        var foot=Grid(-100,254);
        status.Dock=DockStyle.Fill;status.ForeColor=Ui.Mid;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
        status.Text="ローカル実行　 ·　モデル取得時のみ外部へ接続します。";
        var keys=Caption("Enter  で改行　　 Ctrl + Enter  で送信");
        keys.TextAlign=ContentAlignment.MiddleRight;keys.ForeColor=Ui.Mid;
        foot.Controls.Add(status);foot.Controls.Add(keys);grid.Controls.Add(foot,0,6);
        back.Click+=(o,e)=>{SetBench(null);meter.Reset();save.Enabled=false;status.Text="会話に戻りました。次の送信時に全履歴を処理します。";};
        save.Click+=(o,e)=>SaveCard();
        config.Click+=(o,e)=>Settings(!config.Chosen);
        context.SelectedIndexChanged+=(o,e)=>Summary();output.ValueChanged+=(o,e)=>Summary();
        input.TextChanged+=(o,e)=>RefreshComposer();input.GotFocus+=(o,e)=>RefreshComposer();input.LostFocus+=(o,e)=>RefreshComposer();
        clock.Tick+=(o,e)=>meter.Tick();
        tips.SetToolTip(meter,"平均は最初から最後の配信 ID まで。グラフは直近約 1 秒の速度です。\n初回受信は送信から思考を含む最初の応答まで。通常会話は準備も含みます。");
        tips.SetToolTip(save,"計測結果のみを PNG に保存。会話、入力文、保存場所は含みません。");
        tips.SetToolTip(config,"GGUF、文脈、思考と回答の上限");
        tips.SetToolTip(showThoughts,"思考の表示だけを切り替えます。推論や履歴は変わりません。");
        tips.SetToolTip(speed,"暖機後、333 入力から 192 トークンを生成して測ります。");
        tips.SetToolTip(metric,"CTX は会話全体の文脈枠、OUT は思考と回答の合計上限です。");
        Summary();Wire();Render();SetBusy(false);ResumeLayout(true);
        config.Chosen=true;
        Load+=(o,e)=>Ui.Dark(this,transcript,input,context,output);
    }
}
}
