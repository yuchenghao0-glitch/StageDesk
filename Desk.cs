using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

class Item {
    public IntPtr h;
    public uint pid;
    public string name;
    public int group;
    public bool parked,zoom;
    // Commands are queued on the target UI thread. A second click can arrive
    // before IsIconic reflects the previous command.
    int pending;
    long sent;
    public int Pending {
        get {
            if(pending!=0 && (Win.IsIconic(h)==(pending==1) ||
               System.Diagnostics.Stopwatch.GetTimestamp()-sent>System.Diagnostics.Stopwatch.Frequency/2))pending=0;
            return pending;
        }
    }
    void Queue(int direction){
        pending=direction; sent=System.Diagnostics.Stopwatch.GetTimestamp();
    }
    public bool Valid {get{return Win.Pid(h)==pid && Win.IsWindowVisible(h);}}
    public void Park() {
        if(parked || !Valid || (Win.IsIconic(h) && Pending!=-1))return;
        if(!Win.IsIconic(h))zoom=Win.IsZoomed(h);
        parked=Win.ShowWindowAsync(h,7); if(parked)Queue(1);
    }
    public void Restore() {
        if(parked && Valid && (Win.IsIconic(h) || Pending==1) && Win.ShowWindowAsync(h,zoom?3:4))Queue(-1);
        parked=false;
    }
}

class Desk {
    public List<Item> items=new List<Item>();
    public Item active;
    public int mode;
    int serial;
    readonly uint self=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    public HashSet<IntPtr> testOnly;
    public Func<IntPtr,bool> owns = h=>true;
    public void Scan() {
        var seen=new HashSet<IntPtr>();
        Win.EnumWindows(delegate(IntPtr h,IntPtr unused) {
            uint pid=Win.Pid(h);
            if(testOnly!=null ? !testOnly.Contains(h) : pid==self)return true;
            if(!Win.IsWindowVisible(h) || Win.GetWindow(h,4)!=IntPtr.Zero ||
                (Win.GetWindowLong(h,-20)&(testOnly==null?0x08000088:0x08000008))!=0 || (Win.GetWindowLong(h,-16)&0x20000)==0)return true;
            int cloak;
            if(Win.DwmGetWindowAttribute(h,14,out cloak,4)==0 && cloak!=0)return true;
            // Iconic windows have no useful screen coordinates. Retain their original owner.
            if(!Win.IsIconic(h) && !owns(h))return true;
            var cls=new StringBuilder(128);
            Win.GetClassName(h,cls,128);
            if(new[]{"Progman","WorkerW","Shell_TrayWnd","Windows.UI.Core.CoreWindow"}.Contains(cls.ToString()))return true;
            var name=Win.Caption(h);
            if(name.Length==0)return true;
            var i=items.Find(w=>w.h==h && w.pid==pid);
            if(i==null) {
                if(Win.IsIconic(h))return true;
                i=new Item{h=h,pid=pid,group=++serial};
                items.Add(i);
            }
            if(i.parked && !Win.IsIconic(h) && i.Pending==0)i.parked=false;
            i.name=name;
            seen.Add(h);
            return true;
        },IntPtr.Zero);
        foreach(var i in items.ToArray()) {
            if(!seen.Contains(i.h) || !i.Valid || (!i.parked && Win.IsIconic(i.h) && i.Pending==0)) {
                i.Restore(); items.Remove(i);
            }
        }
        if(!items.Contains(active))active=null;
    }
    public bool Together(Item a,Item b) {
        return a!=null && b!=null && (mode==2?a.pid==b.pid:mode==1?a==b:a.group==b.group);
    }
    public void Select(Item next,bool focus) {
        if(next==null || !next.Valid || !items.Contains(next))return;
        active=next;
        items.Remove(next); items.Insert(0,next);
        foreach(var w in items.Where(w=>Together(w,next)))w.Restore();
        if(focus)Win.SetForegroundWindow(next.h);
        foreach(var w in items.Where(w=>!Together(w,next)))w.Park();
    }
    public void Release() {
        foreach(var w in items.AsEnumerable().Reverse())w.Restore();
        items.Clear(); active=null;
    }
    public void Split(Item i) { i.group=++serial; }
}
