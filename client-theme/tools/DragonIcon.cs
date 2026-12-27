using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
class DragonIcon {
    static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static void Face(DrawingContext c,Brush b,string g){c.DrawGeometry(b,null,Geometry.Parse(g));}
    [STAThread] static void Main(){Create(false,false);Create(true,false);Create(true,true);}
    static void Create(bool tray,bool black){
        int[] sizes={16,20,24,32,40,48,64,128,256};
        var frames=new List<byte[]>();
        foreach(var size in sizes){
            var v=new DrawingVisual();
            using(var c=v.RenderOpen()){
                c.PushTransform(new ScaleTransform(size/256.0,size/256.0));
                var ground=new LinearGradientBrush(new GradientStopCollection{
                    new GradientStop(Color.FromRgb(129,116,232),0),
                    new GradientStop(Color.FromRgb(78,58,164),.38),
                    new GradientStop(Color.FromRgb(29,23,86),.78),
                    new GradientStop(Color.FromRgb(15,19,59),1)},new Point(.17,0),new Point(.85,1));
                if(tray){
                    Face(c,black?B("#33304D"):Brushes.White,"F0 M8,52 Q66,90 101,84 Q67,56 61,17 Q105,85 167,70 L247,52 Q198,92 176,91 Q115,76 63,115 Z M12,135 Q115,68 244,108 Q192,116 143,171 Q77,202 12,135 Z M119,98 A40,40 0 1 0 120,178 A40,40 0 1 0 119,98 Z M119,103 L135,138 119,172 103,138 Z M52,180 Q112,209 165,170 L222,132 Q185,211 87,235 L104,208 Z");
                if(size>=24)Face(c,black?B("#814A11"):B("#FFDA91"),"M200 163Q203 181 221 184Q203 187 200 205Q197 187 179 184Q197 181 200 163Z");
                }else{
                c.DrawRoundedRectangle(ground,new Pen(B("#9587FC"),2),new Rect(5,5,246,246),62,62);
                if(size>=32){
                    c.PushTransform(new RotateTransform(-34,128,128));
                    c.DrawEllipse(null,new Pen(B("#8272E8FF"),2),new Point(128,128),135,64);
                    c.DrawEllipse(B("#FFE2AC"),null,new Point(236,89),5,5);
                    c.Pop();
                }
                Face(c,B("#3F897AFF"),"M6,174 L110,18 248,67 162,86 Z");
                Face(c,B("#507E71DE"),"M34,236 L179,150 249,107 186,233 Z");
                var wing=new LinearGradientBrush(Color.FromRgb(246,242,255),Color.FromRgb(185,175,255),85);
                Face(c,wing,"M23,56 Q57,86 98,85 Q63,59 62,32 Q91,71 140,75 Q190,80 232,62 Q206,87 186,95 Q132,80 83,115 Q49,106 23,56 Z");
                Face(c,Brushes.White,"M36,126 Q133,67 226,104 Q170,116 150,134 Q102,182 36,126 Z");
                Face(c,B("#EAE8FF"),"M38,139 Q94,192 148,150 Q180,124 219,119 Q185,134 162,164 Q142,191 96,207 L109,184 Q66,178 38,139 Z");
                c.DrawEllipse(B("#241E64"),null,new Point(116,125),31,34);
                Face(c,new LinearGradientBrush(Color.FromRgb(255,231,163),Color.FromRgb(179,164,255),80),"M116,96 Q120,118 139,124 Q121,130 116,154 Q111,130 93,124 Q112,118 116,96 Z");
                c.DrawEllipse(Brushes.White,null,new Point(129,109),7,7);
                if(size>=32)Face(c,B("#FFEAC8"),"M194,154 L199,173 217,179 199,184 194,205 188,184 170,179 188,173 Z");
                }
                c.Pop();
            }
            var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(v);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=new MemoryStream()){enc.Save(stream);frames.Add(stream.ToArray());}
        }
        File.WriteAllBytes(tray?"client-theme/bin/tray.png":"client-theme/bin/DragonIcon.png",frames[8]);
        using(var f=new BinaryWriter(File.Create(black?"client-theme/source/TrayDark.ico":tray?"client-theme/source/Tray.ico":"client-theme/source/Dragon.ico"))){
            f.Write((ushort)0);f.Write((ushort)1);f.Write((ushort)sizes.Length);int pos=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((ushort)0);f.Write((ushort)1);f.Write((ushort)32);
                f.Write(frames[i].Length);f.Write(pos);pos+=frames[i].Length;
            }
            foreach(var frame in frames)f.Write(frame);
        }
    }
}
