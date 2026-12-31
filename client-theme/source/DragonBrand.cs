using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

static class DragonBrand
{
    static readonly int[] night={0xC4B9FF,0xCEAEFF,0x90CEFF,0xFFACD9,0xFFB4C8,0x81E4D2,0xFFC184,0xB8CBFF,0xFFE081};
    static readonly int[] day={0x5942BD,0x713AC2,0x135F9E,0xA72D72,0xA43258,0x09665E,0x9E4014,0x36488F,0x5D419B};
    internal static Color Accent(string hue,bool dark){
        int n=Array.IndexOf(CrownArt.Hues,CrownArt.Hue(hue));
        return Color.FromArgb(unchecked((int)0xff000000)|(dark?night:day)[n]);
    }
    internal static Color Blend(Color a,Color b,double amount){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*amount),(int)(a.G+(b.G-a.G)*amount),(int)(a.B+(b.B-a.B)*amount));
    }
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
    internal static bool LightTaskbar(){
        try {return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))==1;}
        catch(Exception){return false;}
    }
    // The icon generator embeds PNG frames. On .NET Framework DrawIcon can
    // interpret the compressed bytes as a DIB when drawing onto a Bitmap.
    // Decode the selected frame first, then composite the optional dot.
    static Bitmap Glyph(bool light,int size){
        using(var stream=typeof(DragonBrand).Assembly.GetManifestResourceStream(light?"dragon.dark.ico":"dragon.tray.ico"))
        using(var r=new BinaryReader(stream)){
            if(r.ReadUInt16()!=0 || r.ReadUInt16()!=1)throw new InvalidDataException("无效的托盘图标");
            int count=r.ReadUInt16(),best=int.MaxValue,bytes=0,offset=0;
            for(int i=0;i<count;i++){
                stream.Position=6+16*i;
                int width=r.ReadByte();if(width==0)width=256;
                int rank=width<size?256+size-width:width-size;
                if(rank>=best)continue;
                best=rank;stream.Position+=7;
                bytes=r.ReadInt32();offset=r.ReadInt32();
            }
            if(bytes<=0 || offset<0 || bytes>stream.Length-offset)throw new InvalidDataException("托盘图标不完整");
            stream.Position=offset;
            using(var png=new MemoryStream(r.ReadBytes(bytes)))
            using(var image=new Bitmap(png)){
                var copy=new Bitmap(size,size,PixelFormat.Format32bppArgb);
                using(var g=Graphics.FromImage(copy)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    // Explicit pixel bounds also avoid cropping 96 dpi art
                    // when the notification area is scaled to 125% or 150%.
                    g.InterpolationMode=image.Width==size?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(image,new Rectangle(0,0,size,size),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
                }
                return copy;
            }
        }
    }
    internal static Icon Status(bool light,int n,Color dot){
        using(var bitmap=Glyph(light,n)){
            if(!dot.IsEmpty)
            using(var g=Graphics.FromImage(bitmap)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var ink=new SolidBrush(dot)){
                    g.FillEllipse(light?Brushes.White:Brushes.MidnightBlue,n*.58f,n*.58f,n*.42f,n*.42f);
                    g.FillEllipse(ink,n*.64f,n*.64f,n*.30f,n*.30f);
                }
            }
            var handle=bitmap.GetHicon();
            try{using(var icon=Icon.FromHandle(handle))return (Icon)icon.Clone();}
            finally{DestroyIcon(handle);}
        }
    }
}

sealed partial class DragonContext
{
    int lastBadge=-1;
    long checkTrayStyle;
    int iconSize;
    bool lightTray,highContrast;
    Icon badge;
    void UpdateBadge(){
        var status=session.Status;
        int id=focusQuiet?1:!appearance.NeedsSession?0:
            status.Contains("失败")||status.Contains("不可用")||status.Contains("未识别")?2:
            status.Contains("已连接")||status.Contains("已挂载")?3:4;
        if(lastBadge<0||clock.ElapsedMilliseconds>=checkTrayStyle){
            checkTrayStyle=clock.ElapsedMilliseconds+10000;
            int size=Math.Max(16,System.Windows.Forms.SystemInformation.SmallIconSize.Width);
            bool light=DragonBrand.LightTaskbar(),contrast=System.Windows.Forms.SystemInformation.HighContrast;
            if(size!=iconSize||light!=lightTray||contrast!=highContrast)lastBadge=-1;
            iconSize=size;lightTray=light;highContrast=contrast;
        }
        string text=id==1?"专注中":id==2?"已回退":id==3?"已连接":id==4?"等待工作区":"外观中心";
        string tasks=appearance.TaskOverview?taskDesk.Summary:null;
        if(appearance.TaskOverview&&taskDesk.Waiting>0&&!focusQuiet)id=5;
        string hint="Codex Dragon  ·  "+(tasks??text)+(economy?"  ·  节能":"");
        if(tray.Text!=hint)tray.Text=hint;
        if(lastBadge==id)return;
        Icon next=null;
        try{
            next=DragonBrand.Status(lightTray,iconSize,highContrast||id==0?Color.Empty:
                id==1?Color.SkyBlue:id==2?Color.Coral:id==3?Color.MediumSpringGreen:id==5?Color.DarkOrange:Color.Gold);
            tray.Icon=next??trayIcon;
            var old=badge;badge=next;
            if(old!=null)old.Dispose();
            lastBadge=id;
        }catch(Exception){
            if(next!=null && tray.Icon!=next)next.Dispose();
            tray.Icon=trayIcon;
            lastBadge=id;
        }
    }
}
