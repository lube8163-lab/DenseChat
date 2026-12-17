using System;
using System.Linq;

namespace DenseChat {
internal sealed partial class Window {
    sealed class BenchReport {
        internal string phase;
        internal double? stageMs,firstMs,elapsedMs,perId,p95,rate;
        internal int accepted,proposed;
    }
    BenchReport bench;
    void SetBench(BenchReport item){
        bench=item;Summary();Render();
    }
    void BenchStatus(string phase){
        if(bench==null||bench.rate.HasValue||bench.phase==phase)return;
        bench.phase=phase;Render();
    }
    void BenchDone(Sample sample,double click){
        var gaps=sample.idMs.Skip(1).Select((time,i)=>time-sample.idMs[i]).OrderBy(x=>x).ToArray();
        SetBench(new BenchReport{
            stageMs=sample.startMs-click,firstMs=sample.firstMs,elapsedMs=sample.endMs,
            perId=gaps.Length==0?(double?)null:gaps.Average(),
            p95=gaps.Length==0?(double?)null:gaps[(int)Math.Ceiling(.95*gaps.Length)-1],
            rate=sample.throughput,accepted=sample.accepted,proposed=sample.proposed
        });
    }
    void RenderBenchmark(){
        // No prompt or generated text enters the visible benchmark summary or chat history.
        Line("›  ",Ui.Mint,labelFont);
        Line("bench",Ink,labelFont);
        Line("    ctx "+BenchContext+"    in 333    out 192    threads 8\n",Ui.Mid,smallFont);
        Line("   Qwen3.8 27B   /   Q4_K_M   /   MTP "+(client.Fast?"4":"2")+"   /   F16 KV   /   greedy\n\n",Ui.Low,smallFont);
        if(!bench.rate.HasValue){
            Line("   [ RUN ]   ",Ui.Mint,labelFont);
            Line(bench.phase,Ink,textFont);
            return;
        }
        Line("   [ OK ]    ",Ui.Mint,labelFont);
        Line(string.Format("固定長テスト完了　　準備・暖機 {0:N2} 秒 ＋ 計測 {1:N2} 秒\n\n",bench.stageMs/1000,bench.elapsedMs/1000),Ink,textFont);
        Line("   DECODE       ",Ui.Mid,smallFont);
        Line(string.Format("{0,6:N2} tok/s",bench.rate),Sea,labelFont);
        Line(string.Format("      {0,6:N2} ms/tok\n",bench.perId),Ink,smallFont);
        Line("   LATENCY      ",Ui.Mid,smallFont);
        Line(string.Format("{0,6:N2} s TTFT     {1,6:N2} ms p95\n",bench.firstMs/1000,bench.p95),Ink,smallFont);
        if(bench.proposed>0){
            Line("   MTP          ",Ui.Mid,smallFont);
            Line(string.Format("{0,6:N2} %          {1} / {2} accepted\n",100d*bench.accepted/bench.proposed,bench.accepted,bench.proposed),Ink,smallFont);
        }
        Line("\n   p95 は配信トークンの間隔です。画像には会話を含めません。",Ui.Mid,Font);
    }
}
}
