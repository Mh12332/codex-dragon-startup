using System;
using System.Windows;
using System.Windows.Media;

// Match the 330 × 540 drawings in workspace-motifs.js. Each drawing lives in
// the frozen plate cache, shared by the sidebar, preview and settings rail.
static partial class StudioMotifs
{
    internal static bool IsJourney(string key){
        return key=="voyage" || key=="radio" || key=="luna" || key=="soda" || key=="koi" || key=="kite" || key=="paper" || key=="duet";
    }

    static Brush Wash(Brush brush,double opacity){
        Brush copy=brush.Clone();
        copy.Opacity=opacity;
        return copy;
    }

    static void DrawJourney(DrawingContext d,string key,Brush ink,Brush metal,Pen line,Pen dot){
        var soft=new Pen(Wash(ink,.67),1.35);
        var bright=new Pen(metal,1.8){LineJoin=PenLineJoin.Round};
        Action<double,double,double> spark=(x,y,r)=>Mark(d,"classic",new Point(x,y),r,metal,ink);
        if(key=="voyage"){
            d.DrawGeometry(null,soft,Geometry.Parse(
                "M-16 215Q34 187 65 207L126 208L201 199L269 209 M167 232H291M187 241H260M4 243H24"+
                " M136 170H219M139 177H204M147 184H183M-30 120Q62 74 122 95T280 83M-10 132Q39 100 97 106"));
            d.DrawGeometry(null,line,Geometry.Parse("M111 188A66 66 0 1 1 203 218"));
            d.DrawGeometry(null,dot,Geometry.Parse("M106 170A75 75 0 1 1 226 208"));
            d.DrawGeometry(Wash(ink,.55),line,Geometry.Parse("M23 279Q100 292 193 269L165 295Q108 308 48 299Z"));
            d.DrawGeometry(Wash(ink,.35),line,Geometry.Parse(
                "M36 266Q75 247 107 155V273Q73 260 36 266Z M116 174Q162 219 179 257Q150 250 116 273Z"));
            d.DrawGeometry(metal,null,Geometry.Parse("M110 134L74 145L110 151Z"));
            d.DrawGeometry(null,line,Geometry.Parse("M112 133V282 M191 270L113 161 M52 291Q98 300 172 284 M49 260Q79 239 102 188"));
            d.DrawGeometry(Wash(metal,.48),null,Geometry.Parse(
                "M79 260H107V209Q102 238 79 260M116 174V194Q151 217 179 257Q161 215 116 174"));
            var swell=Geometry.Parse("M-20 1Q43 -18 115 0T272 -4Q196 20 110 3T-20 1Z");
            Action<double,double,double,double,double> wave=(x,y,s,angle,opacity)=>{
                d.PushTransform(new MatrixTransform(s,0,0,s,x,y));
                d.PushTransform(new RotateTransform(angle));
                d.DrawGeometry(Wash(ink,opacity),null,swell);
                d.Pop();d.Pop();
            };
            wave(0,306,1,-2,.88);wave(-30,319,.8,2,.56);wave(73,336,.8,-2,.63);
            wave(-16,379,1,1,.42);wave(62,417,.63,-4,.48);
            d.DrawGeometry(null,line,Geometry.Parse("M56 348H108M25 354H76M177 390H214M167 397H191"));
            var gull=Geometry.Parse("M-25 -6Q-9 -8 0 1Q8 -8 22 -7Q7 -4 0 6Q-7 -3 -25 -6Z");
            Action<double,double,double,double> bird=(x,y,s,angle)=>{
                d.PushTransform(new MatrixTransform(s,0,0,s,x,y));
                d.PushTransform(new RotateTransform(angle));
                d.DrawGeometry(ink,null,gull);
                d.Pop();d.Pop();
            };
            bird(62,119,.84,-12);bird(29,160,.52,14);bird(193,120,.65,-16);
            spark(42,222,6);spark(207,278,8);spark(115,394,9);spark(57,425,5);
        }else if(key=="radio"){
            d.PushTransform(new TranslateTransform(111,235));
            d.DrawEllipse(null,soft,new Point(),134,134);
            d.DrawEllipse(null,dot,new Point(),125,125);
            for(int i=0;i<24;i++){
                d.PushTransform(new RotateTransform(15*i));
                d.DrawLine(i%3==0?line:soft,new Point(0,i%3==0?-111:-115),new Point(0,-123));
                d.Pop();
            }
            d.PushTransform(new RotateTransform(-13));
            d.DrawGeometry(Wash(ink,.4),line,Geometry.Parse(
                "M-82 -10V-21A82 82 0 0 1 82 -21V-10L74 -11V-21A74 74 0 0 0 -74 -21V-11Z"));
            d.DrawGeometry(Wash(ink,.72),line,Geometry.Parse("M-56 -75Q0 -118 56 -75L53 -66Q0 -104 -53 -66Z"));
            d.DrawGeometry(null,soft,Geometry.Parse("M-90 -19Q-93 -6 -87 18M90 -19Q93 -6 87 18M-38 -90Q-6 -106 24 -95"));
            // Mirror the same cup about the centre of the headband.
            var cup=Geometry.Parse("M-12 -21Q-42 -9 -38 12Q-35 32 -12 32Z");
            var mount=Geometry.Parse("M-28 -19V-47H-20V-24");
            var seam=Geometry.Parse("M-10 -30V34 M1 -23V24 M-34 -2H-22 M-33 5H-22 M-32 12H-22");
            foreach(int side in new[]{-1,1}){
                d.PushTransform(new MatrixTransform(-side,0,0,1,55*side,26));
                d.PushTransform(new RotateTransform(-12));
                d.DrawGeometry(Wash(ink,.4),line,cup);
                d.DrawRoundedRectangle(Wash(ink,.26),line,new Rect(-18,-34,25,72),11,11);
                d.DrawGeometry(null,soft,seam);
                d.DrawGeometry(Wash(metal,.4),line,mount);
                d.Pop();d.Pop();
            }
            d.DrawGeometry(null,line,Geometry.Parse("M65 60C69 121 -51 67 -31 141C-19 182 85 148 53 122C20 96 -7 185 128 218"));
            d.DrawGeometry(Wash(metal,.55),line,Geometry.Parse("M113 211L140 222L137 230L110 219ZM139 226L157 233"));
            d.Pop();d.Pop();
            d.DrawGeometry(null,bright,Geometry.Parse("M71 240H88L95 230L101 254L111 208L119 272L127 227L135 247L140 240H153"));
            d.DrawGeometry(null,line,Geometry.Parse(
                "M-18 410H49L54 403L60 419L67 396L73 426L80 400L85 415L91 410H129M193 410H279"+
                " M181 139Q222 164 224 207M193 133Q233 158 237 200"));
            d.DrawGeometry(null,dot,Geometry.Parse("M14 430H52M61 430H93M206 430H239M248 430H268M-6 79H87M96 79H148"));
            spark(184,86,7);spark(25,336,8);spark(244,284,9);spark(92,441,6);
        }else if(key=="luna"){
            d.DrawGeometry(null,dot,Geometry.Parse("M-34 408C204 485 323 217 146 126Q70 89 -17 140"));
            d.DrawGeometry(null,soft,Geometry.Parse("M-11 393C138 452 250 306 229 207M39 459C155 456 239 389 263 315"));
            d.PushTransform(new TranslateTransform(103,253));
            d.PushTransform(new RotateTransform(-22));
            d.DrawGeometry(null,line,Geometry.Parse("M-73 -25C-165 -20 -165 19 -73 27 M73 -25C165 -20 165 20 73 27"));
            d.DrawEllipse(Wash(ink,.16),line,new Point(),77,77);
            d.DrawGeometry(null,line,Geometry.Parse(
                "M-43 -64Q-16 -38 40 -65M-55 -53Q-1 -25 53 -55M-72 -27Q-15 9 71 -26M-74 -20Q-15 14 73 -17M-63 43Q0 67 63 43"));
            d.DrawGeometry(Wash(ink,.34),null,Geometry.Parse(
                "M-72 -27Q-15 9 71 -26L61 -46Q-12 -10 -62 -46ZM-63 43Q0 67 63 43Q0 99 -63 43Z"));
            d.DrawGeometry(Wash(metal,.48),line,Geometry.Parse("M-126 10Q0 50 126 10Q8 67 -126 10Z"));
            d.DrawGeometry(null,bright,Geometry.Parse("M-66 -42A78 78 0 0 1 25 -74"));
            d.Pop();d.Pop();
            d.DrawGeometry(null,line,Geometry.Parse("M200 181L178 202M214 173L205 182M230 103L245 88M181 408L196 393M200 418L209 409"));
            d.DrawGeometry(Wash(ink,.45),line,Geometry.Parse("M39 82A24 24 0 1 0 74 104A26 26 0 0 1 39 82Z"));
            d.DrawEllipse(Wash(ink,.45),line,new Point(246,317),10,10);
            d.DrawEllipse(metal,null,new Point(59,416),5,5);
            d.PushTransform(new MatrixTransform(.86,0,0,.86,218,145));
            d.PushTransform(new RotateTransform(35));
            d.DrawGeometry(Wash(ink,.6),line,Geometry.Parse("M-13 4L-28 18V32L-9 23M13 4L28 18V32L9 23"));
            d.DrawGeometry(Wash(ink,.34),line,Geometry.Parse("M0 -43Q-24 -18 -11 24H11Q24 -18 0 -43Z"));
            d.DrawGeometry(metal,line,Geometry.Parse("M-10 -28H10M-12 16H12M-6 29Q-7 36 0 48Q7 36 6 29Z"));
            d.DrawEllipse(metal,line,new Point(0,-9),6.5,6.5);
            d.Pop();d.Pop();
            spark(127,97,9);spark(145,378,11);spark(249,245,9);spark(69,361,7);spark(17,192,7);spark(213,441,6);
        }else if(key=="soda")DrawFloat(d,ink,metal,line,dot,soft,bright,spark);
        else if(key=="koi")DrawKoi(d,ink,metal,line,dot,soft,spark);
        else if(key=="kite")DrawKite(d,ink,metal,line,dot,soft,spark);
        else if(key=="paper")DrawGliders(d,ink,metal,line,dot,soft,spark);
    }

