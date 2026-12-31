// Moon jellies. Every bell contracts about the ring canal. Oral arms carry
// that contraction downstream with phase lag, then twist in a slower tide.
const {Path2D}=require('@napi-rs/canvas');
const {PI,sin,cos,pow,sqrt,abs}=Math, turn=PI*2;
let c;
function seed(i) {
  const n=sin(i*127.1+311.7)*43758.5453123;
  return n-Math.floor(n);
}
function gradient(g,stops) {
  for(const [at,tone] of stops)g.addColorStop(at,tone);
  return g;
}
const linear=(x,y,u,v,stops)=>gradient(c.createLinearGradient(x,y,u,v),stops);
function line(path,tone,weight) {
  c.strokeStyle=tone;c.lineWidth=weight;c.stroke(path);
}
function wash(path,tone) { c.fillStyle=tone;c.fill(path); }
function drop(x,y,w,h,tone,angle=0) {
  c.fillStyle=tone;c.beginPath();c.ellipse(x,y,w,h,angle,0,turn);c.fill();
}
function flare(x,y,w,h,rgb,alpha) {
  c.save();c.translate(x,y);c.scale(w,h);
  const spot=c.createRadialGradient(0,0,0,0,0,1);
  spot.addColorStop(0,'rgba('+rgb+','+alpha+')');
  spot.addColorStop(.46,'rgba('+rgb+','+alpha*.42+')');
  spot.addColorStop(1,'rgba('+rgb+',0)');
  c.fillStyle=spot;c.fillRect(-1,-1,2,2);c.restore();
}
function trail(x,y) { const p=new Path2D();p.moveTo(x,y);return p; }
function sea(t) {
  c.fillStyle=linear(0,0,90,1440,[[0,'#245c8e'],[.13,'#123669'],[.32,'#0b2152'],
    [.54,'#0a153e'],[.76,'#141746'],[.9,'#241948'],[1,'#111334']]);
  c.fillRect(0,0,480,1440);
  flare(410+sin(t)*63,120,438,540,'49,114,211',.32);
  flare(17,619,361,710,'11,13,48',.78);
  flare(415,743,308,690,'22,73,159',.45);
  flare(83,1298,440,610,'106,49,167',.4);
  flare(449,1086,322,510,'82,99,187',.43);
  flare(400,-44,441,223,'115,255,248',.78);
  // Refracted sky bands under the water surface.
  for(let i=0;i<20;i++){
    const x=75+seed(i)*610+24*sin(t+i), h=331+seed(91+i)*694;
    const gap=2+seed(83+i)**4*67, d=335+200*seed(i+51)+51*sin(t+.41*i);
    const p=trail(x,0);
    p.lineTo(x-d,h);p.lineTo(x-d+gap*2,h);p.lineTo(x+gap,0);
    wash(p,linear(x,0,x-d,h,[[0,'#8ff9ff11'],[.48,'#639cfe05'],[1,'#6cb3ff00']]));
    if(i%3===0) {
      c.save();c.translate(x,0);c.rotate(Math.atan2(d,h));
      flare(gap*.45,5,33+gap,1.03*h,'117,224,255',.11);
      c.restore();
    }
  }
  for(let k=0;k<26;k++){
    const p=trail(-60,-45);
    for(let x=-60;x<=540;x+=5){
      const y=3.8*k+5*sin(.015*x+seed(k)*12+t)+5*sin(.024*x+seed(k)*4-t)+1.2*cos(.079*x+t*2);
      p.lineTo(x,y);
    }
    c.save();c.globalAlpha=.12*pow(1-k/26,1.7);
    line(p,'#b2ffff',.7+3.5*seed(k+84));c.restore();
  }
}
function plankton(t,near) {
  c.save();c.globalCompositeOperation='screen';
  for(let i=near?201:0;i<(near?249:201);i++){
    const x=480*seed(4*i+250)+sin(t+7*i)*(6+seed(i)*17);
    const y=1440*seed(11*i+923)+19*sin(t+i*.39)+4*cos(2*t+i*3);
    const depth=.4+.6*cos(y/330)**2, f=.55+.45*cos(t*(1+i%3)+9.2*i);
    const r=(.33+seed(i+17)**2*1.5)*(near?1.5:.84), warm=i%6===0;
    c.globalAlpha=(.23+.64*f)*depth;
    if(near||r>1)flare(x,y,r*5.6,r*5.6,warm?'244,171,112':'77,190,255',.43);
    drop(x,y,r,r,warm?'#ffc079':'#94daff');
    if(near&&i%9===0){
      drop(x,y,r*.24,r*(3.6+f*2.3),'#ffe4a4af',.16);
      drop(x,y,r*3.3,r*.23,'#ffecd593',.16);
    }
  }
  c.restore();
}

