using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace DenseChat {
internal sealed class Meter:Control {
    readonly List<PointF> series=new List<PointF>();
    int left,processed;
    bool benchmark,live,measuring;
    public bool Fast;
    public int Blocks;
    double started,elapsed,first,rate,span;
    int input,tokens,context,draft,accepted;
    string state="";
    double body;
    float max;
    public double Rate {get{return rate;}}
    public int Points {get{return series.Count;}}
    public bool CanSave {get{return !live&&rate>0&&tokens>1;}}
    public Meter(){
        DoubleBuffered=true;ResizeRedraw=true;Margin=Padding.Empty;Dock=DockStyle.Fill;
        AccessibleRole=AccessibleRole.Graphic;Reset();
    }
    public void Reset(){
        left=processed=input=tokens=draft=accepted=context=0;
        body=max=0;series.Clear();rate=elapsed=first=span=0;live=measuring=benchmark=false;
        state="待機中";AccessibleName="速度は生成後に表示されます";Invalidate();
    }
    public void Begin(bool test,int ctx,double start){
        Reset();live=true;benchmark=test;context=ctx;started=start;state="準備中";measuring=!test;
    }
    public void Loading(string message){
        if(!live||processed!=0)return;
        if(message.StartsWith("重みを照合中"))state="照合中";
        else if(message.StartsWith("RTX"))state="読込中";
        else if(message.Contains("暖機"))state="暖機中";
        else state=benchmark?"測定中":"入力処理";
        Invalidate();
    }
    public void Stopped(double ms){
        elapsed=ms;live=false;state="停止";Invalidate();
    }
    public void Tick(){
        if(!live||!measuring)return;
        elapsed=Session.Now-started;
        Invalidate();
    }
    // Called only on the UI thread, synchronously from the producer or once it has stopped.
    // Repeated timestamps within a speculative burst are a single point on the time axis.
    public void Observe(Sample a,bool done){
        live=!done;measuring=true;input=a.input;tokens=a.count;
        started=a.startMs;elapsed=done?a.endMs:Session.Now-started;
        first=a.firstMs;body=a.bodyMs;draft=a.proposed;accepted=a.accepted;
        var t=a.idMs;
        if(t.Count>1){
            span=t[t.Count-1]-t[0];
            if(span>0)rate=1000d*(t.Count-1)/span;
            while(processed<t.Count){
                int i=processed++;
                while(left<i-1&&t[left+1]<=t[i]-1000)left++;
                double dt=t[i]-t[left];
                if(dt<450)continue;
                var p=new PointF((float)((t[i]-t[0])/1000),(float)((i-left)*1000/dt));
                if(series.Count>0&&series[series.Count-1].X==p.X)series[series.Count-1]=p;else series.Add(p);
                max=Math.Max(max,p.Y);
            }
        }
        state=!done?(benchmark?"測定中":a.bodyMs==0?"思考中":"回答中"):
            a.stop=="cancel"?"停止":benchmark?"測定完了":a.stop=="eos"?"回答完了":"上限到達";
        if(done){
            AccessibleName=state+"  "+Number(rate)+" tok/s   入力 "+input+"   生成 "+tokens;
            Invalidate();
        } // During generation, the 125 ms clock repaints without blocking each token.
    }
    static string Number(double v){return v<=0?"--":v.ToString("0.00",CultureInfo.InvariantCulture);}
    static string Count(int n){return n==0?"--":n.ToString("#,0",CultureInfo.InvariantCulture);}
    void Stat(Graphics g,float x,float y,string name,string value,string unit){
        Ui.Text(g,name,x,y,13.2f,Ui.Mid,true,Ui.Sans);
        float size=value.Length>5?19:22;
        float w=Ui.Text(g,value,x-1,y+26,size,Ui.White,true);
        Ui.Text(g,unit,x+w+5,y+28,12,Ui.Low);
    }
    void Chart(Graphics g,float x,float end,float y){
        float width=end-x,top=y+45,baseY=y+124;
        if(width<95)return;
        Ui.Text(g,"生成ペース",x,y+24,13.5f,Ui.Mid,true,Ui.Sans);
        if(width>=210)Ui.Text(g,"直近 約1秒",x+88,y+24,12,Ui.Low,false,Ui.Sans);
        var ceiling=Math.Max(5,(float)Math.Ceiling(max/5)*5);
        if(max>0)Ui.Text(g,ceiling.ToString("0")+" tok/s",end,y+24,12,Ui.Low,false,Ui.Mono,2);
        for(int r=0;r<4;r++){
            float p=top+(baseY-top)*r/3;
            Ui.Rule(g,Ui.Edge,x,p,end,p);
        }
        for(int i=0;i<7;i++){
            float p=x+width*i/6;
            Ui.Rule(g,Color.FromArgb(148,Ui.Edge),p,top,p,baseY);
        }
        if(series.Count<2||span<=0){
            Ui.Rect(g,x+width/2-65,(top+baseY)/2-14,130,28,6,Ui.Panel);
            Ui.Text(g,live?"計測を準備中":tokens==0?"生成中に表示":"計測時間が短い",x+width/2,(top+baseY)/2,13,Ui.Low,false,Ui.Sans,1);
            return;
        }
        float duration=(float)span/1000;
        var pts=new List<PointF>();
        // At most one plotted sample per 2 logical pixels. The mean above uses every ID.
        for(int i=0;i<series.Count;i++){
            var point=series[i];
            float px=x+point.X/duration*width;
            float py=baseY-(baseY-top)*point.Y/ceiling;
            if(pts.Count>0&&px-pts[pts.Count-1].X<2&&i!=series.Count-1)continue;
            pts.Add(new PointF(px,py));
        }
        PointF firstP=pts[0],last=pts[pts.Count-1];
        using(var gradient=new LinearGradientBrush(new PointF(x,top),new PointF(x,baseY+1),Color.FromArgb(89,Ui.Mint),Color.FromArgb(4,Ui.Mint)))
        using(var line=new Pen(Ui.Mint,1.9f){LineJoin=LineJoin.Round}){
            var arr=pts.ToArray();
            pts.Add(new PointF(last.X,baseY));pts.Add(new PointF(firstP.X,baseY));
            g.FillPolygon(gradient,pts.ToArray());
            g.DrawLines(line,arr);
        }
        using(var glow=new SolidBrush(Color.FromArgb(52,Ui.Mint)))g.FillEllipse(glow,last.X-7,last.Y-7,14,14);
        using(var dot=new SolidBrush(Ui.Mint))g.FillEllipse(dot,last.X-3.3f,last.Y-3.3f,6.6f,6.6f);
        Ui.Text(g,"0 s",x,baseY+15,11.6f,Ui.Low);
        Ui.Text(g,duration.ToString("0.0",CultureInfo.InvariantCulture)+" s",end,baseY+15,11.6f,Ui.Low,false,Ui.Mono,2);
    }
    void Draw(Graphics g,float x,float y,float w){
        if(w<550)return;
        Ui.Rect(g,x+.6f,y+.6f,w-1.2f,155,12,Ui.Panel,Ui.Edge);
        Ui.Text(g,"平均生成速度",x+24,y+29,14,Ui.Mid,true,Ui.Sans);
        string value=Number(rate);
        float fs=value.Length>5?45:55;
        float tw=Ui.Text(g,value,x+21,y+76,fs,Ui.Mint,true);
        Ui.Text(g,"tok/s",x+tw+31,y+86,17,Ui.Mint);

        var color=live?Ui.Mint:tokens==0?Ui.Low:state=="停止"||state=="上限到達"?Ui.Warn:Ui.Mint;
        using(var b=new SolidBrush(color))g.FillEllipse(b,x+25,y+120,7,7);
        Ui.Text(g,state,x+40,y+123,13.4f,color,true,Ui.Sans);
        Ui.Text(g,benchmark?"BENCH  333→192":"CHAT",x+117,y+123,12,Ui.Mid);
        float split=x+w-Math.Min(370,Math.Max(288,w*.315f));
        Ui.Rule(g,Ui.Edge,x+260,y+21,x+260,y+134);
        Ui.Rule(g,Ui.Edge,split,y+21,split,y+134);
        Chart(g,x+285,split-26,y);
        float a=split+25,bx=split+(x+w-split)/2+10;
        Stat(g,a,y+33,"初回受信",Number(first/1000),"s");
        Stat(g,bx,y+33,live?"経過時間":"合計時間",Number(elapsed/1000),"s");
        Stat(g,a,y+96,"入力",Count(input),"tok");
        Stat(g,bx,y+96,"生成",tokens>0?Count(tokens):"--","tok");
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Height<20)return;
        float scale=Height/156f;
        Ui.Canvas(e.Graphics,scale);Draw(e.Graphics,0,0,Width/scale);
    }
    public void Export(string path){
        if(!CanSave)throw new InvalidOperationException("生成が完了してから保存できます。");
        // Only typed metrics and fixed labels enter the share image. No screen capture.
        using(var img=new Bitmap(2240,604,PixelFormat.Format24bppRgb))
        using(var g=Graphics.FromImage(img)){
            g.Clear(Ui.Ground);Ui.Canvas(g,2);
            Ui.Brand(g,26,40,820,Fast);
            Ui.Text(g,(Fast?(Blocks>7?"FAST EXP CPU+"+Blocks:"FAST EXP"):"NORMAL")+"   /   "+(benchmark?"BENCHMARK":"CHAT"),1091,40,13,Ui.Mid,false,Ui.Mono,2);
            Draw(g,24,77,1072);
            Ui.Text(g,"Dense Chat   v0.4.0",30,265,13,Ui.Low);
            string footer=(!benchmark&&body>0?"本文開始 "+Number(body/1000)+" s     ":"")+"CTX "+Count(context)+"     KV F16"+(draft>0?"     MTP "+accepted+" / "+draft+" accepted":"");
            Ui.Text(g,footer,1089,265,13,Ui.Mid,false,Ui.Mono,2);
            img.Save(path,ImageFormat.Png);
        }
    }
}
}
