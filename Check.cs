using System;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;

static class Check {
    // Keep test windows out of any already-running copy of StageDesk.
    sealed class Demo : Form {
        protected override CreateParams CreateParams {
            get {var p=base.CreateParams; p.ExStyle|=128;return p;}
        }
    }
    static void Settings(Shelf shelf) {
        var spot=new Point(shelf.Right+12,shelf.Top);
        shelf.ChangeGlass(false);Pump();
        Assert(!shelf.glass && shelf.thumbs.Count==2,"solid mode retains previews");
        shelf.ChangeGlass(true);Pump();
        Assert(shelf.glass==(!SystemInformation.HighContrast && Shelf.TransparencyEnabled()) && shelf.Visible && shelf.thumbs.Count==2,"glass toggle retains previews");
        shelf.ChangeTheme(1);
        Assert(shelf.BackColor.GetBrightness()>0.85 && shelf.ForeColor.GetBrightness()<0.3,"light contrast");
        shelf.ShowSettings(spot);
        Assert(shelf.menu.Visible,"popup opens");
        var sub=shelf.menu.Items.OfType<ToolStripMenuItem>().Single(x=>x.Text.StartsWith("外观"));
        sub.ShowDropDown();
        var bounds=sub.DropDown.Bounds;
        shelf.OutsidePress(new Point(bounds.Left+15,bounds.Top+12),MouseButtons.Left,false);
        Assert(shelf.menu.Visible && sub.DropDown.Visible,"submenu stays interactive");
        shelf.OutsidePress(new Point(shelf.Left,shelf.Top),MouseButtons.Left,false);Pump();
        Assert(!shelf.menu.Visible && !sub.DropDown.Visible,"outside dismisses popup and children");
        shelf.ChangeTheme(2);shelf.ShowSettings(spot);
        Assert(shelf.menu.Visible && shelf.menu.ForeColor.GetBrightness()>0.85 && shelf.BackColor.GetBrightness()<0.3,"dark contrast and reopen "+shelf.menu.Visible+" "+shelf.menu.ForeColor+" "+shelf.BackColor+" visible="+shelf.Visible);
        shelf.OutsidePress(spot,MouseButtons.None,true);Pump();
        Assert(!shelf.menu.Visible,"escape dismissal");
        shelf.ChangeTheme(0);
        Assert(shelf.theme==0 && shelf.thumbs.Count==2,"follow Windows keeps previews");
    }
    static void Pump(){
        var clock=System.Diagnostics.Stopwatch.StartNew(); while(clock.ElapsedMilliseconds<470){Application.DoEvents();System.Threading.Thread.Sleep(5);}
    }
    static void Assert(bool ok,string name){
        File.AppendAllText("test.log",(ok?"PASS ":"FAIL ")+name+Environment.NewLine);
        if(!ok)throw new Exception(name);
    }
    static void Dual(){
        using(var left=new Shelf(true))
        using(var right=new Shelf(true,left))
        using(var a=new Demo{Text="Left A"})
        using(var b=new Demo{Text="Left B"})
        using(var c=new Demo{Text="Right C"})
        using(var d=new Demo{Text="Right D"}){
            left.peers.Add(right); left.ChangeTheme(1);Assert(left.daylight && right.daylight,"theme reaches both screens");left.ChangeTheme(2);Assert(!left.daylight && !right.daylight,"night mode both screens");
            var area=Screen.PrimaryScreen.WorkingArea;
            int mid=area.Left+area.Width/2;
            left.area=Rectangle.FromLTRB(area.Left,area.Top,mid,area.Bottom);
            right.area=Rectangle.FromLTRB(mid,area.Top,area.Right,area.Bottom);
            var displays=Screen.AllScreens.OrderBy(s=>s.Bounds.X).ThenBy(s=>s.Bounds.Y).ToArray();
            if(displays.Length>=2){
                left.display=displays[0].DeviceName;right.display=displays[1].DeviceName;
                left.area=area=displays[0].WorkingArea;right.area=displays[1].WorkingArea;mid=displays[1].WorkingArea.Left;
                Assert(left.display!=right.display,"two separate Windows displays");
            }
            var rightArea=right.area; var forms=new[]{a,b,c,d};
            var only=new HashSet<IntPtr>(forms.Select(f=>f.Handle));
            foreach(var shelf in new[]{left,right}){
                shelf.desk.testOnly=only;
                if(displays.Length<2)shelf.desk.owns=h=>{
                    Win.Box r;
                    var region=shelf.area; return Win.GetWindowRect(h,out r) && region.Contains((r.left+r.right)/2,(r.top+r.bottom)/2);
                };
            }
            foreach(var f in forms){
                f.StartPosition=FormStartPosition.Manual; f.Size=new Size(220,170);
                f.Location=new Point((f==a||f==b?area.Left:mid)+210,(f==a||f==b?area.Top:rightArea.Top)+100);
                f.Show(); Win.ShowWindowAsync(f.Handle,4);
            }
            Pump();
            left.RefreshDesk(a.Handle); right.RefreshDesk(c.Handle); Pump();Pump();
            Assert(left.desk.items.Count==2 && right.desk.items.Count==2 && left.Left==area.Left && right.Left==mid,"dual independent shelves");
            Assert(left.thumbs.Count==1 && right.thumbs.Count==1,"dual separate thumbnails");
            left.ChangeGlass(false);Assert(!left.glass && !right.glass,"disable both backgrounds");
            left.ChangeGlass(true);Pump();
            Assert(left.glass==right.glass && left.glass==(!SystemInformation.HighContrast && Shelf.TransparencyEnabled()) && left.thumbs.Count==1 && right.thumbs.Count==1,"dual glass and live previews");
            left.ToggleDesktop();Pump();Pump();left.RefreshDesk(c.Handle);
            Assert(Win.IsIconic(a.Handle)&&Win.IsIconic(b.Handle)&&!Win.IsIconic(c.Handle)&&left.desk.active==null,"show desktop only on left");
            left.ToggleDesktop();Pump();Pump();
            Assert(!Win.IsIconic(a.Handle)&&Win.IsIconic(b.Handle)&&!Win.IsIconic(c.Handle),"return from desktop");
            left.Switch(left.desk.items.Single(i=>i.h==b.Handle),true);Pump();Pump();
            right.RefreshDesk(b.Handle);
            Assert(Win.IsIconic(a.Handle)&&!Win.IsIconic(b.Handle)&&!Win.IsIconic(c.Handle)&&Win.IsIconic(d.Handle),"left switch preserves right");
            right.Switch(right.desk.items.Single(i=>i.h==d.Handle),true);Pump();Pump();
            left.RefreshDesk(d.Handle);Pump();
            Assert(Win.IsIconic(a.Handle)&&!Win.IsIconic(b.Handle)&&Win.IsIconic(c.Handle)&&!Win.IsIconic(d.Handle),"right switch preserves left");
            b.Location=new Point(mid+240,rightArea.Top+180);Pump();
            left.RefreshDesk(b.Handle);right.RefreshDesk(b.Handle);Pump();Pump();
            Assert(left.desk.items.Count==1 && right.desk.items.Count==3 && right.desk.active.h==b.Handle && !Win.IsIconic(a.Handle)&&Win.IsIconic(d.Handle),"move left to right and restore source");
            b.Location=new Point(area.Left+240,area.Top+180);Pump();
            left.RefreshDesk(b.Handle);right.RefreshDesk(b.Handle);Pump();Pump();
            Assert(left.desk.items.Count==2 && right.desk.items.Count==2 && left.desk.active.h==b.Handle && !Win.IsIconic(d.Handle)&&Win.IsIconic(a.Handle),"move right to left");
            right.desk.mode=2;right.Switch(right.desk.active,false);Pump();
            Assert(!Win.IsIconic(c.Handle)&&Win.IsIconic(a.Handle),"process group limited to screen");
            left.Pause();Pump();
            Assert(forms.All(f=>!Win.IsIconic(f.Handle))&&!left.Visible&&!right.Visible,"pause both screens");
            left.Pause();Pump();Pump();right.desk.mode=0;
            left.RefreshDesk(a.Handle);right.RefreshDesk(c.Handle);Pump();
            Assert(Win.IsIconic(b.Handle)&&Win.IsIconic(d.Handle),"resume both screens");
            left.Close();Pump();
            Assert(forms.All(f=>!Win.IsIconic(f.Handle))&&right.IsDisposed,"exit both screens");
        }
    }
    public static void Run(){
        File.WriteAllText("test.log","");
        try{
            using(var shelf=new Shelf(true))
            using(var a=new Demo{Text="A"})
            using(var b=new Demo{Text="B"})
            using(var c=new Demo{Text="C"})
            using(var d=new Demo{Text="D"}){
                Assert(AppIcons.Embedded && shelf.Icon==AppIcons.Large && AppIcons.Small.Width>=16,"embedded application and tray icons");
                shelf.SetMotion(true);
                var origin=new Rectangle(-1200,20,900,600);var end=new Rectangle(-1500,200,140,90);
                Assert(Flight.Between(origin,end,0)==origin && Flight.Between(origin,end,1)==end &&
                    Flight.Between(origin,end,0.5).Width<520,"easing and negative display coordinates");
                var desk=shelf.desk;
                desk.testOnly=new HashSet<IntPtr>{a.Handle,b.Handle,c.Handle,d.Handle};
                foreach(var f in new[]{a,b,c,d}){
                    f.StartPosition=FormStartPosition.Manual; f.Location=new Point(400,180);f.Show(); Win.ShowWindowAsync(f.Handle,4);
                }
                Pump(); b.WindowState=FormWindowState.Maximized; d.WindowState=FormWindowState.Minimized; Pump();
                desk.Scan(); Assert(desk.items.Count==3,"skip pre-minimized");
                var one=desk.items.First(i=>i.h==a.Handle);
                var two=desk.items.First(i=>i.h==b.Handle);
                var three=desk.items.First(i=>i.h==c.Handle);
                shelf.Switch(one,true);Pump();shelf.LayoutShelf();Pump();
                Assert(!Win.IsIconic(a.Handle)&&Win.IsIconic(b.Handle)&&Win.IsIconic(c.Handle),"isolate");
                Assert(shelf.Visible && shelf.Height>150,"shelf");
                Assert(shelf.thumbs.Count==2,"DWM thumbnails");
                shelf.Reveal(false);Pump();Assert(!shelf.Visible && shelf.thumbs.Count==0,"animated hide clears previews");
                shelf.LayoutShelf();Pump();Assert(shelf.Visible && shelf.thumbs.Count==2,"animated reveal rebuilds previews");
                shelf.Reveal(false);Application.DoEvents();shelf.Reveal(true);Pump();
                Assert(shelf.Visible && shelf.Region.IsVisible(shelf.Width-3,shelf.Height/2),"reverse reveal");
                shelf.Switch(three,true);
                Assert(shelf.flight.Running,"DWM outgoing transition starts");
                Pump();
                Assert(!shelf.flight.Running && shelf.flight.frames>1 && !Win.IsIconic(c.Handle),"transition advances and releases frames="+shelf.flight.frames+" active="+!Win.IsIconic(c.Handle));
                shelf.SetMotion(false);shelf.Switch(one,true);Pump();
                Assert(!shelf.flight.Running && !Win.IsIconic(a.Handle),"instant motion fallback");
                shelf.SetMotion(true);
                shelf.Switch(three,true);shelf.Switch(one,true);Pump();
                Assert(!Win.IsIconic(a.Handle)&&Win.IsIconic(c.Handle)&&!shelf.flight.Running,"rapid switch latest selection wins");
                shelf.BuildMenu(); shelf.BuildMenu(); Settings(shelf);
                b.WindowState=FormWindowState.Maximized; Pump();shelf.RefreshDesk(b.Handle);Pump();
                Assert(desk.active==two,"foreground change to restored window");
                Assert(Win.IsZoomed(b.Handle)&&Win.IsIconic(a.Handle),"restore maximized");
                Assert(!shelf.Join(three,new Point(shelf.Left-20,shelf.Top)),"cancel drop outside display");
                Assert(shelf.Join(three,new Point(shelf.Right+40,shelf.Top+40)),"drop on own display");Pump();
                Assert(!Win.IsIconic(c.Handle)&&!Win.IsIconic(b.Handle),"group");
                shelf.Switch(one,true);Pump();shelf.LayoutShelf();
                Assert(shelf.thumbs.Count==2,"multi-window group previews");
                shelf.Switch(three,true);Pump();
                shelf.Detach();Pump();
                Assert(Win.IsIconic(c.Handle)&&Win.IsZoomed(b.Handle)&&desk.active==two,"detach leaves remaining group visible");
                shelf.Switch(three,true);Pump();
                Assert(Win.IsIconic(b.Handle),"split");
                desk.mode=2;shelf.Switch(one,true);Pump();
                Assert(!Win.IsIconic(b.Handle)&&!Win.IsIconic(c.Handle),"process group");
                desk.mode=1;shelf.Switch(one,true);Pump();
                c.Close(); Pump();desk.Scan();Assert(desk.items.Count==2,"closed window");
                shelf.Pause();Pump();
                Assert(Win.IsZoomed(b.Handle)&&Win.IsIconic(d.Handle)&&!Win.IsIconic(a.Handle),"release");
                shelf.Pause();Pump();Pump();shelf.RefreshDesk(a.Handle);Pump();
                Assert(Win.IsIconic(a.Handle)!=Win.IsIconic(b.Handle),"resume");
                shelf.Close();Pump();
                Assert(!Win.IsIconic(a.Handle)&&!Win.IsIconic(b.Handle)&&Win.IsIconic(d.Handle),"exit");
            }
            Dual();
        }catch(Exception e){File.AppendAllText("test.log",e.ToString());Environment.ExitCode=1;}
    }
}
