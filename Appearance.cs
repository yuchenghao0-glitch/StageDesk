using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Shelf {
    internal int theme;
    internal bool daylight;
    bool testing;
    long nextThemeCheck;
    static readonly string themeFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StageDesk","appearance.txt");
    static int LoadTheme(){
        try{
            int value;
            if(File.Exists(themeFile) && int.TryParse(File.ReadAllText(themeFile),out value) && value>=0 && value<=2)return value;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return 0;
    }
    static bool SystemLight(){
        try{
            return (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)!=0;
        }catch(Exception){return SystemColors.Window.GetBrightness()>0.5;}
    }
    void InitAppearance(bool test){
        testing=test;
        if(owner==this){theme=test?0:LoadTheme();wantsGlass=test||LoadGlass();}
        PaintTheme(owner.theme==0?SystemLight():owner.theme==1);
    }
    internal void ChangeTheme(int value){
        theme=value;
        bool light=value==0?SystemLight():value==1;
        PaintTheme(light);
        foreach(var child in peers)child.PaintTheme(light);
        if(testing)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(themeFile));
            File.WriteAllText(themeFile,value.ToString());
        }catch(IOException){SaveWarning();}catch(UnauthorizedAccessException){SaveWarning();}
    }
    void SaveWarning(){tray.ShowBalloonTip(3000,"StageDesk","无法保存外观设置，本次运行仍然有效。",ToolTipIcon.Warning);}
    void FollowSystem(){
        if(theme!=0 || clock.ElapsedMilliseconds<nextThemeCheck)return;
        nextThemeCheck=clock.ElapsedMilliseconds+2000;
        bool light=SystemLight();
        if(light==daylight)return;
        PaintTheme(light);foreach(var child in peers)child.PaintTheme(light);
    }
    Color Accent {get{return daylight?Color.FromArgb(0,86,154):Color.FromArgb(152,216,255);}}
    void PaintTheme(bool light){
        daylight=light;
        BackColor=light?Color.FromArgb(234,240,247):Color.FromArgb(28,33,44);
        ForeColor=light?Color.FromArgb(23,37,56):Color.FromArgb(247,250,255);
        hint.BackColor=BackColor;hint.ForeColor=ForeColor; RefreshGlass();
        Invalidate();
    }
    ToolStripMenuItem AppearanceMenu(){
        var group=new ToolStripMenuItem("外观（所有屏幕）");
        string[] names={"跟随 Windows","白天模式","夜间模式"};
        for(int k=0;k<names.Length;k++){
            int choice=k;
            group.DropDownItems.Add(Option(names[k],owner.theme==k,()=>owner.ChangeTheme(choice)));
        }
        group.DropDownItems.Add(new ToolStripSeparator());
        group.DropDownItems.Add(Option("侧栏毛玻璃",owner.wantsGlass,()=>owner.ChangeGlass(!owner.wantsGlass)));
        return group;
    }
    sealed class Palette : ProfessionalColorTable {
        readonly Color bg,selection,edge;
        public Palette(bool light){
            UseSystemColors=false;
            bg=light?Color.FromArgb(248,250,253):Color.FromArgb(34,39,50);
            selection=light?Color.FromArgb(218,235,255):Color.FromArgb(55,76,102);
            edge=light?Color.FromArgb(198,210,223):Color.FromArgb(74,84,100);
        }
        public override Color ToolStripDropDownBackground{get{return bg;}}
        public override Color MenuBorder{get{return edge;}}
        public override Color ImageMarginGradientBegin{get{return bg;}}
        public override Color ImageMarginGradientMiddle{get{return bg;}}
        public override Color ImageMarginGradientEnd{get{return bg;}}
        public override Color MenuItemSelected{get{return selection;}}
        public override Color MenuItemBorder{get{return selection;}}
        public override Color MenuItemSelectedGradientBegin{get{return selection;}}
        public override Color MenuItemSelectedGradientEnd{get{return selection;}}
        public override Color SeparatorDark{get{return edge;}}
        public override Color SeparatorLight{get{return bg;}}
        public override Color CheckBackground{get{return selection;}}
        public override Color CheckSelectedBackground{get{return selection;}}
    }
    sealed class MenuPainter : ToolStripProfessionalRenderer {
        readonly Color ink;
        public MenuPainter(bool light,Color text):base(new Palette(light)){ink=text;RoundedEdges=false;}
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){e.ArrowColor=ink;base.OnRenderArrow(e);}
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){
            var box=e.ImageRectangle;
            int x=box.Left+box.Width/2,y=box.Top+box.Height/2;
            using(var pen=new Pen(ink,2))e.Graphics.DrawLines(pen,new[]{new Point(x-5,y),new Point(x-1,y+4),new Point(x+6,y-4)});
        }
    }
    void StyleMenu(ToolStripDropDown list,ToolStripRenderer renderer){
        list.Renderer=renderer;list.ForeColor=ForeColor;
        foreach(ToolStripItem item in list.Items){
            item.ForeColor=ForeColor;
            var sub=item as ToolStripMenuItem;
            if(sub!=null && sub.HasDropDownItems)StyleMenu(sub.DropDown,renderer);
        }
    }
}
