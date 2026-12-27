using System;
using System.Windows;
using System.Windows.Media;

static partial class CrownArt
{
    // Keep the original trails for each setting. Only the four seasonal
    // pigments have new centrepieces, drawn once into the layer cache.
    sealed partial class Engraving
    {
        bool Seasonal {get{return hue=="petal"||hue=="lagoon"||hue=="ember"||hue=="frost";}}

        void SeasonSeal(string style){
            bool simple=style=="line";
            Halo(0,0,30,15,p.Body,simple?(byte)79:(byte)142);
            Halo(0,0,17,14,p.Light,simple?(byte)72:(byte)123);
            if(style=="lunar"){
                dc.DrawEllipse(null,new Pen(Fill(p.Body,155),.78),new Point(),14.65,14.65);
                dc.DrawEllipse(Ramp(true,Stop(p.Ink,0),Stop(p.Shadow,1)),new Pen(metal,.93),new Point(),12.55,12.55);
                dc.PushTransform(new RotateTransform(-17));
                dc.DrawEllipse(null,new Pen(Fill(p.Gold,177),.8),new Point(),21,5.8);
                dc.Pop();
            }
            double size=simple?.78:style=="lunar"?.81:1;
            dc.PushTransform(new ScaleTransform(size,size));
            switch(hue){
                case "petal": Blossom();break;
                case "lagoon": Rain();break;
                case "ember": Maple();break;
                case "frost": Crystal();break;
            }
            dc.Pop();
        }

        void Blossom(){
            // Five notched petals with a champagne-coloured centre.
            var petal=Geometry.Parse("M0,-1 C-6.8,-4.9 -7,-12.2 -1.72,-14.1 L0,-12 1.72,-14.1 C7,-12 6.8,-4.7 0,-1Z");
            var fold=Geometry.Parse("M0,-2 Q-5.7,-7 -3.1,-11.6 Q-4,-7.3 0,-2Z");
            var edge=new Pen(Fill(p.Shadow,229),.94);
            var pink=Ramp(true,Stop(p.Pearl,0),Stop(p.Light,.22),Stop(p.Body,.74),Stop(p.Shadow,1));
            for(int i=0;i<5;i++){
                dc.PushTransform(new RotateTransform(i*72+9));
                dc.DrawGeometry(pink,edge,petal);
                dc.DrawGeometry(Fill(p.Pearl,218),null,fold);
                dc.DrawLine(new Pen(Fill(p.Ink,126),.77),new Point(0,-2),new Point(1,-6));
                dc.DrawEllipse(Fill(p.Gold),null,new Point(1,-6),.92,.92);
                dc.Pop();
            }
            dc.DrawEllipse(Fill(p.Ink,195),new Pen(metal,.98),new Point(),3.3,3.3);
            Flare(0,0,3.3,p.Pearl);
        }

        void Rain(){
            var water=Ramp(true,Stop(p.Light,0),Stop(p.Body,.37),Stop(p.Shadow,.73),Stop(p.Gold,1));
            dc.DrawEllipse(null,new Pen(Fill(p.Body,192),.95),new Point(0,8.6),19,4.7);
            dc.DrawEllipse(null,new Pen(metal,.88),new Point(0,8.6),13,3.35);
            Path("M0,-14 C-2,-8 -9,-4 -9,2.3 A9,9 0 1 0 9,2.3 C9,-4 2,-8 0,-14Z",water,metal,1.12);
            Path("M.8,-9.5 C-1,-5 -8,-1 -6.4,3.9 Q-7,-1 .8,-9.5Z",Fill(p.Pearl));
            Path("M-5,6 Q2,7 7,1.7 Q5,11 -5,6",Fill(p.Gold,184));
            Flare(2.8,.8,3.45,p.Pearl);
            dc.DrawEllipse(Fill(p.Pearl),null,new Point(-3.6,-1.5),1.65,1.65);
        }