    // The cropped sidebar and the full-height studio rail use the same
    // 330 x 540 plate. Both faces sit within the inner 280 x 335 safe area.
    static void DrawDuet(DrawingContext d,CrownArt.Pigment p,bool day){
        Brush moon=new SolidColorBrush(day?p.Accent(true):p.Light);
        Brush sun=new SolidColorBrush(p.Sun(day));
        Brush metal=new SolidColorBrush(p.Foil(day));
        var cool=new Pen(moon,2);
        var warm=new Pen(sun,2.3);
        var rule=new Pen(metal,1.65);
        var dot=new Pen(moon,2){DashStyle=new DashStyle(new[]{1.1,4.35},0)};
        var left=new Point(76,235);
        var right=new Point(177,216);
        d.DrawGeometry(null,new Pen(Wash(moon,.7),1.6),Geometry.Parse(
            "M-24 357C89 406 238 375 279 231C298 165 291 112 265 55 M-17 388Q103 445 208 371"));
        d.DrawGeometry(null,dot,Geometry.Parse("M-42 169C92 22 250 94 246 222 M1 365C152 420 255 273 278 228"));
        d.DrawEllipse(null,cool,left,75,75);
        d.DrawEllipse(null,dot,left,83,83);
        d.DrawGeometry(moon,null,Geometry.Parse(
            "M86 171C-18 176 -10 305 88 299C34 270 35 206 86 171Z"));
        d.DrawGeometry(null,rule,Geometry.Parse(
            "M61 182Q-10 235 64 291 M5 184Q19 164 40 156 M27 309Q56 327 83 324"));
        Mark(d,"classic",new Point(78,232),26,metal,moon);
        Mark(d,"classic",new Point(96,198),7,moon,metal);
        Mark(d,"classic",new Point(97,265),5,moon,metal);
        d.DrawEllipse(Wash(sun,.33),warm,right,56,56);
        d.DrawEllipse(null,rule,right,51,51);
        d.DrawGeometry(null,new Pen(metal,3),Geometry.Parse("M135 214A42 42 0 0 1 175 174"));
        d.DrawEllipse(metal,null,new Point(189,176),3.4,3.4);
        for(int y=-3;y<=6;y++)for(int x=-6;x<=6;x++){
            double u=x*7+(y%2)*3.5,v=y*7,t=(u+v+6)/58;
            if(t<=0 || u*u+v*v>45*45)continue;
            double r=1+1.8*t;
            d.DrawEllipse(sun,null,new Point(right.X+u,right.Y+v),r,r);
        }
        for(int i=-12;i<=12;i++){
            double a=i*Math.PI/18,r=i%3==0?82:68;
            d.DrawLine(i%3==0?warm:rule,
                new Point(right.X+60*Math.Cos(a),right.Y+60*Math.Sin(a)),
                new Point(right.X+r*Math.Cos(a),right.Y+r*Math.Sin(a)));
        }
        d.DrawGeometry(null,rule,Geometry.Parse(
            "M-22 301Q-8 321 52 315 M68 313C154 303 269 255 313 195 M19 323C121 338 249 277 291 235"));
        d.DrawEllipse(metal,null,new Point(163,353),5,5);
        d.DrawEllipse(moon,null,new Point(49,116),3,3);
        Mark(d,"classic",new Point(112,122),11,moon,metal);
        Mark(d,"classic",new Point(83,367),17,metal,sun);
        Mark(d,"classic",new Point(272,269),9,moon,metal);
        Mark(d,"classic",new Point(221,414),11,sun,moon);
    }

