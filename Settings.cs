using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Shelf {
    readonly Timer menuWatch=new Timer{Interval=15};
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    IntPtr menuForeground;
    void InitSettings(){
        menu.AutoClose=true;
        menu.Opening+=(s,e)=>{BuildMenu(); e.Cancel=false;};
        menu.Opened+=(s,e)=>{
            menuForeground=Win.GetForegroundWindow();
            menuWatch.Start();
        };
        menu.Closed+=(s,e)=>menuWatch.Stop();
        menuWatch.Tick+=(s,e)=>{
            if(!menu.Visible){menuWatch.Stop();return;}
            var fg=Win.GetForegroundWindow();
            if(fg!=IntPtr.Zero && fg!=menuForeground && Win.Pid(fg)!=Win.Pid(Handle)){
                menu.Close(ToolStripDropDownCloseReason.AppFocusChange);return;
            }
            OutsidePress(Cursor.Position,Control.MouseButtons,(GetAsyncKeyState(27)&0x8000)!=0);
        };
    }
    internal void ShowSettings(Point screen){
        if(menu.Visible){menu.Close();return;}
        // The shelf is normally non-activating. Give the popup a foreground owner.
        Win.SetForegroundWindow(Handle);
        menu.Show(this,PointToClient(screen));
    }
    static bool ContainsMenu(ToolStripDropDown list,Point p){
        if(!list.Visible)return false;
        if(list.Bounds.Contains(p))return true;
        foreach(ToolStripItem entry in list.Items){
            var sub=entry as ToolStripMenuItem;
            if(sub!=null && sub.HasDropDownItems && ContainsMenu(sub.DropDown,p))return true;
        }
        return false;
    }
    internal void OutsidePress(Point p,MouseButtons buttons,bool escape){
        if(!menu.Visible)return;
        if(escape)menu.Close(ToolStripDropDownCloseReason.Keyboard);
        else if(buttons!=MouseButtons.None && !ContainsMenu(menu,p))
            menu.Close(ToolStripDropDownCloseReason.AppClicked);
    }
}
