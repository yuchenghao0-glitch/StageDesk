using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("StageDesk")]
[assembly: AssemblyProduct("StageDesk")]
[assembly: AssemblyDescription("Window groups and per-display switching for Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class AppIcons {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern uint ExtractIconEx(string file,int index,out IntPtr large,out IntPtr small,uint count);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    public static readonly Icon Large,Small;
    public static readonly bool Embedded;
    static AppIcons(){
        IntPtr large,small;
        ExtractIconEx(Application.ExecutablePath,0,out large,out small,1);
        try{
            Embedded=large!=IntPtr.Zero && small!=IntPtr.Zero;
            Large=Embedded?(Icon)Icon.FromHandle(large).Clone():SystemIcons.Application;
            Small=Embedded?(Icon)Icon.FromHandle(small).Clone():Large;
        }finally{
            if(large!=IntPtr.Zero)DestroyIcon(large);
            if(small!=IntPtr.Zero && small!=large)DestroyIcon(small);
        }
    }
}
