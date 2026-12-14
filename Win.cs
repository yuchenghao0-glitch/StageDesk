using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;

internal static class Win {
    public delegate bool Visit(IntPtr h, IntPtr data);
    [DllImport("user32")] public static extern bool EnumWindows(Visit visit, IntPtr data);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h,int flag);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h,int flag);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32")] public static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder text,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h,StringBuilder text,int n);
    [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h,int mode);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h,out Box box);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h,int key,out int result,int n);
    [DllImport("dwmapi")] public static extern int DwmRegisterThumbnail(IntPtr host,IntPtr source,out IntPtr thumb);
    [DllImport("dwmapi")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Props p);
    [DllImport("dwmapi")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size size);
    [StructLayout(LayoutKind.Sequential)] public struct Box {
        public int left,top,right,bottom;
        public Box(Rectangle r) {left=r.Left; top=r.Top; right=r.Right; bottom=r.Bottom;}
        public Rectangle Rect {get{return Rectangle.FromLTRB(left,top,right,bottom);}}
    }
    [StructLayout(LayoutKind.Sequential)] public struct Props {
        public int flags;
        public Box dest,source;
        public byte opacity;
        public int visible,client;
    }
    public static uint Pid(IntPtr h) {uint pid; GetWindowThreadProcessId(h,out pid); return pid;}
    public static string Caption(IntPtr h) {var b=new StringBuilder(512); GetWindowText(h,b,b.Capacity);return b.ToString();}
}
