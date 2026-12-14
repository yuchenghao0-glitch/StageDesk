using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing.Drawing2D;

// Animate only compositor previews. Real windows keep their normal placement.
sealed class Flight : Form {
    IntPtr thumb;
    Rectangle start,end;
    readonly Stopwatch clock=new Stopwatch();
    readonly Timer tick=new Timer{Interval=10};
    internal int frames;
    internal bool Running { get {return thumb!=IntPtr.Zero;} }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams; cp.ExStyle|=0x080000A0; return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        base.WndProc(ref m);
    }
    public Flight(){
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
        TopMost=true; StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(32,36,44);
        tick.Tick+=(s,e)=>Step();
    }
    internal static double Ease(double t){
        t=Math.Max(0,Math.Min(1,t));
        return 1-Math.Pow(1-t,3);
    }
    internal static Rectangle Between(Rectangle from,Rectangle to,double t){
        double k=Ease(t);
        return new Rectangle((int)Math.Round(from.X+(to.X-from.X)*k),
            (int)Math.Round(from.Y+(to.Y-from.Y)*k),
            (int)Math.Round(from.Width+(to.Width-from.Width)*k),
            (int)Math.Round(from.Height+(to.Height-from.Height)*k));
    }
    internal static Rectangle Fit(Rectangle slot, Size size){
        double scale=Math.Min((double)slot.Width/size.Width,(double)slot.Height/size.Height);
        int w=Math.Max(1,(int)(size.Width*scale)),h=Math.Max(1,(int)(size.Height*scale));
        return new Rectangle(slot.Left+(slot.Width-w)/2,slot.Top+(slot.Height-h)/2,w,h);
    }
    internal static GraphicsPath Round(Rectangle box,int radius){
        var path=new GraphicsPath();
        int d=Math.Min(Math.Min(box.Width,box.Height),radius*2);
        if(d<2){path.AddRectangle(box);return path;}
        path.AddArc(box.Left,box.Top,d,d,180,90);
        path.AddArc(box.Right-d,box.Top,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);
        path.AddArc(box.Left,box.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    public void Begin(Item outgoing, Rectangle slot,Rectangle work){
        Stop();
        Win.Box r;
        if(!outgoing.Valid || Win.IsIconic(outgoing.h) || !Win.GetWindowRect(outgoing.h,out r))return;
        var source=Rectangle.Intersect(r.Rect,work);
        if(source.Width<80 || source.Height<60 || !work.Contains(slot))return;
        Bounds=Rectangle.Union(source,slot);
        if(Win.DwmRegisterThumbnail(Handle,outgoing.h,out thumb)!=0){thumb=IntPtr.Zero;return;}
        Size size;
        if(Win.DwmQueryThumbnailSourceSize(thumb,out size)!=0 || size.Width<1 || size.Height<1){Stop();return;}
        start=Fit(source,size);end=Fit(slot,size);
        start.Offset(-Left,-Top);end.Offset(-Left,-Top);
        frames=0;
        if(!DrawFrame(0)){Stop();return;}
        Show();clock.Restart();tick.Start();
    }
    bool DrawFrame(double t){
        var box=Between(start,end,t);
        using(var path=Round(box,9))Region=new Region(path);
        var props=new Win.Props{flags=13,visible=1,opacity=255,dest=new Win.Box(box)};
        frames++;
        return Win.DwmUpdateThumbnailProperties(thumb,ref props)==0;
    }
    void Step(){
        double t=clock.Elapsed.TotalMilliseconds/195.0;
        if(t>=1 || !DrawFrame(t))Stop();
    }
    public void Stop(){
        tick.Stop();clock.Stop();
        if(Visible)Hide();
        if(Running){Win.DwmUnregisterThumbnail(thumb);thumb=IntPtr.Zero;}
    }
    protected override void Dispose(bool disposing){
        if(disposing){Stop();tick.Dispose();}
        base.Dispose(disposing);
    }
}