// The frilled edge has two frequencies. Patches on the underside pass
// behind the highlighted edge on each turn, making a folded gauze ribbon.
function arm(t,a,j,len,wide,seaGreen) {
  const wave=sin(a+.8*j), drift=cos(t*2+j);
  const ribbon=[],spine=trail(0,0),N=108;
  for(let i=0;i<=N;i++){
    const u=i/N;
    const w=wide*(1-u**1.3)*(.32+.8*sin(u*PI*.85+.2));
    const fold=27*u+2*j+2*t+.5*sin(15*u-t);
    const y=len*u+3*sin(fold)*(1-u);
    const bend=sin(u*9+.57*j-t*2)*u*13+sin(t-3*u)*21*u;
    const x=(j-1.5)*(11+12*u)+bend+sin(u*12+a+j)*5+wave*u+drift*u;
    const r=.54+.4*cos(fold);
    const lace=(.83+.17*cos(123*u+a*2+j)+.12*sin(44*u+j-t*3));
    ribbon.push({x,y,l:x-w*lace*(1-r*.94),r:x+w*lace*r,k:sin(fold)});
    if(i)spine.lineTo(x,y);else spine.moveTo(x,y);
  }
  const veil=trail(ribbon[0].l,0);
  for(const q of ribbon)veil.lineTo(q.l,q.y);
  for(let i=N;i>=0;i--)veil.lineTo(ribbon[i].r,ribbon[i].y);
  wash(veil,linear(0,0,0,len,[[0,'#baadffa3'],[.36,seaGreen?'#89ccfc65':'#f2c1f65e'],[1,'#946fbe00']]));
  for(let i=1;i<ribbon.length;i++){
    const p=ribbon[i-1],q=ribbon[i];
    const sheet=trail(p.l,p.y-.15);
    sheet.lineTo(p.r,p.y-.15);sheet.lineTo(q.r,q.y+.15);sheet.lineTo(q.l,q.y+.15);
    c.save();c.globalAlpha*=(1-i/N)*(.12+.23*(.5+.5*p.k));
    wash(sheet,p.k<-.12?'#6c57ba':seaGreen?'#69e1ea':'#e5acec');
    c.restore();
  }
  for(const side of ['l','r']){
    const lace=trail(ribbon[0][side],0);
    for(const q of ribbon)lace.lineTo(q[side],q.y);
    line(lace,linear(0,0,0,len,[[0,'#bcffffc9'],[.5,seaGreen?'#93c9fad9':'#ffbfe689'],[1,'#f4c0ed00']]),.79);
  }
  line(spine,linear(0,0,0,len,[[0,'#efffffd0'],[.45,'#dac5fe85'],[1,'#8bbde400']]),.82);
}

function tendrils(t,a,r,j,front,spec) {
  const theta=j*2.399963, s=seed(j+318);
  const px=r*.975*sin(theta),py=(front?1:-1)*16*cos(theta)**2;
  const len=95+182*s+(front?27:11);
  const p=trail(px,py);
  for(let i=0;i<=64;i++){
    const u=i/64;
    const lift=sin(u*8.1+a+j)*2.4, swirl=sin(u*10-t*2+theta)*4.8;
    const x=px*(1-.28*u)+u*(24*sin(t-3*u)+14*cos(t*2+theta-6*u))+
      (lift+swirl+sin(17*u-j+t)*3.3)*Math.min(1,5*u);
    const y=py+len*u+u*(4.2*sin(t*2+j)+2.7*cos(10*u+a));
    p.lineTo(x,y);
  }
  const glow=j%9===0?'#ffd197d0':spec?'#affffffa':'#e7b4ffa1';
  line(p,linear(0,py,0,py+len,[[0,glow],[.52,j%9===0?'#ffc47c84':'#add2fd78'],[1,'#89aefb00']]),.44+.55*seed(j+15));
}