    static void DrawFloat(DrawingContext d,Brush ink,Brush metal,Pen line,Pen dot,Pen soft,Pen bright,Action<double,double,double> spark){
        var center=new Point(110,393);
        d.DrawGeometry(null,soft,Geometry.Parse("M-16 430Q111 390 313 436M-12 441Q125 406 264 433"));
        d.DrawEllipse(null,soft,center,100,14);
        d.DrawEllipse(null,dot,center,83,10);
        d.DrawGeometry(Wash(ink,.45),line,Geometry.Parse("M146 234L167 125L209 98L214 106L176 131L155 238Z"));
        d.DrawGeometry(null,new Pen(ink,3),Geometry.Parse("M167 135L173 142M165 149L171 156M162 164L169 171M160 178L166 185"));
        d.DrawGeometry(Wash(ink,.13),line,Geometry.Parse(
            "M43 205Q110 190 177 205L159 316Q152 343 118 347L119 376Q120 383 149 389Q160 399 110 399"+
            "Q60 399 71 389Q100 383 101 376L102 347Q68 343 61 316Z"));
        d.DrawGeometry(Wash(ink,.29),line,Geometry.Parse("M49 229Q79 221 104 230T172 227L159 316Q153 343 109 346Q67 343 61 316Z"));
        d.DrawGeometry(null,bright,Geometry.Parse("M58 241L74 319Q77 327 88 330 M146 306L155 247 M109 361V380 M58 214Q111 223 159 215"));
        d.DrawGeometry(Wash(ink,.43),line,Geometry.Parse(
            "M62 205Q58 158 99 154Q147 147 156 204Q152 215 138 205Q128 215 117 208Q111 238 99 225L96 209Q86 217 80 207Q68 215 62 205Z"));
        d.DrawGeometry(null,line,Geometry.Parse("M73 186Q76 172 95 168 M88 253L104 242L118 263L99 274Z M115 281L139 288L130 308L108 299Z"));
        d.DrawEllipse(Wash(metal,.66),line,new Point(111,141),15,15);
        d.DrawGeometry(null,line,Geometry.Parse("M109 135Q103 112 126 92M46 204Q110 219 175 205"));
        var leaf=Geometry.Parse("M0 0Q-33 -17 -2 -52Q30 -24 0 0Z");
        var veins=Geometry.Parse("M0 0L-2 -46M-1 -14L-11 -23M-1 -21L9 -31M-1 -30L-8 -36");
        foreach(var s in new[]{1.17,.85}){
            d.PushTransform(new MatrixTransform(s,0,0,s,72,164));
            d.PushTransform(new RotateTransform(s>1?-44:4));
            d.DrawGeometry(Wash(ink,.38),line,leaf);
            d.DrawGeometry(null,line,veins);
            d.Pop();d.Pop();
        }
        var glint=Geometry.Parse("M-9 -4Q-8 -7 -4 -8");
        Action<double,double,double> bubble=(x,y,r)=>{
            d.PushTransform(new MatrixTransform(r,0,0,r,x,y));
            d.DrawEllipse(Wash(ink,.11),line,new Point(),14,14);
            d.DrawGeometry(null,bright,glint);d.Pop();
        };
        bubble(186,273,.92);bubble(212,219,.48);bubble(244,134,1.2);bubble(26,310,.64);
        bubble(42,97,.42);bubble(135,248,.47);bubble(86,289,.35);bubble(106,325,.29);
        spark(212,169,11);spark(24,252,9);spark(191,365,8);spark(169,81,6);
    }

