using System;
using System.Windows;
using System.Windows.Media;

static partial class CrownArt
{
    sealed partial class Engraving
    {
        // A single engraved pair at caption scale. Only the outside orbits
        // lengthen with the available space between the window controls.
        void Syzygy(){
            double scale=Math.Min(1,half/34);
            double edge=half/scale;
            dc.PushTransform(new ScaleTransform(scale,scale));
            if(edge>=42){
                dc.PushTransform(new ScaleTransform(-1,-1));
                OrbitTail(edge,true);
                dc.Pop();
                OrbitTail(edge,false);
            }
            var ink=Fill(p.Ink);
            var gold=Fill(p.Gold);
            var paper=Fill(p.Pearl);
            var keyline=new Pen(ink,1.25);
            // One fine orbit goes behind both bodies. The outer keyline
            // keeps the engraving visible against a light title bar.
            dc.PushTransform(new RotateTransform(-9));
            dc.DrawEllipse(null,new Pen(Fill(p.Ink,147),1.75),new Point(),32,6.6);
            dc.DrawEllipse(null,new Pen(Fill(p.Gold,229),.85),new Point(),32,6.6);
            dc.Pop();

            dc.PushTransform(new TranslateTransform(-11.4,0));
            dc.DrawEllipse(ink,keyline,new Point(),10.6,10.6);
            dc.DrawEllipse(null,new Pen(Fill(p.Light),1),new Point(),10.6,10.6);
            Path("M1.6,-9.5 C-12.6,-10 -13.2,9.1 .9,9.6 C-6.7,4.3 -6.1,-5.8 1.6,-9.5Z",paper);
            Path("M-8.9,-9.3 A12.8,12.8 0 0 0 5.4,11.6 M-5.6,-11.5 A12.8,12.8 0 0 1 2.7,-12.5",
                null,Fill(p.Shadow),1.1);
            dc.DrawEllipse(Fill(p.Light),null,new Point(-7.9,-10.1),1.3,1.3);
            Flare(2.2,-.5,5.8,p.Gold);
            dc.DrawEllipse(paper,null,new Point(5.8,-5.2),.9,.9);
            dc.DrawEllipse(Fill(p.Light),null,new Point(4.2,5.4),.74,.74);
            dc.Pop();

            dc.PushTransform(new TranslateTransform(11.4,0));
            var ray=new Pen(Fill(p.Brass),1);
            var tip=new Pen(gold,.85);
            for(int i=-6;i<=6;i++){
                double a=i*Math.PI/10,reach=i%2==0?14.6:12.95;
                var start=new Point(10.5*Math.Cos(a),10.5*Math.Sin(a));
                var stop=new Point(reach*Math.Cos(a),reach*Math.Sin(a));
                dc.DrawLine(ray,start,stop);
                dc.DrawLine(tip,new Point(start.X-.52*Math.Sin(a),start.Y+.52*Math.Cos(a)),stop);
            }
            dc.DrawEllipse(Fill(p.Body),keyline,new Point(),10.2,10.2);
            dc.DrawEllipse(null,new Pen(gold,.92),new Point(),9.6,9.6);
            // Screen dots are fixed inside the cached vector, never a timer
            // or a bitmap effect. Taper them towards the upper-left corner.
            var dots=Fill(p.Ink,184);
            for(int j=-2;j<=3;j++)for(int i=-3;i<=3;i++){
                double x=i*2.5+(j%2)*1.25,y=j*2.4;
                double t=(x+y*.85+1)/11;
                if(t<=0 || x*x+y*y>65)continue;
                double r=.29+.53*t;
                dc.DrawEllipse(dots,null,new Point(x,y),r,r);
            }
            Path("M-7.5,.3 A7.5,7.5 0 0 1 -.1,-7.5",null,paper,1.1);
            dc.DrawEllipse(paper,null,new Point(2.7,-7),.88,.88);
            dc.Pop();
            dc.DrawEllipse(gold,keyline,new Point(),1.91,1.91);
            dc.Pop();
        }

        void OrbitTail(double edge,bool cool){
            Color chroma=cool?(day?accent:p.Light):p.Sun(day);
            Color dark=cool?(day?p.Ink:Mix(p.Shadow,p.Light,.42)):day?foil:p.Body;
            Color gleam=cool?(day?p.Light:p.Pearl):day?p.Brass:foil;
            // The upper and lower edges share a vanishing point. Keep a
            // little space between the stronger ink and the menu buttons.
            var top=Ramp(false,Stop(dark,0),Stop(chroma,.32),Stop(dark,.65,187),Stop(chroma,1,0));
            var low=Ramp(false,Stop(gleam,0),Stop(dark,.3,185),Stop(gleam,.67,145),Stop(dark,1,0));
            Curve(top,1.12,21,-4.4,edge*.29,-18,edge*.58,11,edge,-1);
            Curve(low,1,22,6.8,edge*.32,13,edge*.6,-8,edge,1.4);
            if(edge<67)return;
            double length=Math.Min(edge*.78,176);
            // A pair of tapered, folded streamers, one lavender, one sunlit.
            dc.PushTransform(new ScaleTransform((length-26)/127,1,26,0));
            Path("M26,-2 Q52,-10 86,-3 T153,-6 Q132,3 103,2 L114,4 Q72,-4 58,-2 L65,0 Q41,-3 26,-2 Z",
                Fill(chroma,215));
            Path("M26,-2 Q52,-10 86,-3 T153,-6 Q128,-.3 106,-.9 Q55,-7 26,-2Z",Fill(gleam,222));
            Path("M43,2 Q77,-4 102,2 L91,2 Q69,0 43,2Z",Fill(dark,188));
            dc.Pop();
            double node=length*.64+10;
            dc.DrawEllipse(Fill(p.Ink),new Pen(Fill(gleam),.93),new Point(node,-1.4),3.45,3.45);
            Flare(node,-1.4,6.9,gleam);
            if(edge<115)return;
            var stipple=Fill(dark,210);
            for(int i=0;i<12;i++){
                double r=.94-i*.056,x=31+i*3.2,y=3.2+i*.32;
                dc.DrawEllipse(stipple,null,new Point(x,y),r,r);
                if(i<7)dc.DrawEllipse(Fill(chroma,203),null,new Point(x+1.6,y+2.44),r*.75,r*.75);
            }
            var star=length+(edge-length)*.3;
            Flare(star,1.1,5.3,dark);Flare(star,1.1,3.7,gleam);
            dc.DrawEllipse(Fill(chroma),null,new Point(star+8,1.9),1.5,1.5);
            if(edge>=192){
                var ruled=new Pen(Fill(dark,135),.93);
                for(int i=0;i<10;i++){
                    double x=node+13+i*4.2,y=4.8-i*.22;
                    dc.DrawLine(ruled,new Point(x,y),new Point(x+.55,y+(i%3==0?3.4:1.55)));
                }
                Curve(low,.74,node-16,-7,node+29,-12,edge*.72,9,edge*.96,5.5);
            }
        }
    }
}
