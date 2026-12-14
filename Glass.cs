using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Shelf {
    internal bool wantsGlass=true,glass;
    static readonly string glassFile=Path.Combine(Path.GetDirectoryName(themeFile),"glass.txt");
    [StructLayout(LayoutKind.Sequential)] struct AccentPolicy {public int state,flags;public uint color;public int animation;}
    [StructLayout(LayoutKind.Sequential)] struct CompositionData {public int attribute;public IntPtr data;public IntPtr size;}
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr hwnd,ref CompositionData value);
    static bool LoadGlass(){
        try{return !File.Exists(glassFile) || File.ReadAllText(glassFile).Trim()!="0";}
        catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}
    }
    internal void ChangeGlass(bool enabled){
        wantsGlass=enabled;
        RefreshGlass();foreach(var child in peers)child.RefreshGlass();
        if(testing)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(glassFile));
            File.WriteAllText(glassFile,enabled?"1":"0");
        }catch(IOException){SaveWarning();}catch(UnauthorizedAccessException){SaveWarning();}
    }


    internal static bool TransparencyEnabled(){
        try{return (int)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1)!=0;}
        catch(Exception){return false;}
    }
    void RefreshGlass(){
        if(!IsHandleCreated || IsDisposed)return;
        bool use=owner.wantsGlass && !SystemInformation.HighContrast;
        bool native=use && TransparencyEnabled();
        var accent=new AccentPolicy{state=native?4:0,flags=0,color=native?0x01000000u:0u};
        int n=Marshal.SizeOf(accent);
        var data=new CompositionData{attribute=19,size=(IntPtr)n,data=Marshal.AllocHGlobal(n)};
        try{
            Marshal.StructureToPtr(accent,data.data,false);
            glass=SetWindowCompositionAttribute(Handle,ref data) && native;
        }catch(EntryPointNotFoundException){glass=false;}
        finally{Marshal.FreeHGlobal(data.data);}
        Invalidate();
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        if(!glass){base.OnPaintBackground(e);return;}
        e.Graphics.Clear(Color.Transparent);
        using(var tint=new SolidBrush(Color.FromArgb(daylight?151:162,BackColor)))e.Graphics.FillRectangle(tint,ClientRectangle);
    }
    void GlassText(Graphics g,string str,Rectangle bounds, Color ink,bool center){
        using(var f=new StringFormat(StringFormatFlags.NoWrap)){
            f.LineAlignment=StringAlignment.Center;
            f.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            f.Trimming=StringTrimming.EllipsisCharacter;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var b=new SolidBrush(ink))g.DrawString(str,Font,b,bounds,f);
        }
    }
    void LabelText(Graphics g,string str,Rectangle bounds,Color ink,TextFormatFlags flags){
        if(glass)GlassText(g,str,bounds,ink,(flags&TextFormatFlags.HorizontalCenter)!=0);
        else TextRenderer.DrawText(g,str,Font,bounds,ink,flags);
    }
}