    static void DrawKoi(DrawingContext d,Brush ink,Brush metal,Pen line,Pen dot,Pen soft,Action<double,double,double> spark){
        var sun=new Point(126,169);
        d.DrawEllipse(Wash(ink,.18),line,sun,94,94);
        d.DrawEllipse(null,new Pen(ink,1.4){DashStyle=new DashStyle(new[]{57.0,7,.8,6},0)},sun,105,105);
        d.DrawGeometry(null,soft,Geometry.Parse(
            "M48 117H204M40 129H189M35 142H177M32 156H156M-5 172H103M-10 182H76"+
            " M-6 354Q67 331 169 341T286 332M-6 365Q52 342 163 352M120 427Q194 393 288 414"));
        foreach(var q in new[]{new Point(169,337),new Point(29,416)}){
            double s=q.X>100?.9:.76;
            d.DrawEllipse(null,line,q,62*s,11*s);d.DrawEllipse(null,soft,q,86*s,16*s);d.DrawEllipse(null,dot,q,100*s,20*s);
        }
        d.DrawGeometry(Wash(ink,.31),line,Geometry.Parse("M78 323C74 258 123 268 162 232Q198 201 193 153Q187 130 171 140C123 168 47 213 69 325Z"));
        d.DrawGeometry(Wash(ink,.48),line,Geometry.Parse(
            "M118 177Q78 178 48 218Q75 203 69 246 M130 190Q114 139 80 145Q100 161 98 204 M155 240Q163 280 120 290Q132 269 126 250"));
        d.DrawGeometry(Wash(ink,.43),line,Geometry.Parse("M70 307Q76 333 37 343Q6 353 14 391Q32 365 64 366Q101 393 145 366Q106 364 93 333L77 306Z"));
        d.DrawGeometry(null,line,Geometry.Parse(
            "M69 329Q67 350 25 366M78 325Q84 360 121 369M74 333L66 359M151 246L136 274M110 186L97 159M79 209L65 212"+
            " M150 154Q137 212 189 195M135 164Q127 218 183 209M79 286Q71 197 169 144 M193 154Q231 177 240 150M185 140Q210 109 232 120"));
        var eye=new Point(168,157);
        d.DrawEllipse(metal,line,eye,5.4,5.4);d.DrawEllipse(ink,null,eye,2.2,2.2);
        var scales=Geometry.Parse("M0 0Q-8 13 7 14 M15 -3Q7 10 22 11 M30 -6Q22 7 37 8");
        Action<double,double,double> row=(x,y,s)=>{
            d.PushTransform(new MatrixTransform(s,0,0,s,x,y));
            d.PushTransform(new RotateTransform(49));
            d.DrawGeometry(null,line,scales);d.Pop();d.Pop();
        };
        row(134,184,1.02);row(124,195,1.09);row(114,210,1.16);row(101,224,1);row(96,241,.78);row(87,255,.62);
        spark(43,288,8);spark(222,265,9);spark(76,97,7);spark(191,422,10);
    }

