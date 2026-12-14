using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;

partial class Shelf {
    sealed class Preview {
        public IntPtr handle;
        public Rectangle box;
        public int card;
        public double amount;
    }
    readonly List<Preview> previews=new List<Preview>();
    internal readonly Flight flight=new Flight();
    readonly Timer frames=new Timer{Interval=10};
    readonly Stopwatch clock=Stopwatch.StartNew();
    long lastFrame,nextScan;
    IntPtr lastForeground;
    bool motion,open;
    double progress;
    internal long GroupKey(Item w){return desk.mode==2?(long)w.pid:desk.mode==1?w.h.ToInt64():w.group;}
    void InitMotion(){
        motion=SystemInformation.IsMenuAnimationEnabled && !SystemInformation.TerminalServerSession;
        frames.Tick+=(s,e)=>Frame();
    }
    void Poll(){
        if(paused || menu.Visible || peers.Any(p=>p.menu.Visible))return;
        FollowSystem();
        long now=clock.ElapsedMilliseconds;
        var fg=Win.GetForegroundWindow();
        if(now>=nextScan || fg!=lastForeground || dragging || Control.MouseButtons!=MouseButtons.None){
            nextScan=now+200;lastForeground=fg;UpdateDisplays();return;
        }
        Edge();foreach(var child in peers)child.Edge();
    }
    void Edge(){
        var p=Cursor.Position;
        if(showEdge || (p.X>=area.Left && p.X<area.Left+11 && area.Contains(p)))LayoutShelf();
    }
    internal void SetMotion(bool enabled){
        motion=enabled;
        if(!enabled){
            flight.Stop();frames.Stop();progress=open?1:0;
            ApplyHover(1);ClipShelf();
            if(!open){Hide();ClearThumbs();}
        }
    }
    void StopMotion(){
        flight.Stop();  frames.Stop();open=false;progress=0;showEdge=false;
    }
    void Wake(){
        if(frames.Enabled)return;
        lastFrame=clock.ElapsedMilliseconds;frames.Start();
    }
    internal void Reveal(bool value){
        if(value==open && Visible==value)return;
        open=value;
        if(!motion || (!value && progress==0)){
            progress=value?1:0;ClipShelf();
            if(value)Show();else{Hide();ClearThumbs();}
            return;
        }
        if(value && !Visible){progress=0.025;ClipShelf();Show();}
        Wake();
    }
    void ClipShelf(){
        if(Width<1 || Height<1)return;
        int width=Math.Max(1,(int)Math.Round(Width*Flight.Ease(progress)));
        using(var path=Flight.Round(new Rectangle(0,0,width,Height),pad))
            Region=new Region(path);
    }
    void AnimateHover(){
        if(!motion){ApplyHover(1);return;}
        Wake();
    }
    double Highlight(int card){
        var p=previews.Find(x=>x.card==card);
        return p==null?(card==hover?1:0):p.amount;
    }
    bool ApplyHover(double delta){
        bool again=false,changed=false;
        foreach(var p in previews){
            double target=p.card==hover?1:0;
            if(p.amount==target)continue;
            p.amount+=Math.Sign(target-p.amount)*Math.Min(delta,Math.Abs(target-p.amount));
            var r=p.box;
            double shrink=(1-Flight.Ease(p.amount))*0.035;
            r.Inflate(-(int)(r.Width*shrink),-(int)(r.Height*shrink));
            var props=new Win.Props{flags=5,dest=new Win.Box(r),opacity=(byte)(230+p.amount*25)};
            Win.DwmUpdateThumbnailProperties(p.handle,ref props);
            again|=p.amount!=target;changed=true;
        }
        if(changed)Invalidate();
        return again;
    }
    void Frame(){
        long now=clock.ElapsedMilliseconds;
        double dt=Math.Max(1,now-lastFrame);lastFrame=now;
        bool again=ApplyHover(dt/105);
        if(progress!=(open?1:0)){
            progress=open?Math.Min(1,progress+dt/155):Math.Max(0,progress-dt/125);
            ClipShelf();
            if(progress==0){Hide();ClearThumbs();}
            else if(progress<1)again=true;
        }
        if(!again)frames.Stop();
    }
}
