// A vertical silk landscape. Stone and ink stippling are reusable layers.
// Vapour runs between them at separate speeds. The pine is on the near lip.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {PI,cos,sin,abs,min,max,exp}=Math, tau=2*PI;
const layers=new Map();
let g;
function seed(n){const q=43758.5453*sin(n*82.123+5.213);return q-Math.floor(q);}
function noise(x){
  const i=Math.floor(x),k=x-i;
  return (seed(i)*(1-k)+seed(i+1)*k)*2-1;
}
function cached(key,top,bottom,work){
  if(!layers.has(key)){
    const layer=createCanvas(960,2*(bottom-top));
    const previous=g;
    g=layer.getContext('2d');
    g.scale(2,2);g.translate(0,-top);
    g.lineCap='round';g.lineJoin='round';
    work();
    layers.set(key,layer);g=previous;
  }
  g.drawImage(layers.get(key),0,top,480,bottom-top);
}
function shade(z,stops){
  for(const [x,color] of stops)z.addColorStop(x,color);
  return z;
}
const down=(a,b,stops)=>shade(g.createLinearGradient(0,a,0,b),stops);
function halo(x,y,w,h,color){
  g.save();g.translate(x,y);g.scale(w,h);
  g.fillStyle=shade(g.createRadialGradient(0,0,0,0,0,1),[[0,color],[.58,color.slice(0,7)+'45'],[1,color.slice(0,7)+'00']]);
  g.fillRect(-1,-1,2,2);g.restore();
}
function oval(x,y,a,b,ink,angle=0){
  g.beginPath();g.ellipse(x,y,a,b,angle,0,tau);g.fillStyle=ink;g.fill();
}
function dot(x,y,r,ink){ oval(x,y,r,r,ink); }
function fill(p,tone){g.fillStyle=tone;g.fill(p);}
function brush(p,tone,w){g.strokeStyle=tone;g.lineWidth=w;g.stroke(p);}
function path(x,y){const p=new Path2D();p.moveTo(x,y);return p;}
function sky(){
  g.fillStyle=down(0,1440,[[0,'#719d95'],[.145,'#f7e4be'],[.284,'#cdd8c1'],[.43,'#87b0a5'],
    [.55,'#c0d1b9'],[.67,'#89b7ab'],[.78,'#59968d'],[.92,'#205c5c'],[1,'#092f39']]);
  g.fillRect(0,0,480,1440);
  halo(348,209,343,310,'#fff2cfb2');
  halo(112,676,560,265,'#8fc0b689');
  const sun=down(131,291,[[0,'#d8783e'],[.56,'#f6aa56'],[1,'#ffdb8a']]);
  dot(333,208,80,sun);
  const orbit=new Path2D();
  orbit.arc(333,208,83,0,tau);
  brush(orbit,'#d69049a8',.8);
  const rim=new Path2D();
  rim.arc(333,208,92,.96,5.94);
  brush(rim,'#fff7d8ca',.95);
  for(let j=0;j<56;j++){
    const y=129+158*seed(j+1),limit=Math.sqrt(80**2-(208-y)**2);
    const x=333-limit+seed(300+j)*limit*1.35;
    oval(x,y,min(333+limit-x,seed(917+j)*13),.24,'#ffe4a948');
  }
  for(let k=0;k<112;k++){
    const x=115+seed(k+195)*410,y=91+seed(k+775)*215;
    oval(x,y,.38+seed(k)*1.15,.75,'#fff8d7ad',-.47);
  }
}
function fir(x,y,h,tone,key){
  const tip=x+h*.11*noise(key+1.5);
  const p=path(tip,y-h);
  for(let side of [-1,1]){
    for(let i=1;i<=7;i++){
      const r=(i/7)**.58*h*(.066+.21*seed(i*15+side+key));
      const m=tip+(x-tip)*i/7;
      p.lineTo(m+side*r,y-h+h*i*.125);
      p.lineTo(m+side*r*.33,y-h+h*i*.125-h*.051);
    }
    p.lineTo(x,y+h*.12);p.lineTo(tip,y-h);
  }
  fill(p,tone);
}
function ridge(key,profile,base,crown,foot,rough,trees=0,gilt=false) {
  const high=min(...profile.map(p=>p[1]));
  function crest(x){
    let n=1;
    while(n<profile.length-1&&x>profile[n][0])n++;
    const [a,h]=profile[n-1],[b,k]=profile[n];
    const q=x+key*247;
    return h+(k-h)*(x-a)/(b-a)+rough*(noise(q/44)*18+noise(q/13)*9+noise(q/4)*3.6+noise(q)*1.8);
  }
  const stone=path(-10,base);
  for(let x=-10;x<492;x++)stone.lineTo(x,crest(x));
  stone.lineTo(492,base);stone.closePath();
  // Forest line breaks the silhouette on all but the furthest ridges.
  if(trees>0) for(let j=0;j<229;j++){
    const x=seed(key*813+j)*490-5,y=crest(x);
    if(y>high+(base-high)*.67)continue;
    fir(x,y+4,4+seed(1286+j)**3*trees,crown+'d0',key*357+j);
  }
  fill(stone,down(high,base,[[0,crown],[.39,foot+'f3'],[.83,foot+'52'],[1,foot+'00']]));
  g.save();g.clip(stone);
  // Chiselled mineral faces. Hatch marks bend with each facet and fade into cloud.
  for(let i=0;i<(gilt?94:55);i++){
    const n=key*172+i*8;
    const x=seed(n)*525-13,y=crest(x)-3;
    const reach=(base-y)*(.19+seed(n+2)*.83),dx=(x-260)*.19+noise(n+1)*34;
    const w=3+seed(n+4)*38;
    const p=path(x,y);
    p.lineTo(x+w,y+w*.18);p.lineTo(x+w*.37+dx*.21,y+.35*reach);
    p.lineTo(x+dx,y+reach);p.lineTo(x+.1*dx-w*.35,y+reach*.53);
    fill(p,down(y,y+reach,[[0,i%3?'#07363332':'#eee4b936'],[1,'#a8c0ad00']]));
    for(let j=0;j<9;j++){
      const b=seed(n+j*675),offset=(b-.5)*w;
      const pen=path(x+offset,y+.16*reach*b);
      pen.bezierCurveTo(x+offset+dx*.48,y+reach*.52,x+dx*.55,y+reach*.27,x+dx*.77+offset,y+reach*(.27+.43*b));
      brush(pen,i%4?'#143d3925':'#ead8a53b',.23+.56*seed(n+j));
    }
  }
  for(let j=0;j<1252;j++){
    const x=seed(j+key*479)*480,y=crest(x)+seed(j+272)**3*132;
    oval(x,y,.26+seed(900+j)*1.47,.31+seed(j+739),j%4?'#0e433b4f':'#c8dbac64',noise(j*7.8));
  }
  if(gilt){
    for(let j=0;j<64;j++){
      const x=seed(255+j)*500-10,step=3+seed(778+j)*23;
      const pen=path(x,crest(x)+1);
      for(let i=0;i<step;i++)pen.lineTo(x+i,crest(x+i)+.8+2*seed(i+j));
      brush(pen,'#f3ca7790',.68);
    }
  }
  g.restore();
}
// A fog bank has no hard leading edge. Two independent trains of waves shape
// the sill, while a faster falloff near its upper border leaves wispy trails.
function mist(t,level,depth,alpha,seedId,ink,direction=1){
  const a=t*direction,phase=seedId*5.12;
  g.save();g.globalAlpha=alpha;
  for(let k=0;k<11;k++){
    const s=seedId*773+k*14;
    const x=seed(s)*772-155+sin(phase+k*.84+a)*(58+seed(s-1)*92);
    const y=level+(seed(s+2)-.43)*depth+sin(a*2+phase*.2+k*.64)*depth*.157;
    g.save();g.translate(x,y);g.rotate(-.095+.18*seed(s+9)+.022*sin(a+k));
    halo(0,0,143+seed(s+3)*234,depth*(.26+.45*seed(s+4)),ink+'88');
    g.restore();
  }
  for(let k=0;k<8;k++){
    const s=seedId*919+k*32;
    const x=seed(s)*723-132+84*sin(a+phase+k);
    const y=level+depth*(seed(s+1)-.3)+9*cos(a+phase+k*.7);
    const p=path(x-229,y-2);
    const swing=depth*.33*sin(phase+k+a);
    p.bezierCurveTo(x-46,y+swing,x+32,y-swing*.58,x+197,y);
    p.bezierCurveTo(x-8,y-swing*.35+depth*.15,x-95,y+swing+depth*.11,x-229,y-2);
    fill(p,ink+'16');
    if(k%3===0)brush(p,'#ffebba32',.52);
  }
  g.restore();
}
function crane(x,y,size,a){
  g.save();g.translate(x,y);g.scale(size,size);g.rotate(.10);
  for(const s of [-1,1]){
    const wave=sin(a+s*.16),sweep=13+5*cos(a);
    const shoulder=-6+s*4-wave*9,tip=shoulder-wave*15;
    const p=path(-2,0);
    p.quadraticCurveTo(-6+s*5,shoulder,4+s*7,shoulder);
    p.quadraticCurveTo(sweep+s*6,shoulder,sweep+s*9,tip);
    for(let i=0;i<4;i++)p.lineTo(sweep+s*9+5+i*.85,tip+wave*(.8+i*1.25));
    p.quadraticCurveTo(14+s*6,shoulder+6,7,1);
    fill(p,s>0?'#f9f5d9':'#72918b');
    brush(p,'#213f45a0',.64);
    const tips=path(6+s*7,shoulder);
    tips.quadraticCurveTo(sweep+s*6,shoulder,sweep+s*9,tip);
    for(let j=0;j<5;j++){
      tips.lineTo(sweep+s*9+2+j*1.1,tip+wave*j);
      tips.lineTo(sweep+s*9+1+j*1.1,tip+wave*(j+1));
    }
    tips.lineTo(11+s*7,shoulder+2);fill(tips,'#1d3b41');
  }
  const neck=path(-22,.35);
  neck.bezierCurveTo(-13,-2,-10,1,-5,0);neck.lineTo(1,0);neck.lineTo(23,2);
  brush(neck,'#20434a',1.23);
  oval(-14,-.6,2.6,1.44,'#15363d');oval(-14,-1.5,1.5,.66,'#bd5027');
  oval(2.7,.55,8.2,2.5,'#fff5de');
  g.restore();
}
function flight(t){
  const travel=608-960*((t/tau+1/3)%1);
  for(let i=0;i<3;i++){
    crane(travel+[0,55,96][i],209+[0,24,-6][i]+13*sin(t*2+i*.72),[1.13,.85,.64][i],t*6+1.1+.83*i);
  }
}
function pineTuft(x,y,r,key){
  for(let j=0;j<23;j++){
    const n=key*773+j*6,u=seed(n)*2-1;
    const px=x+r*u,py=y+(u*u-.26)*r*.32+r*(seed(n+2)-.5)*.18;
    const span=(.12+.21*seed(n+1))*r;
    const p=path(px-span,py);
    for(let k=0;k<=36;k++){
      const a=k/36*PI,w=span*(.54+.58*seed(n+k*172));
      p.lineTo(px-cos(a)*w,py-w*sin(a)*.68);
    }
    p.lineTo(px+span,py+2);p.lineTo(px,py+4);
    fill(p,j%4?'#123c3c':'#215048');
    for(let i=0;i<15;i++){
      const a=seed(i+key)*PI,pen=path(px,py+4);
      pen.lineTo(px+cos(a)*span*.93,py-sin(a)*span*.58);
      brush(pen,i%4?'#61917575':'#d2b6677d',.8);
    }
  }
}
function pine(){
  const bark='#0c3034', light='#ad9262';
  const trunk=new Path2D('M-3 1219 C38 1177 14 1119 81 1106 Q135 1099 114 1047 Q100 1020 144 984 Q111 1029 124 1047 Q148 1104 91 1114 Q49 1116 48 1165 L50 1224 Z');
  fill(trunk,bark);brush(trunk,'#5c7557',1.1);
  brush(new Path2D('M14 1206 Q40 1108 76 1110 Q142 1104 116 1041'),light,1.19);
  brush(new Path2D('M36 1200 Q37 1114 82 1114 M41 1146 L63 1121'),'#5f6c4a',2.7);
  const limbs=[
    [5,'M78 1111 Q96 1098 98 1075 Q101 1063 84 1054 L64 1042'],
    [4,'M127 1074 C138 1056 184 1099 203 1046 L227 1037'],
    [3.1,'M116 1034 Q162 1042 173 1017 Q179 1002 213 1009'],
    [2.8,'M166 1071 Q165 1060 181 1053 L172 1046 M187 1069 Q203 1070 232 1072 L249 1066'],
    [3.2,'M112 1054 Q112 1043 89 1038 L80 1017'],
    [2,'M123 1008 Q122 989 165 984 L191 990 M133 999 L126 983'],
    [2,'M79 1052 L38 1056 L22 1043 M58 1053 L42 1030'],
    [1.3,'M92 1108 Q116 1094 116 1071 M102 1107 Q136 1094 147 1060 L175 1050 M182 1052 L219 1028 M176 1078 L223 1066 M147 1029 L139 993'],
    [1.1,'M33 1164 L21 1134 L29 1121 M26 1145 L39 1116 M63 1120 L43 1121 L30 1108 M206 1045 L214 1021 M204 1068 L211 1055']
  ];
  for(const [width,d] of limbs){
    const p=new Path2D(d);
    brush(p,bark,width);brush(p,'#e4bd7675',width*.24);
  }
  const tufts=[[28,1035,41],[74,1048,31],[174,1049,28],[235,1068,41],[225,1035,39],
    [87,1014,47],[177,1014,53],[208,1007,29],[113,992,39],[139,978,56],[178,984,34],
    [27,1106,30],[149,1057,21],[167,1061,19],[197,1002,28],[43,1031,41]];
  for(let i=0;i<tufts.length;i++)pineTuft(...tufts[i],i+1);
}
function motes(t){
  for(let j=0;j<42;j++){
    const u=(seed(j+61)+t/tau)%1;
    const x=59+213*seed(j+137)+115*u+33*sin(t*2+j*2.2);
    const y=954+303*u+42*seed(j+81)+9*cos(t+j*.76);
    g.save();g.globalAlpha=sin(PI*u)**2*(.53+.34*cos(t*2+j));
    oval(x,y,.63+1.55*seed(j*273),.99,'#ffe3a0',1.31*j+3*(t%tau));
    g.restore();
  }
}
function paper(){
  const layer=createCanvas(480,1440),ctx=layer.getContext('2d'),image=ctx.createImageData(480,1440);
  for(let i=0;i<480*1440;i++){
    const v=seed(i)-.5,r=i*4;
    image.data[r]=image.data[r+1]=image.data[r+2]=v>0?255:0;
    image.data[r+3]=abs(v)*16;
  }
  ctx.putImageData(image,0,0);g.drawImage(layer,0,0);
}
module.exports=function draw(ctx,t){
  g=ctx;
  cached('sky',0,1440,sky);
  mist(t,171,47,.56,31,'#fff5da');
  cached('far',180,700,()=>{
    ridge(3,[[-20,250],[45,285],[112,230],[207,341],[265,322],[291,353],[365,274],[382,295],[500,220]],509,'#9ea990','#e8dcb7',.52);
    ridge(6,[[-20,290],[30,329],[83,277],[140,378],[202,346],[277,416],[337,365],[402,382],[487,315]],589,'#799a89','#b6c6a6',.72);
  });
  flight(t);
  mist(t,365,74,.79,8,'#f6e7c4',-1);
  cached('basin',262,903,()=>{
    ridge(7,[[-20,386],[22,308],[70,361],[106,344],[148,465],[201,489],[287,565],[381,622],[500,670]],745,'#3e7265','#7ea998',1.1,18);
    ridge(11,[[-20,795],[121,750],[211,700],[273,629],[325,587],[352,521],[378,546],[403,451],[455,419],[497,463]],887,'#326356','#6a9987',1.08,17,true);
  });
  mist(t,536,91,.73,14,'#cfe4d2');
  mist(t,687,109,.63,17,'#d4e6d4',-1);
  cached('peaks',640,1279,()=>{
    ridge(9,[[-22,798],[42,760],[66,787],[95,751],[123,842],[197,884],[225,935],[306,1037],[500,1058]],1193,'#689584','#a2bcb0',1.22,11);
    ridge(31,[[-20,1170],[80,1042],[147,935],[194,908],[243,842],[280,904],[342,851],[369,794],[404,859],[438,817],[501,848]],1261,'#4b8576','#83ab93',.95,13);
  });
  mist(t,905,84,.9,37,'#dde8cd');
  cached('gorge',847,1440,()=>{
    ridge(21,[[-20,1323],[140,1331],[219,1238],[254,1166],[324,1118],[352,1010],[394,999],[419,938],[452,954],[472,921],[513,881]],1478,'#17554e','#28756b',1.24,17,true);
  });
  mist(t,1158,124,.65,35,'#bbd5bd',-1);
  cached('pine',905,1440,pine);
  motes(t);
  cached('foot',1090,1440,()=>{
    ridge(55,[[-20,1119],[24,1152],[78,1174],[124,1190],[130,1255],[185,1292],[277,1327],[319,1380],[387,1385],[505,1341]],1830,'#0f3933','#0c2d34',1.39,19,true);
    ridge(73,[[-11,1520],[270,1463],[301,1414],[347,1431],[418,1326],[462,1295],[500,1295]],1860,'#16473e','#112f35',.95,24,true);
  });
  cached('grain',0,1440,paper);
};