    static void DrawKite(DrawingContext d,Brush ink,Brush metal,Pen line,Pen dot,Pen soft,Action<double,double,double> spark){
        d.DrawGeometry(null,soft,Geometry.Parse("M-19 262C23 347 208 282 264 178 M-31 287Q105 407 289 184 M-14 396Q97 431 256 321"));
        d.DrawGeometry(null,dot,Geometry.Parse("M-24 425Q101 450 248 349M184 114L247 80M246 109L276 88"));
        d.PushTransform(new TranslateTransform(125,192));
        d.PushTransform(new RotateTransform(17));
        d.DrawGeometry(Wash(ink,.28),line,Geometry.Parse(
            "M0 -89Q9 -75 18 -49Q59 -57 106 -37Q77 18 26 30L45 105Q15 84 0 60Q-15 84 -45 105L-26 30Q-77 18 -106 -37Q-59 -57 -18 -49Q-9 -75 0 -89Z"));
        d.DrawGeometry(Wash(ink,.52),line,Geometry.Parse(
            "M-99 -34Q-32 -27 -10 4Q-54 -21 -80 -12Z M99 -34Q32 -27 10 4Q54 -21 80 -12Z M-27 30L0 6L27 30L0 60Z"));
        d.DrawGeometry(null,line,Geometry.Parse("M-106 -37Q0 -53 106 -37M-106 -37L0 6L106 -37M0 -89V60M-21 -48Q-36 4 -22 37M21 -48Q36 4 22 37M-39 96L0 6L39 96"));
        d.DrawGeometry(metal,line,Geometry.Parse("M-13 -43Q0 -20 13 -43Q0 -6 -13 -43Z"));
        foreach(int x in new[]{-48,48}){
            d.DrawEllipse(null,line,new Point(x,-3),9,9);
            d.DrawEllipse(metal,null,new Point(x,-3),3,3);
        }
        d.Pop();d.Pop();
        d.DrawGeometry(null,new Pen(ink,2.1),Geometry.Parse("M51 279C114 329 179 253 190 355Q201 440 68 439 M137 305C170 349 27 359 51 407Q67 438 7 463"));
        var bow=Geometry.Parse("M-17 -10L0 0L-16 10Q-10 -1 -17 -10Z M18 -9L0 0L16 11Q11 3 18 -9Z");
        Action<double,double,double,double> knot=(x,y,s,angle)=>{
            d.PushTransform(new MatrixTransform(s,0,0,s,x,y));d.PushTransform(new RotateTransform(angle));
            d.DrawGeometry(Wash(ink,.5),line,bow);
            d.DrawEllipse(metal,null,new Point(),3.7,3.7);d.Pop();d.Pop();
        };
        knot(83,296,.78,23);knot(184,329,.8,-21);knot(180,397,1.04,37);knot(94,437,.72,75);knot(120,340,.85,26);knot(52,407,.72,-12);
        var cloud=Geometry.Parse("M-51 8Q-42 -7 -26 0Q-7 -40 19 -7Q36 -12 42 8H-51Z M-32 15H56");
        d.PushTransform(new MatrixTransform(.8,0,0,.8,56,84));d.DrawGeometry(null,line,cloud);d.Pop();
        d.PushTransform(new MatrixTransform(.61,0,0,.61,254,295));d.DrawGeometry(null,line,cloud);d.Pop();
        spark(134,81,9);spark(235,344,7);spark(28,344,9);
    }