        void Maple(){
            dc.PushTransform(new RotateTransform(13));
            var right=Geometry.Parse("M0,-14.3 L3.2,-6 5.1,-7.9 4.25,-2.8 11.8,-8.9 10.1,-3.5 13.95,-3.9 9.3,1.8 14.5,3.7 5.1,6.75 7.6,10.2 0,8.1Z");
            for(int sign=-1;sign<=1;sign+=2){
                dc.PushTransform(new ScaleTransform(sign,1));
                var autumn=Ramp(true,Stop(p.Gold,0),Stop(sign>0?p.Light:p.Body,.38),Stop(sign>0?p.Body:p.Shadow,.83),Stop(p.Shadow,1));
                dc.DrawGeometry(autumn,new Pen(Fill(p.Shadow,225),.92){LineJoin=PenLineJoin.Round},right);
                Path("M0,6 L9,-5 M0,6 L10,3",null,Fill(p.Gold,222),.77);
                dc.Pop();
            }
            Path("M0,-10 L0,6 Q.1,11 3,13.6",null,metal,1.26);
            dc.Pop();
        }

        void Crystal(){
            var crystal=Geometry.Parse("M0,-14 L1.75,-10 0,-4 -1.75,-10Z");
            var arm=Geometry.Parse("M0,-14 V-3 M-3.7,-11.9 L0,-8.1 3.7,-11.9 M-3,-8 L0,-5.1 3,-8");
            var shadow=new Pen(Fill(p.Ink,188),2.38){LineJoin=PenLineJoin.Round};
            var highlight=new Pen(Fill(p.Gold),1.1){LineJoin=PenLineJoin.Round};
            for(int i=0;i<6;i++){
                dc.PushTransform(new RotateTransform(i*60));
                dc.DrawGeometry(null,shadow,arm);
                dc.DrawGeometry(opal,null,crystal);
                dc.DrawGeometry(null,highlight,arm);
                dc.DrawEllipse(Fill(p.Pearl),null,new Point(0,-14),1.22,1.22);
                dc.Pop();
            }
            Path("M0,-5 L4.3,-2.5 4.3,2.5 0,5 -4.3,2.5 -4.3,-2.5Z",Fill(p.Shadow),metal,1.1);
            Flare(0,0,4,p.Pearl);
        }

        void SeasonTrail(double edge,string style,int side){
            // Only use the spare ends beyond the original wing and moon
            // details. At caption-button widths the middle stamp is enough.
            if(edge<123)return;
            double anchor;
            if(style=="aurora"){
                double length=Math.Min(188,edge*.60);
                anchor=length+(edge-length)*.55;
            }else if(style=="lunar"){
                double orbit=Math.Min(130,edge*.59);
                anchor=orbit+(edge-orbit)*.77;
            }else anchor=Math.Min(edge*.82,150);
            double x=anchor+(side>0?3:-5);
            if(hue=="lagoon"){
                var mist=Ramp(false,Stop(p.Gold,0,0),Stop(p.Gold,.5,185),Stop(p.Gold,1,0));
                double reach=Math.Min(31,edge-x-3);
                dc.DrawEllipse(null,new Pen(mist,.9),new Point(x,3),reach,3.3);
                dc.DrawEllipse(null,new Pen(mist,.61),new Point(x,3),reach*.66,1.7);
                dc.PushTransform(new TranslateTransform(x,-3.8));
                Path("M0,-5 Q-.6,-3 -3,0 A3.3,3.3 0 1 0 3,0 Q.6,-3 0,-5Z",opal,metal,.75);
                dc.Pop();
            }else if(hue=="frost"){
                dc.PushTransform(new TranslateTransform(x,-.4));
                Path("M0,-7.6 L4.2,0 0,7.6 -4.2,0Z",opal,metal,.91);
                Flare(0,0,3.5,p.Pearl);
                dc.Pop();
                if(edge>185){
                    Flare(x+13,-3,2.15,p.Light);
                    Flare(x-11,4,1.9,p.Gold);
                }
            }else{
                dc.PushTransform(new TranslateTransform(x,side*2.5));
                dc.PushTransform(new RotateTransform(side*21-4));
                if(hue=="petal"){
                    Path("M-9,1 Q-2,-7 5,-3 L3,-1 6,-.5 Q3,5 -9,1Z",opal,Fill(p.Light,215),.88);
                    Path("M-1,-6 Q6,-10 11,-7 L9,-6 11,-5 Q7,-3 -1,-6Z",Fill(p.Gold,202));
                }else{
                    Path("M-11,1 C-3,-6 5,-3 10,-5 Q4,6 -11,1Z",opal,metal,.86);
                    Path("M-13,2 L5,-2",null,Fill(p.Gold),.86);
                    Path("M-4,4 Q4,3 8,7 Q1,9 -4,4Z",Fill(p.Gold,210));
                }
                dc.Pop();dc.Pop();
            }
        }
    }
}
