using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace DenseChat {
internal sealed partial class Window {
    // RichEdit does not draw its client text in Control.DrawToBitmap.
    // Request its native print range for the same visible document in the test image.
    [StructLayout(LayoutKind.Sequential)] struct Area { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct PrintRange {public IntPtr dc,target; public Area rect,page;public int first,last;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr wnd,int msg,IntPtr w,IntPtr l);
    bool Fits(Control a){return a.Left>=0&&a.Top>=0&&a.Right<=a.Parent.ClientSize.Width&&a.Bottom<=a.Parent.ClientSize.Height;}
    void Snapshot(string file){
        if((config.Chosen&&(!Fits(choose)||!Fits(fetch)||!Fits(this.file)))||!Fits(send)||!Fits(stop)||!Fits(clear)||!Fits(speed)||!Fits(modeButton)||!Fits(save)||!Fits(config))throw new InvalidOperationException("layout bounds");
        using(var image=new Bitmap(Width,Height)){
            DrawToBitmap(image,new Rectangle(0,0,Width,Height));
            var pos=transcript.PointToScreen(Point.Empty);
            pos.Offset(-Bounds.Left,-Bounds.Top);
            using(var g=Graphics.FromImage(image)){
                var a=new Area{left=(int)(pos.X*1440/g.DpiX),top=(int)(pos.Y*1440/g.DpiY),
                    right=(int)((pos.X+transcript.ClientSize.Width)*1440/g.DpiX),bottom=(int)((pos.Y+transcript.ClientSize.Height)*1440/g.DpiY)};
                IntPtr mem=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(PrintRange)));
                IntPtr dc=g.GetHdc();
                try{
                    int first=transcript.GetCharIndexFromPosition(new Point(2,1));
                    var range=new PrintRange{dc=dc,target=dc,rect=a,page=a,first=first,last=-1};
                    Marshal.StructureToPtr(range,mem,false);
                    SendMessage(transcript.Handle,0x439,(IntPtr)1,mem);
                }finally{
                    SendMessage(transcript.Handle,0x439,IntPtr.Zero,IntPtr.Zero);
                    Marshal.FreeHGlobal(mem);g.ReleaseHdc(dc);
                }
            }
            image.Save(file,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    void LayoutTest(){
        try{
            Snapshot(Path.Combine(Platform.Home,"start.png"));
            SelectModel(Platform.FileName);
            config.PerformClick();
            if(!config.Chosen)throw new Exception("settings closed");
            config.PerformClick();
            if(config.Chosen)throw new Exception("settings open");
            Snapshot(Path.Combine(Platform.Home,"welcome.png"));
            turns.Add(new Turn{user="案内を一文で。",answer="指定された情報を確認しました。</think>\n土曜日の観察会は、予約済みの方が対象です。"});
            input.Text="自己紹介して\r\n";
            if(!send.Enabled)throw new Exception("send not enabled");
            Render();Snapshot(Path.Combine(Platform.Home,"layout.png"));
            string chat=transcript.Text;
            SetBench(new BenchReport{phase="測定準備"});
            if(!back.Visible||showThoughts.Visible||transcript.Text.Contains("土曜日"))throw new InvalidOperationException("test area");
            back.PerformClick();
            if(back.Visible||!showThoughts.Visible||transcript.Text!=chat||input.Text!="自己紹介して\r\n")throw new InvalidOperationException("chat or draft changed");
            if(!input.Enabled||!send.Enabled||config.Chosen)throw new InvalidOperationException("input state");
            showThoughts.Checked=true;
            if(!transcript.Text.Contains("指定された情報")||transcript.RejectedDeletes!=0)throw new InvalidOperationException("thought display");
            showThoughts.Checked=false;
            context.SelectedIndex=1;modeButton.PerformClick();
            if(client.Fast||context.Enabled==false)throw new Exception("context changed");
            context.SelectedIndex=0;modeButton.PerformClick();
            if(!client.Fast||context.Enabled||transcript.Text!=chat||input.Text!="自己紹介して\r\n")throw new Exception("mode selection");
            Snapshot(Path.Combine(Platform.Home,"fast.png"));
            ClientSize=new Size(930,616);
            Snapshot(Path.Combine(Platform.Home,"small.png"));
            Scale(new SizeF(1.5f,1.5f));
            PerformLayout();
            Snapshot(Path.Combine(Platform.Home,"scale150.png"));
        }catch(Exception e){File.WriteAllText(Path.Combine(Platform.Home,"layout-error.txt"),e.ToString());Environment.ExitCode=1;}
        finally{Close();}
    }
}
}
