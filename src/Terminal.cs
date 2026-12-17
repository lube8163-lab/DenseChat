using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace DenseChat {
internal static class Ui {
    public static readonly Color Ground=Rgb(0x0B1016),Panel=Rgb(0x111922),Raised=Rgb(0x192531),Edge=Rgb(0x293844),
      White=Rgb(0xE5EDF5),Mid=Rgb(0xA2B4C4),Low=Rgb(0x8096A8),Mint=Rgb(0x69F1BB),Violet=Rgb(0xB8A4FF),
      Warn=Rgb(0xFFB787),Black=Rgb(0x06281D);
    static Color Rgb(int n){return Color.FromArgb(255,n>>16,n>>8&255,n&255);}
    public const string Mono="Cascadia Mono",Sans="Yu Gothic UI";
    public static Font FontPx(float pixels,bool bold=false,string family=Mono){
        return new Font(family,pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    // All drawn canvases use logical 96 dpi coordinates, including PNG export.
    public static void Canvas(Graphics g,float scale){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.ScaleTransform(scale,scale);
    }
    public static float Text(Graphics g,string s,float x,float y,float h,Color color,bool bold=false,string family=Mono,int align=0){
        using(var f=FontPx(h,bold,family))
        using(var b=new SolidBrush(color))
        using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
            fmt.FormatFlags|=StringFormatFlags.NoWrap;
            fmt.LineAlignment=StringAlignment.Center;
            fmt.Alignment=align==0?StringAlignment.Near:align==1?StringAlignment.Center:StringAlignment.Far;
            g.DrawString(s,f,b,new PointF(x,y),fmt);
            return g.MeasureString(s,f,4096,fmt).Width;
        }
    }
    public static void Rule(Graphics g,Color color,float x1,float y1,float x2,float y2,float t=1){
        using(var p=new Pen(color,t)){g.DrawLine(p,x1,y1,x2,y2);}
    }
    public static void Rect(Graphics g,float x,float y,float w,float h,float r,Color fill,Color? border=null){
        if(w<=r*2||h<=r*2)return;
        using(var path=new GraphicsPath()){
            float d=2*r;
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
            using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
            if(border!=null)using(var p=new Pen(border.Value,1))g.DrawPath(p,path);
        }
    }
    public static void Icon(Graphics g,string name,float x,float y,Color c){
        using(var p=new Pen(c,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            var before=g.Save();g.TranslateTransform(x,y);
            switch(name){
                case "add":g.DrawLine(p,-6,0,6,0);g.DrawLine(p,0,-6,0,6);break;
                case "speed":
                    g.DrawLines(p,new[]{new Point(-9,1),new Point(-5,1),new Point(-2,-6),new Point(2,6),new Point(5,-1),new Point(9,-1)});break;
                case "config":
                    for(int k=0;k<2;k++){
                        int a=k==0?-3:3,b=k==0?-4:4;
                        g.DrawLine(p,-7,b,a-2,b);g.DrawLine(p,a+2,b,7,b);g.DrawEllipse(p,a-2,b-2,4,4);
                    }break;
                case "save":
                    g.DrawLine(p,0,-7,0,2);g.DrawLine(p,-4,-2,0,2);g.DrawLine(p,4,-2,0,2);
                    g.DrawLines(p,new[]{new Point(-6,3),new Point(-6,6),new Point(6,6),new Point(6,3)});break;
                case "send":g.DrawLine(p,0,-6,0,6);g.DrawLine(p,-5,-1,0,-6);g.DrawLine(p,5,-1,0,-6);break;
                case "stop":using(var b=new SolidBrush(c))g.FillRectangle(b,-5,-5,10,10);break;
                case "prompt":p.Width=2.2f;g.DrawLines(p,new[]{new Point(-3,-5),new Point(2,0),new Point(-3,5)});break;
            }
            g.Restore(before);
        }
    }
    public static void Brand(Graphics g,float x,float y,float available,bool fast){
        Rect(g,x,y-15,31,30,7,Mint);
        Icon(g,"prompt",x+11,y,Black);
        Rule(g,Black,x+16,y+5,x+24,y+5,2.1f);
        Text(g,"Dense Chat",x+42,y-1,21,White,true,"Segoe UI");
        Rule(g,Edge,x+169,y-11,x+169,y+11);
        float n=Text(g,"Qwen3.8 27B",x+188,y,15,White,true);
        x+=188+n+16;
        foreach(string label in new[]{"Q4_K_M","RTX 5070",fast?"MTP ×4":"MTP ×2"}){
            float size=label.Length*7.7f+18;
            if(x+size>available)break;
            Rect(g,x,y-11,size,22,5,Raised);
            Text(g,label,x+size/2,y,12.2f,Mid,false,Mono,1);
            x+=size+7;
        }
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd,int attr,ref int value,int size);
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hWnd,string theme,string id);
    public static void Dark(Form window,params Control[] controls){
        int on=1;
        try{
            if(DwmSetWindowAttribute(window.Handle,20,ref on,4)!=0)DwmSetWindowAttribute(window.Handle,19,ref on,4);
            foreach(var c in controls)SetWindowTheme(c.Handle,"DarkMode_Explorer",null);
        }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }
}
internal sealed class Masthead:Control {
    public bool Fast;
    public Masthead(){Dock=DockStyle.Fill;Margin=Padding.Empty;DoubleBuffered=true;AccessibleName="Dense Chat   Qwen3.8 27B   Q4_K_M   RTX 5070   MTP 2";}
    protected override void OnPaint(PaintEventArgs e){
        float s=DeviceDpi/96f;
        Ui.Canvas(e.Graphics,s);Ui.Brand(e.Graphics,0,Height/(2*s),Width/s-6,Fast);
    }
}
internal sealed class Chip:Button {
    readonly string glyph;
    readonly bool solid;
    bool hot,down;
    public bool Chosen;
    public Chip(string title,int width,string glyph="",bool solid=false){
        this.glyph=glyph;this.solid=solid;
        Text=title;AccessibleName=title;Size=new Size(width,36);
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        Margin=new Padding(4,0,4,0);Anchor=AnchorStyles.Left;Cursor=Cursors.Hand;
        DoubleBuffered=true;UseVisualStyleBackColor=false;
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;float s=DeviceDpi/96f,w=Width/s,h=Height/s;
        g.Clear(Parent==null?Ui.Ground:Parent.BackColor);
        Ui.Canvas(g,s);
        Color accent=glyph=="stop"?Ui.Warn:Ui.Mint;
        Color bg=!Enabled?Ui.Panel:solid?(down?Color.MediumAquamarine:hot?Color.Aquamarine:accent):
            Chosen?Color.FromArgb(22,53,48):(hot||down?Ui.Raised:Ui.Panel);
        Color fg=!Enabled?Ui.Low:solid?Ui.Black:Chosen||hot?Ui.Mint:Ui.White;
        Ui.Rect(g,1,1,w-2,h-2,7,bg,(Focused&&ShowFocusCues)?(Color?)Ui.Violet:(solid&&Enabled?null:(Color?)Ui.Edge));
        float px=solid?15:13.6f;
        float len;
        using(var f=Ui.FontPx(px,true,Ui.Sans))len=g.MeasureString(Text,f,4096,StringFormat.GenericTypographic).Width;
        float xx=(w-len-(glyph.Length==0?0:26))/2;
        if(glyph.Length>0){Ui.Icon(g,glyph,xx+8,h/2,fg);xx+=26;}
        Ui.Text(g,Text,xx,h/2-.5f,px,fg,true,Ui.Sans);
    }
}
}
