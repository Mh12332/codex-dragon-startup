// 云笺书塔 · the sky archive. All measurements are in a 480 x 1440 viewport.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {PI,sin,cos,sqrt,floor,abs}=Math,T=PI*2;
let c,sky,archive,clouds;
const rand=n=>{const x=sin(39.211*n-9.17)*31922;return x-floor(x)};
function paint(d,fill,stroke,w=1){
  const p=typeof d==='string'?new Path2D(d):d;
  if(fill){c.fillStyle=fill;c.fill(p)}
  if(stroke){c.strokeStyle=stroke;c.lineWidth=w;c.stroke(p)}
}
function box(x,y,w,h,col){c.fillStyle=col;c.fillRect(x,y,w,h)}
function disc(x,y,w,h,col,s,l){const p=new Path2D();p.ellipse(x,y,w,h,0,0,T);paint(p,col,s,l)}
function stops(f,colors){colors.forEach((v,i)=>f.addColorStop(i/(colors.length-1),v));return f}
function grad(x,y,X,Y,...cols){return stops(c.createLinearGradient(x,y,X,Y),cols)}
function glow(x,y,r,...cols){disc(x,y,r,r,stops(c.createRadialGradient(x,y,0,x,y,r),cols))}
function layer(w,h,draw){
  const p=createCanvas(2*w,2*h),old=c;c=p.getContext('2d');c.scale(2,2);
  draw();c=old;return p
}
function line(x,y,u,v,col,w=1){c.beginPath();c.moveTo(x,y);c.lineTo(u,v);c.strokeStyle=col;c.lineWidth=w;c.stroke()}
function grain(w,h,n,op){
  c.save();c.globalAlpha=op;
  for(let j=0;j<n;j++)box(rand(j*2.1)*w,rand(j+121)*h,.2+rand(3*j)*2,.3+rand(j+281),j%2?'#fff6d9':'#61404e');
  c.restore()
}
function heavens(){
  box(0,0,480,1440,grad(0,0,0,1440,'#1162ac','#2c95d3','#7ebde2','#bfe1ed','#f7d9b7','#9579ac'));
  glow(93,234,510,'#ffe8a75a','#ffeca522','#fffad000');
  for(let i=0;i<6;i++){
    c.save();c.translate(145+80*sin(2*i),98+i*29);c.rotate(-.44+.027*i);c.scale(.72+.35*cos(i*2),.82+.43*sin(i));
    paint('M-244 0 Q-92 -26 14 -11 Q54 -23 80 -17 Q181 -22 315 -47 Q226 -15 68 -4 L142 -7 Q64 4 -79 6Z',
      grad(-215,0,277,0,'#fffff000','#fffefb36','#ffffdd0c'));c.restore()
  }
  for(let i=0;i<3;i++){
    c.save();c.translate(98,233);c.rotate(-.44);
    disc(0,0,254-i*16,97-i*5,null,i?'#fff7ae38':'#fff8ca77',i===0?1.5:.75);c.restore()
  }
  glow(93,230,136,'#fffcefc9','#fffac26b','#fff4cd00');
  disc(93,230,54,54,grad(93,178,93,287,'#ffffef','#fff0c4'));
  for(let i=0;i<2;i++)disc(93,230,62+5*i,62+5*i,null,'#fff6c6ac',1);
  glow(0,966,400,'#ffdb965e','#ffd29900');
  for(let j=0;j<5;j++){
    const y=841+16*j+7*sin(j*5);paint('M-30 '+y+' Q60 '+(y+117)+' 480 '+(y-80)+' L480 '+(y-78)+' Q65 '+(y+120)+' -30 '+(y+7)+'Z',
      grad(20,0,474,0,'#fffbea65','#fffcf228','#fffbee00'))
  }
  grain(480,1440,42000,.055);
}
// Cloud banks are independent painted strips, drifting at different depths.
function cloud(seed){
  return layer(780,390,()=>{
    let p=new Path2D();p.moveTo(0,380);
    const ridge=x=>163+37*sin(x/78+seed)+29*cos(x/36)+13*sin(x/14.1)+6*sin(x/5);
    for(let x=0;x<=780;x+=3)p.lineTo(x,ridge(x));
    p.lineTo(780,390);p.closePath();
    paint(p,grad(0,92,0,367,'#ffefcb','#fff2e2','#c5d4e9','#87abc9'));
    for(let i=0;i<165;i++){
      const x=rand(seed*102+i)*780,y=ridge(x)+rand(i*37)*98,r=9+rand(i+936)*47;
      disc(x,y,r*1.5,r,grad(x-19,y-r,x+9,y+r,'#fff0ce','#fff3e4ce','#dde0ee82','#8095c900'));
      if(i%3)continue;
      for(let j=0;j<36;j++){
        const a=PI+rand((j+i)*41+53*i)*PI*.94,d=.83+rand(4*j)*.25;
        const x1=x+r*1.5*cos(a)*d,y1=y+r*sin(a)*d;
        disc(x1,y1,rand(291*j)*7+1,rand(413*j)*4+1,'#fff4dc51')
      }
    }
    grain(780,390,11000,.037)
  })
}
function band(y,r,curve,height,col){
  const p=new Path2D();p.moveTo(-r,y);p.quadraticCurveTo(0,y+2*curve,r,y);
  p.lineTo(r,y+height);p.quadraticCurveTo(0,y+height+curve*2,-r,y+height);p.closePath();
  paint(p,col)
}
const brass='#c38234';
function cornice(y,r,b){
  const gold=grad(-r,0,r,0,'#eeae62','#fff4a4','#ce884a','#8a5051','#d58349');
  const stone=grad(-r,0,r,0,'#ffdc9c','#fff8df','#fff0d6','#b59aa2','#607297','#405876');
  band(y+3,r-8,b,15,'#38406690');band(y,r,b,10,stone);
  band(y-3,r+2,b,4,gold);band(y+8,r+1,b,3,gold);band(y+1,r,b,1.5,'#fff5dba1');
}
function balustrade(y,r,curve){
  const ink='#244365';
  for(let j=-18;j<=18;j++){
    const x=r*sin(j/18*PI/2),h=y+curve*(1-(x/r)**2);
    line(x,h,x,h-29,ink,1.9);line(x-.55,h,x-.55,h-29,'#ffdeb3',.5);
    if(j%3===0){disc(x,h-30,2.5,3,'#b47829');disc(x-1,h-31,1,1,'#ffe49a')}
    else disc(x,h-18,1.65,2.1,ink)
  }
  band(y-29,r,curve,3,ink);band(y-30,r,curve,1.2,'#ffe2ac');band(y-8,r,curve,1.4,ink);
}
function stacks(y,height){
  const r=124;
  box(-r,y,2*r,height+5,grad(-r,0,r,0,'#f1be81','#fff9df','#f6d5b3','#a7949e','#67789c'));
  const splits=[-124,-96,-38,36,96,124];
  for(let j=0;j<splits.length-1;j++){
    const x=splits[j],width=splits[j+1]-x-11,top=y+15,h=height-12;
    c.save();c.translate(x+5,top);
    const p=new Path2D();p.moveTo(0,h);p.lineTo(0,38);p.bezierCurveTo(0,-10,width,-10,width,38);
    p.lineTo(width,h);p.closePath();
    paint(p,'#193355','#785956',6);paint(p,null,'#ffe0ad',2);
    c.save();c.clip(p);
    for(let k=0;k<6;k++){
      const base=h-22*k,s=x+k*38;
      for(let n=0,q=0;q<width;n++){
        const a=2+rand(s+n)*5,b=12+rand(n*53+s)*7;
        const colors=['#98523f','#c17941','#e0a361','#754136','#4d7992','#1c4e62','#7e3130'];
        box(q,base-b,a-.38,b,colors[floor(rand(n+111+s)*colors.length)]);
        box(q+.25,base-b,.54,b,'#ffecad78');
        if(rand(n+s)>.3)for(let u of [3,10])box(q+.5,base-u,a-1,.72,'#fff6b791');
        q+=a
      }
      box(0,base-1.5,width,3,'#492439');box(0,base-1.5,width,1.2,'#e5924e')
    }
    box(0,0,width,h,grad(0,0,width,0,'#1c274ab4','#3b316e09','#ffde990d','#31243e92'));
    if(j>=3)box(0,0,width,h,'#1b2a5145');
    c.restore();
    c.restore()
  }
  for(const x of splits){
    const shade=grad(x-7,0,x+7,0,'#e1a45e','#fff7cf','#fbe7c6','#cbab9e','#897788');
    box(x-6,y+47,13,height-47,shade);
    for(const [b,w,d] of [[42,18,4],[48,16,3],[height-13,16,4],[height-8,20,8]])box(x-w/2,y+b,w,d,shade);
    if(x>56)box(x-8,y+38,17,height-38,'#11336e3b')
  }
  box(-r,y,2*r,height,grad(0,y+3,0,y+51,'#2f254865','#35234a00'));
}
function ivy(x,y,n){
  for(let i=0;i<n;i++){
    let a=x+rand(i+x)*46-23,b=y+rand(4*i)*8;
    const length=5+rand(i+i*x)*14;
    for(let j=0;j<length;j++){
      const dx=3*sin(i+4*j)+1.8*sin(i+j*.51);
      line(a,b,a+dx,b+5,'#625c42',.9);a+=dx;b+=5;
      c.save();c.translate(a,b);c.rotate((j%2?1:-1)*(.41+rand(7*i+j)));
      c.scale(1-j*.027,1-j*.021);
      paint('M0 1 Q-7 -3 -5 6 L0 14 Q12 -1 0 1', ['#285849','#528336','#a9ae34','#778529'][floor(rand(i*27+j)*4)]);
      paint('M0 1 L0 14 Q8 3 0 1','#ffdc593f');c.restore()
    }
  }
}
function dome(y,r,h){
  c.save();c.translate(0,y);
  const shell=new Path2D();shell.moveTo(-r,0);shell.bezierCurveTo(-r,-h*.64,-r*.46,-h,0,-h);
  shell.bezierCurveTo(r*.46,-h,r,-h*.64,r,0);shell.lineTo(-r,0);
  paint(shell,grad(-r,0,r,0,'#ecb669','#ffe6a9','#76cdcf','#2a9fb8','#157e9c','#0b5884','#1a3b62'));
  c.save();c.clip(shell);
  for(let k=1;k<7;k++){
    const z=-h+k*h/7;
    paint('M-'+r+' '+z+' Q 0 '+(z-4)+' '+r+' '+z,null,'#3f638469',1)
  }
  for(let k=-7;k<=7;k++){
    const x=r*sin(k*PI/14);
    const p=new Path2D();p.moveTo(x,0);p.bezierCurveTo(x,-h*.58,x*.61,-h,0,-h);
    paint(p,null,'#10263d70',3.5);paint(p,null,k<1?'#fff1bf':'#dda859',1.4)
  }
  for(let j=0;j<2200;j++)box(rand(j)*r*2-r,-h*rand(4*j),1+rand(12*j)*4,1+rand(j+71)*6,j%4?'#004c7328':'#ffe3a042');
  c.restore();c.restore()
}
function tower(){
  c.save();c.translate(295,0);
  stacks(400,134);stacks(260,139);
  cornice(524,142,27);
  // A spiral of white stone steps seen in projection.
  for(let i=0;i<31;i++){
    const a=1.27-.081*i,x=154*sin(a),y=392+i*4.6;
    line(x-15,y,x+20,y+3,'#877385',5);
    line(x-17,y-2,x+21,y+1,'#ffe8b5',2);
    if(i%2===0)line(x+19,y+3,x+19,y-20,'#18365a',2);
    if(i>0)line(x+19,y-20,154*sin(a+.081)+19,y-24.6,'#203e60',2.5)
  }
  balustrade(401,155,10);cornice(400,157,11);
  dome(246,130,103);cornice(244,139,5);
  box(-23,118,46,28,'#285678');
  for(let j=-2;j<=2;j++)box(j*10-2.4,119,4.8,26,j<1?'#fff3bf':'#ccb89a');
  dome(114,26,20);cornice(112,27,2);cornice(142,25,2);
  line(0,97,0,43,'#875229',3);line(-1,97,-1,46,'#fff6a4',1);
  line(-32,78,32,78,brass,3);paint('M-34 78L-21 72L-21 84Z M20 72L33 72L27 78L33 84L20 84Z','#ffcd58',brass,1);
  for(let y of [47,84,93])disc(0,y,5,5,'#f7b934','#925e1c');
  ivy(-100,248,10);ivy(77,250,5);ivy(-130,408,10);ivy(99,412,11);
  glow(-107,219,130,'#ffe8a459','#ffd68c00');c.restore();
}
function crane(x,y,size,angle,t){
  c.save();c.translate(x,y);c.rotate(angle);c.scale(size,size);
  c.lineJoin='round';
  // Wing tips lift independently on a central valley fold.
  const flutter=sin(t),flex=cos(t);
  const outline='#a96227';
  function fold(path,col){paint(path,col,outline,.86)}
  c.save();c.rotate(.09*flex);c.scale(1,.87+.22*flutter);
  fold('M-24 3 L-36 -77 L12 -4 L7 17Z',grad(-32,-67,1,3,'#fff5a0','#e9991c'));
  paint('M-36 -77 L-8 2 L-23 2Z','#f4c052');c.restore();
  fold('M-66 -21 L-44 -32 L-6 15 L2 29 L-17 22 L-44 -24Z','#f9b630');
  paint('M-44 -32 L-44 -24 L-66 -21 Z','#fffadd');
  paint('M-44 -24 L-10 18 L-44 -32Z','#f37b29');
  fold('M-3 10 L79 -18 L12 26 L-2 29Z',grad(0,0,74,-15,'#b25d2c','#ffd741'));
  paint('M2 22 L79 -18 L13 25Z','#fff193');
  fold('M-27 -2 L19 -3 L4 31 L-22 21Z','#ffd957');
  for(let i=0;i<2;i++){
    c.save();c.rotate(.085*flex);c.scale(1,.84+.25*flutter);
    if(!i)fold('M-15 3 L61 -79 L19 13 L2 25Z',grad(-3,-4,61,-63,'#f59924','#ffd659','#fff0a2'));
    else paint('M-15 3 L61 -79 L2 25Z','#fffad69c');c.restore()
  }
  paint('M-25 5 L3 29 L-20 21 Z','#db6b21');
  line(-12,3,4,26,'#fff8b4',1.5);c.restore()
}
function pages(t,base,depth){
  for(let j=0;j<7;j++){
    const a=t+.895*j+base,front=sin(a)>=0;
    if(front!==depth)continue;
    c.save();
    const s=.45+sin(a)*.15+.08*sin(j*17);
    c.translate(242+272*cos(a),base?1085+100*sin(a+.5)-32*sin(2*a):250+87*sin(a+.6)+36*sin(a*2));
    c.rotate(.48*sin(a*3)+a*2);c.scale(s,s*(.70+.54*sin(2*t+j)));
    c.transform(1,.1,.16*sin(t*2+j),1,0,0);
    paint('M-30 -16 Q-8 -28 23 -13 L26 17 Q-3 6 -30 19Z',grad(-30,0,27,0,'#ffecb8','#fffbee','#c4c5bf','#fff4ce'),'#e7b15e',1.1);
    for(let n=0;n<3;n++)paint('M-18 '+(-8+4*n)+' q13 -3 32 2',null,'#c79e79',1);
    c.restore()
  }
}
module.exports=(ctx,t)=>{
  t%=T;c=ctx;
  if(!sky){
    sky=layer(480,1440,heavens);archive=layer(480,580,tower);
    clouds=[0,1,2].map(x=>cloud(4+x*9))
  }
  c.drawImage(sky,0,0,480,1440);
  for(let i=0;i<6;i++){
    c.save();c.translate(240+sin(t+i)*91,247+i*32+21*sin(3*i)+6*sin(t+i));c.rotate(-.05-.03*i);
    c.scale(.77+.41*sin(i*5),.61+.49*cos(i+2));
    paint('M-520 4 Q-169 -18 -45 -8 L13 -18 L53 -14 Q90 -23 358 -16 Q 89 9 -158 4Z',
      grad(-210,0,290,0,'#fff4df00','#fff6dc83','#fff9ed00'));c.restore()
  }
  pages(t,0,false);
  crane(289+62*cos(t),203+53*sin(2*t),1.21+.18*sin(t),-.23+.22*cos(2*t),t*4);
  crane(108+46*cos(t+.82),352+24*sin(t+.6),.43,.12*sin(2*t),t*5+.2);
  pages(t,0,true);
  for(let j=0;j<2;j++)c.drawImage(clouds[j],-148+79*sin(t+2*j),911+82*j+18*sin(t+3*j),780,390);
  pages(t,1,false);
  c.drawImage(archive,0,804,480,580);
  crane(295,852,.42*cos(t)*.08+.39,-.1,2*t+.45);
  const x=105-57*cos(t),y=1076+47*sin(2*t);
  crane(x,y,.64+.14*sin(t),-.18+.29*sin(t),t*5);
  pages(t,1,true);
  c.drawImage(clouds[2],-140+112*sin(t+.72),1150+28*cos(t),780,390);
  for(let i=0;i<36;i++){
    const r=(i*.327+t/T)%1;
    c.save();c.translate(15+465*rand(i)+18*sin(2*t+i),1448-r*594);
    c.globalAlpha=sin(r*PI)*.86;c.scale(.51+.25*cos(2*t+i),.51+.25*cos(2*t+i));
    paint('M0 -11 Q0 -1 9 0 Q0 1 0 11 Q0 1 -9 0 Q0 -1 0 -11','#fffeca');c.restore()
  }
};
