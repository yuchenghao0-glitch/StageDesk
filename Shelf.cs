using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;

partial class Shelf : Form {
    internal readonly Desk desk=new Desk();
    readonly Timer timer=new Timer{Interval=32};
    readonly NotifyIcon tray=new NotifyIcon();
    internal readonly ContextMenuStrip menu=new ContextMenuStrip();
    internal readonly List<IntPtr> thumbs=new List<IntPtr>();
    readonly List<Item> cards=new List<Item>();
    int pad,row,head,offset,hover=-1,visibility;
    bool paused,showEdge,hot;
    string signature;
    DateTime settle,edgeUntil;
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams; cp.ExStyle|=0x08000080; return cp;}
    }
    internal readonly List<Shelf> peers=new List<Shelf>();
    internal Rectangle area=Screen.PrimaryScreen.WorkingArea;
    internal string display=Screen.PrimaryScreen.DeviceName;
    readonly Shelf owner;
    bool dragging,desktop,dragCard;
    Point pressedAt;
    Item pressed;
    readonly ToolTip hint=new ToolTip{InitialDelay=400,ReshowDelay=100,AutoPopDelay=9000};
    internal void ToggleDesktop(){
        if(desktop){
            desktop=false;
            var last=desk.items.FirstOrDefault(w=>w.Valid);
            if(last!=null)Switch(last,true);
        }else if(desk.active!=null){
            flight.Stop();
            if(motion){
                int n=Math.Min(Math.Max(1,(area.Height-head-pad)/row),desk.items.Select(GroupKey).Distinct().Count());
                int y=area.Top+(area.Height-head-n*row)/2;
                flight.Begin(desk.active,new Rectangle(area.Left+pad,y+head+pad,14*pad,8*pad),area);
            }
            desktop=true;
            foreach(var w in desk.items)w.Park();
            desk.active=null;
        }
        signature=null;offset=0;Delay();LayoutShelf();
    }
    internal void Detach(){
        var current=desk.active;
        var other=desk.items.FirstOrDefault(w=>w!=current && desk.Together(w,current));
        if(other==null || desk.mode!=0)return;
        desk.Split(current);Switch(other,true);
    }
    internal bool Join(Item w,Point drop){
        if(!area.Contains(drop) || drop.X<area.Left+Width || desk.mode!=0 ||
           desk.active==null || !desk.items.Contains(w) || !w.Valid)return false;
        w.group=desk.active.group;Switch(w,true);return true;
    }
    public Shelf(bool test,Shelf parent=null) {
        owner=parent??this;
        InitMotion();
        desk.owns=h=>Screen.FromHandle(h).DeviceName==display;
        Text="StageDesk · 台前调度";
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual; TopMost=true; DoubleBuffered=true;
        BackColor=Color.FromArgb(28,33,44); ForeColor=Color.White;
        Font=new Font("Microsoft YaHei UI",9);
        using(var g=CreateGraphics()) pad=Math.Max(8,(int)(10*g.DpiX/96));
        row=12*pad; head=4*pad;
        Bounds=new Rectangle(-2000,-2000,16*pad,head);
        Icon=AppIcons.Large; tray.Icon=AppIcons.Small;
        InitAppearance(test); InitSettings();
        if(test || parent!=null)return;
        tray.Text=Text; tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(s,e)=>Pause();
        tray.Visible=true;
        timer.Tick+=(s,e)=>Poll();
        Shown+=(s,e)=>{
            hot=Win.RegisterHotKey(Handle,1,0x4003,(uint)Keys.F10);
            tray.ShowBalloonTip(3500,"StageDesk 已启用","右键侧栏管理窗口"+(hot?"，Ctrl + Alt + F10 暂停或恢复":"，双击托盘图标暂停或恢复"),ToolTipIcon.Info);
            timer.Start(); UpdateDisplays();
        };
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312 && m.WParam.ToInt32()==1){Pause(); return;}
        base.WndProc(ref m);
        if((m.Msg==0x31E || m.Msg==0x1A) && owner!=null && IsHandleCreated)RefreshGlass();
    }
    internal void UpdateDisplays() {
        if(menu.Visible || peers.Any(s=>s.menu.Visible))return;
        bool down=(Control.MouseButtons&MouseButtons.Left)!=0;
        if(down){dragging=true;return;}
        if(dragging){dragging=false;return;}
        var screens=Screen.AllScreens;
        var main=screens.FirstOrDefault(s=>s.Primary);
        if(main==null)return;
        if(main.DeviceName!=display){
            ResetStage();
            foreach(var child in peers)child.Close();
            peers.Clear();
            display=main.DeviceName;
        }
        area=main.WorkingArea;
        foreach(var child in peers.Where(p=>!screens.Any(s=>s.DeviceName==p.display)).ToArray()){
            child.Close(); peers.Remove(child);
        }
        foreach(var screen in screens.Where(s=>!s.Primary)){
            var child=peers.Find(p=>p.display==screen.DeviceName);
            if(child==null){
                child=new Shelf(false,this){display=screen.DeviceName};
                peers.Add(child);
            }
            child.area=screen.WorkingArea;
        }
        if(paused)return;
        // Observe the same foreground for every screen, even if restoring a window changes focus.
        IntPtr fg=Win.GetForegroundWindow();
        RefreshDesk(fg);
        foreach(var child in peers)child.RefreshDesk(fg);
    }
    void ResetStage(){
        StopMotion(); desktop=false; Hide(); ClearThumbs(); cards.Clear(); desk.Release(); Delay();
    }
    internal void Pause() {
        paused=!paused; tray.Text=paused?"StageDesk · 已暂停":Text;
        if(paused){ResetStage(); foreach(var child in peers)child.ResetStage();}
        else {signature=null; Delay(); foreach(var child in peers)child.Delay();}
    }
    void Delay(){settle=DateTime.UtcNow.AddMilliseconds(160);}
    internal void Switch(Item w,bool focus) {
        if(!desk.items.Contains(w) || (!Win.IsIconic(w.h) && !desk.owns(w.h)))return;
        var old=desk.active;
        flight.Stop();
        if(motion && focus && old!=null && !desk.Together(w,old) && desk.items.Contains(old)){
            int groups=desk.items.Where(i=>!desk.Together(i,w)).Select(GroupKey).Distinct().Count();
            int capacity=Math.Max(1,(area.Height-head-pad)/row);
            int top=area.Top+(area.Height-head-Math.Min(capacity,groups)*row)/2;
            flight.Begin(old,new Rectangle(area.Left+pad,top+head+pad,14*pad,8*pad),area);
        }
        desktop=false; desk.Select(w,focus); Delay(); offset=0; signature=null;
        if(focus)LayoutShelf();
        showEdge=false;
    }
    internal void RefreshDesk(IntPtr fg) {
        if(paused || menu.Visible || DateTime.UtcNow<settle)return;
        desk.Scan();

        var root=Win.GetAncestor(fg,3);
        var next=desk.items.Find(w=>w.h==fg || w.h==root);
        if(desktop){
            next=desk.items.FirstOrDefault(w=>!w.parked && (w.h==fg || w.h==root))
                ??desk.items.FirstOrDefault(w=>!w.parked);
            if(next==null){LayoutShelf();return;}
        }
        if(next==null)next=desk.active??desk.items.FirstOrDefault(w=>!w.parked)??desk.items.FirstOrDefault();
        if(next!=null && (next!=desk.active || desk.items.Any(w=>!desk.Together(next,w) && !w.parked)))
            Switch(next,false);
        LayoutShelf();
    }
    internal void LayoutShelf() {

        int width=16*pad;
        var others=desk.items.Where(w=>!desk.Together(w,desk.active))
            .GroupBy(GroupKey).Select(g=>g.First()).ToList();
        int capacity=Math.Max(1,(area.Height-head-pad)/row);
        offset=Math.Max(0,Math.Min(offset,others.Count-capacity));
        var visible=others.Skip(offset).Take(capacity).ToList();
        int height=head+visible.Count*row;
        var box=new Rectangle(area.Left,area.Top+(area.Height-height)/2,width,height);
        var p=Cursor.Position;
        if(p.X>=area.Left && p.X<=area.Left+10 && area.Contains(p)){showEdge=true;edgeUntil=DateTime.UtcNow.AddMilliseconds(600);}
        else if(!box.Contains(p) && DateTime.UtcNow>edgeUntil)showEdge=false;
        bool covered=desk.items.Any(w=>{
            Win.Box r;
            return desk.Together(w,desk.active) && Win.GetWindowRect(w.h,out r) && r.Rect.IntersectsWith(box);
        });
        if((visibility==2 || (visibility==0 && covered)) && !showEdge && !box.Contains(p)){
            Reveal(false); return;
        }
        if(Bounds!=box){Bounds=box;ClipShelf();}
        string key=desktop+"|"+offset+"|"+others.Count+"|"+string.Join("|",visible.Select(w=>
            string.Join(",",desk.items.Where(i=>desk.Together(i,w)).Select(i=>i.h+" "+i.name))));
        if(signature!=key) {
            ClearThumbs(); signature=key; cards.Clear(); cards.AddRange(visible);
            hover=-2; hint.SetToolTip(this,null);
            for(int k=0;k<cards.Count;k++){
                var members=desk.items.Where(i=>desk.Together(i,cards[k])).Take(4).ToArray();
                for(int j=0;j<members.Length;j++)AddThumb(k,members[j],j,members.Length);
            }
            ApplyHover(1); Invalidate();
        }
        Reveal(true);
    }
    void ClearThumbs() {
        foreach(var t in thumbs)Win.DwmUnregisterThumbnail(t);
        thumbs.Clear(); previews.Clear(); signature=null;
    }
    void AddThumb(int k,Item member,int index,int count) {
        IntPtr t; Size size;
        if(Win.DwmRegisterThumbnail(Handle,member.h,out t)!=0)return;
        thumbs.Add(t);
        if(Win.DwmQueryThumbnailSourceSize(t,out size)!=0 || size.Width<=0 || size.Height<=0)return;
        int cols=count>1?2:1,rows=count>2?2:1;
        int cw=(Width-2*pad)/cols,ch=8*pad/rows;
        double scale=Math.Min((cw-3.0)/size.Width,(ch-3.0)/size.Height);
        int w=Math.Max(1,(int)(size.Width*scale)),h=Math.Max(1,(int)(size.Height*scale));
        int x=pad+(index%cols)*cw+(cw-w)/2;
        int y=head+row*k+pad+(index/cols)*ch+(ch-h)/2;
        var props=new Win.Props{flags=13,visible=1,opacity=255,
            dest=new Win.Box(new Rectangle(x,y,w,h))};
        if(Win.DwmUpdateThumbnailProperties(t,ref props)!=0){thumbs.Remove(t); Win.DwmUnregisterThumbnail(t);}
        else previews.Add(new Preview{handle=t,box=props.dest.Rect,card=k,amount=-1});
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
        LabelText(g,desktop?"返回窗口":"显示桌面",new Rectangle(pad,0,Width-5*pad,head),Accent,flags);
        LabelText(g,"···",new Rectangle(Width-4*pad,0,4*pad,head),ForeColor,flags|TextFormatFlags.HorizontalCenter);
        for(int k=0;k<cards.Count;k++){
            int y=head+k*row;
            int light=(int)(Highlight(k)*35);
            using(var shape=Flight.Round(new Rectangle(pad/2,y,Width-pad,row-pad/2),pad))
            using(var b=new SolidBrush(Color.FromArgb(glass?62+light*2:255,daylight?Color.FromArgb(255-light,255-light/2,255):Color.FromArgb(38+light,45+light,59+light)))){
                g.FillPath(b,shape);
                if(light>0 || glass)using(var pen=new Pen(Color.FromArgb(40+light*4,light>0?Accent:Color.White)))g.DrawPath(pen,shape);
            }
            var w=cards[k]; int count=desk.items.Count(i=>desk.Together(i,w));
            LabelText(g,(count>1?"["+count+"] ":"")+w.name,new Rectangle(pad,y+9*pad,Width-2*pad,2*pad+pad/2),ForeColor,flags);
        }
    }
    int Hit(int y){return y<head?-1:(y-head)/row;}
    protected override void OnMouseDown(MouseEventArgs e){
        int k=Hit(e.Y);
        pressedAt=e.Location; dragCard=false;
        pressed=e.Button==MouseButtons.Left && k>=0 && k<cards.Count ? cards[k]:null;
        if(pressed!=null)Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(pressed!=null && e.Button==MouseButtons.Left && desk.mode==0 && desk.active!=null &&
           (dragCard || Math.Abs(e.X-pressedAt.X)>SystemInformation.DragSize.Width ||
            Math.Abs(e.Y-pressedAt.Y)>SystemInformation.DragSize.Height)){
            dragCard=true;
            var p=PointToScreen(e.Location);
            Cursor=area.Contains(p) && p.X>=area.Left+Width?Cursors.Cross:Cursors.No;
            return;
        }
        int n=Hit(e.Y);
        if(n==hover)return;
        hover=n;AnimateHover();
        string tip="单击只切换本屏桌面，右键打开菜单";
        if(n>=0 && n<cards.Count){
            tip=string.Join(Environment.NewLine,desk.items.Where(i=>desk.Together(i,cards[n])).Select(i=>i.name));
            if(desk.mode==0 && desk.active!=null)tip+="\n拖到本屏右侧或 Shift + 单击加入当前组";
        }
        hint.SetToolTip(this,tip);
    }
    protected override void OnMouseLeave(EventArgs e){hover=-2;AnimateHover();}
    protected override void OnMouseWheel(MouseEventArgs e){offset-=Math.Sign(e.Delta); LayoutShelf();}
    protected override void OnMouseUp(MouseEventArgs e){
        var w=pressed; pressed=null;
        bool moved=dragCard;dragCard=false;Cursor=Cursors.Default;Capture=false;
        if(e.Button==MouseButtons.Right){ShowSettings(Cursor.Position);return;}
        if(e.Button!=MouseButtons.Left)return;
        if(moved && w!=null){Join(w,PointToScreen(e.Location));return;}
        if(!ClientRectangle.Contains(e.Location))return;
        int k=Hit(e.Y);
        if(k<0 && pressedAt.Y<head){
            if(e.X>=Width-4*pad)ShowSettings(Cursor.Position);else ToggleDesktop();
            return;
        }
        if(k<0 || k>=cards.Count || cards[k]!=w || w==null || !w.Valid)return;
        if((ModifierKeys&Keys.Shift)!=0 && desk.mode==0 && desk.active!=null)w.group=desk.active.group;
        Switch(w,true);
    }
    ToolStripMenuItem Option(string label,bool selected,Action action) {
        var entry=new ToolStripMenuItem(label){Checked=selected};
        entry.Click+=(s,e)=>action(); return entry;
    }
    internal void BuildMenu() {
        foreach(var old in menu.Items.Cast<ToolStripItem>().ToArray()){menu.Items.Remove(old);old.Dispose();}
        menu.Items.Add(Option((owner.paused?"恢复全部屏幕":"暂停并还原全部屏幕")+(owner.hot?"   Ctrl+Alt+F10":""),false,owner.Pause));
        if(!owner.paused)menu.Items.Add(Option(desktop?"返回本屏窗口":"显示本屏桌面",false,ToggleDesktop));
        var all=new ToolStripMenuItem("切换本屏窗口");
        foreach(var i in desk.items) {
            var w=i;
            all.DropDownItems.Add(Option(w.name.Replace("&","&&"),w==desk.active,()=>Switch(w,true)));
        }
        all.Enabled=!paused && all.DropDownItems.Count>0; menu.Items.Add(all);
        var mode=new ToolStripMenuItem("本屏窗口分组");
        string[] modes={"手动分组（Shift + 单击加入）","每次一个窗口","同一进程一起显示"};
        for(int k=0;k<3;k++){
            int n=k;
            mode.DropDownItems.Add(Option(modes[n],desk.mode==n,()=>{
                desk.mode=n; if(desk.active!=null)Switch(desk.active,true);
            }));
        }
        menu.Items.Add(mode);
        if(desk.mode==0 && desk.items.Count(i=>desk.Together(i,desk.active))>1)
            menu.Items.Add(Option("将当前窗口移出组",false,Detach));
        var side=new ToolStripMenuItem("本屏侧栏显示");
        string[] styles={"被遮挡时收起","始终悬浮","仅靠近左边缘时显示"};
        for(int k=0;k<3;k++){
            int n=k; side.DropDownItems.Add(Option(styles[n],visibility==n,()=>visibility=n));
        }
        menu.Items.Add(side); menu.Items.Add(AppearanceMenu());
        menu.Items.Add(Option("本屏过渡动画",motion,()=>SetMotion(!motion)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Option("退出并还原全部屏幕",false,owner.Close));
        StyleMenu(menu,new MenuPainter(daylight,ForeColor));
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        timer.Stop(); menuWatch.Stop(); menuWatch.Dispose(); menu.Dispose(); StopMotion(); flight.Dispose(); frames.Dispose();
        foreach(var child in peers)child.Close();
        peers.Clear(); ClearThumbs(); desk.Release();
        if(hot)Win.UnregisterHotKey(Handle,1);
        tray.Visible=false; tray.Dispose(); hint.Dispose();
        base.OnFormClosing(e);
    }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        if(args.Contains("--test")) {
            using(var context=new ApplicationContext())
            using(var start=new Timer{Interval=10}){
                start.Tick+=(s,e)=>{start.Stop();try{Check.Run();}finally{context.ExitThread();}};
                start.Start();Application.Run(context);
            }
            return;
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\StageDesk-v1",out first)){
            if(!first){MessageBox.Show("StageDesk 已运行，请右键托盘图标管理。");return;}
            using(var shelf=new Shelf(false)){
                try{Application.Run(shelf);}finally{foreach(var child in shelf.peers)child.desk.Release(); shelf.desk.Release();}
            }
        }
    }
}