    static void DrawGliders(DrawingContext d,Brush ink,Brush metal,Pen line,Pen dot,Pen soft,Action<double,double,double> spark){
        d.DrawGeometry(null,line,Geometry.Parse("M-19 228L51 191M238 124L291 88M242 142L277 118M31 289L55 270M15 291L39 272M20 209L45 196"));
        d.DrawGeometry(null,soft,Geometry.Parse("M-20 358C56 471 202 474 232 377C262 274 147 285 139 341C126 439 299 393 264 225"));
        d.DrawGeometry(null,new Pen(ink,2){DashStyle=new DashStyle(new[]{4.0,3.5},0)},Geometry.Parse("M66 260C-63 339 146 487 205 365C238 297 128 297 147 366C156 411 239 420 289 362"));
        d.DrawGeometry(null,dot,Geometry.Parse("M-11 149C21 185 49 100 71 95C96 90 59 157 37 108Q25 75 49 51"));
        d.DrawEllipse(null,line,new Point(254,230),15,15);
        d.DrawEllipse(Wash(ink,.74),line,new Point(254,230),7,7);
        var sheet=Geometry.Parse("M-112 -17L98 -93L51 58L-21 23L-62 60L-55 9Z");
        var fold=Geometry.Parse("M-55 9L98 -93L-35 17L-62 60Z");
        var wing=Geometry.Parse("M-35 17L51 58L98 -93Z");
        var tab=Geometry.Parse("M-62 60L-36 17L-21 23Z");
        var gleam=Geometry.Parse("M-83 -16L3 -47M43 39L59 -12");
        Action<double,double,double,double> glider=(x,y,s,angle)=>{
            d.PushTransform(new MatrixTransform(s,0,0,s,x,y));d.PushTransform(new RotateTransform(angle));
            d.DrawGeometry(Wash(ink,.15),line,sheet);
            d.DrawGeometry(Wash(ink,.54),line,fold);
            d.DrawGeometry(Wash(ink,.32),line,wing);
            d.DrawGeometry(Wash(metal,.61),line,tab);
            d.DrawGeometry(null,new Pen(metal,2),gleam);d.Pop();d.Pop();
        };
        glider(122,203,.95,3);glider(33,363,.3,-19);glider(131,92,.28,39);
        spark(84,135,9);spark(105,306,10);spark(243,314,7);spark(86,440,8);
    }
}