function bell(t,a,r,h,lilac,detail) {
  const polar=(q,k)=>[r*cos(q)*sin(k),-h*cos(k)+18*sin(q)*pow(sin(k),2.7)];
  // One closed outline. The forward arc of the skirt is scalloped.
  const shell=trail(-r,0);
  shell.bezierCurveTo(-r*.98,-h*.77,-r*.57,-h,0,-h);
  shell.bezierCurveTo(r*.61,-h,r*.97,-h*.68,r,0);
  const edge=trail(r,0);
  for(let i=1;i<=128;i++){
    const q=PI*i/128, x=r*cos(q);
    const y=sin(q)*(18+1.6*sin(29*q+a)+cos(50*q+3*a)*.8)+1.5*sin(8*q+t)*sin(q);
    shell.lineTo(x,y);edge.lineTo(x,y);
  }
  shell.closePath();
  wash(shell,linear(-r*.68,-h,r*.05,21,[[0,lilac?'#eed2ffdb':'#adffffee'],[.18,lilac?'#b99affae':'#5ce6fad2'],
    [.44,lilac?'#986cf1ad':'#4ba6facb'],[.73,lilac?'#5145c4a9':'#5156cf97'],[.91,'#905ad992'],[1,'#fec5edaa']]));
  c.save();c.clip(shell);
  flare(45,-31,86,67,lilac?'253,147,200':'41,210,240',.61);
  flare(-4,-51,68,65,'39,54,160',.38);
  flare(-38,-h*.89,75,35,'221,255,255',.47);
  flare(14,7,101,26,'242,141,245',.53);
  // Four horseshoe gonads are visible through two translucent layers.
  c.save();c.translate(-7,-h*.59);c.rotate(-.38);c.scale(.85,.54);
  for(let j=0;j<4;j++){
    c.rotate(PI*.5);
    const horseshoe=trail(-6,-6);
    horseshoe.bezierCurveTo(-32,-15,-13,-39,4,-37);
    horseshoe.bezierCurveTo(15,-37,26,-14,6,-6);
    line(horseshoe,'#564bb028',10);
    line(horseshoe,lilac?'#ffdccc77':'#c8fcff61',6);
    line(horseshoe,'#faffff99',.72);
  }
  c.restore();
  // Meridional canals spread from the apex then branch towards the rim.
  for(let i=0;i<=24;i++){
    const q=i/24*PI, x=cos(q);
    const guide=trail(0,-h);
    let branch;
    for(let k=0;k<=32;k++){
      const u=k/32;
      const [sx,sy]=polar(q+.04*sin(9*u+t+i)*u*(1-u),u*1.57);
      guide.lineTo(sx,sy);
      if(k===22 && detail){
        branch=trail(sx,sy);
        branch.bezierCurveTo(sx+3,sy+11,r*cos(q-.05),-8,r*cos(q-.07),21);
      }
    }
    line(guide,i%3?'#c7f9ff4d':'#f9ffffaa',i%3?.39:1.07);
    if(branch)line(branch,'#e4ffff55',.53);
    if(i%6===2)line(guide,'#cafaff18',5.3);
    if(i%3===0)drop(x*r*.98,15*sin(q)-3,.82,1.25,'#fff6d3');
  }
  // A dusting of photophores, sampled in bell coordinates so they never
  // skate across the surface during a contraction.
  for(let j=0;j<(detail?323:69);j++){
    const u=seed(1300+j);
    const [x,y]=polar(PI*seed(j+918),(j%3?1.46-.44*u**1.5:.08+1.43*u)*1.01);
    const size=.22+seed(j+534)**4*1.12;
    drop(x,y,size,size*(.88+.25*sin(t*2+j)),j%11?'#dbffffb7':'#ffe5aacd');
  }
  const crescent=trail(-r*.873,-h*.31);
  crescent.bezierCurveTo(-r*.74,-h*.93,-17,-h*.979,17,-h*.94);
  crescent.bezierCurveTo(-32,-h*.84,-r*.61,-h*.76,-r*.873,-h*.31);
  wash(crescent,'#e1ffff85');
  c.restore();
  line(shell,lilac?'#dbacff9a':'#bfffffbd',1.1);
  c.save();c.shadowColor=lilac?'#ffb0cc':'#53ffff';c.shadowBlur=7;
  line(edge,lilac?'#ffe2f9':'#b2fdff',1.55);c.restore();
  for(let i=1;i<60;i++){
    const q=PI*i/60,x=r*cos(q), y=sin(q)*(18+1.6*sin(29*q+a));
    drop(x,y+1,.53+i%4*.12,i%5?1.2:2.3,i%5?'#dfffffdc':'#ffde93',.6*cos(q));
  }
}
function medusa(t,x,y,size,tilt,offset,cycles,lilac,opacity,detail){
  const a=t*cycles+offset;
  const pulse=.5+.5*cos(a+.45*sin(a));
  const r=103-14*pulse, h=76+15*pulse;
  c.save();
  c.translate(x+17*sin(t+offset),y+(23*sin(t+offset*.7)+6*sin(a+.5))*sqrt(size));
  c.rotate(tilt+.105*cos(t+offset)+.027*sin(a));
  c.scale(size,size);
  c.globalAlpha=opacity;
  flare(0,-25,193,172,lilac?'148,99,255':'28,156,255',.43);
  flare(-13,-26,142,112,lilac?'249,151,239':'61,233,255',.24);
  drop(0,0,r,18,'#2f3d7ec4');
  flare(0,4,114,36,lilac?'245,122,228':'94,222,255',.68);
  c.save();c.globalAlpha*=.58;
  for(let j=0;j<(detail?20:9);j++)tendrils(t,a,r,j,false,!lilac);
  c.restore();
  if(detail) {
    for(let j=0;j<4;j++)arm(t,a,j,123+61*seed(j+51)+11*sin(t+j),22-4*cos(j),!lilac);
  } else {
    for(let j=0;j<2;j++)arm(t,a,j+1,143+j*42,17,!lilac);
  }
  for(let j=20;j<(detail?33:25);j++)tendrils(t,a,r,j,true,!lilac);
  bell(t,a,r,h,lilac,detail);
  c.restore();
}
module.exports=function draw(context,t) {
  c=context;
  c.lineJoin=c.lineCap='round';
  sea(t);
  plankton(t,false);
  medusa(t,389,94,.33,.36,1.5,5,false,.30,false);
  medusa(t,465,559,.49,.35,4,4,true,.19,false);
  medusa(t,35,826,.33,-.3,2,5,false,.30,false);
  medusa(t,126,237,1.00,-.31,.4,4,true,.91,true);
  medusa(t,281,1015,1.61,.31,2.3,3,false,1,true);
  plankton(t,true);
};
