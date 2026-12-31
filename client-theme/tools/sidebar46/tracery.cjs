// 琉璃花影 · an enamelled rose window and anemones. Phase runs from 0 to 2π.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {PI,sin,cos,sqrt,floor,abs}=Math,T=PI*2;
let c,wall,glass,hammer,lower,beam;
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
function star(x,y,s,rot=0){
  c.save();c.translate(x,y);c.rotate(rot);c.scale(s,s);
  paint('M0 -1Q.07 -.05 .64 0Q.07 .04 0 1Q-.07 .04 -.64 0Q-.07 -.05 0 -1','#fff8d7');
  c.restore()
}
const black='#06051a',gold='#dc9a4b';
function gild(d,w=4){
  paint(d,null,black,w+2);paint(d,null,'#99582e',w);
  paint(d,null,'#ffe7a2',w*.65);if(w>=3.5)paint(d,null,'#180e1c',w*.37)
}
function bezel(r,w){
  disc(0,0,r,r,null,black,w+3);
  disc(0,0,r,r,null,grad(-r,-r,r,r,'#6f3928','#ffe190','#9b5936','#fff5ad','#c57a35'),w);
  disc(0,0,r,r,null,'#120d22',w*.52)
}
// Uneven rolled glass. Bake a normal field at three scales so the small
// ridges refract light while the dark lead joins keep their silhouettes.
function texture(){
  const w=640,h=640,p=createCanvas(w,h),g=p.getContext('2d'),a=g.createImageData(w,h);
  const seed=Float32Array.from({length:65536},(_,i)=>rand(i*8.14));
  function f(x,y){
    const u=floor(x),v=floor(y),i=(v*256+u)&65535,b=x-u,d=y-v;
    return (1-d)*(seed[i]*(1-b)+seed[(i+1)&65535]*b)+d*(seed[(i+256)&65535]*(1-b)+seed[(i+257)&65535]*b)
  }
  function height(x,y){
    const u=x+f(x/18,y/20)*6,v=y+f(x/16+51,y/23)*9;
    return f(u/3,v/4)*.53+f((u+v*.4)/7,v/8)*.78+f(u/17,v/14)+f(x,y)*.08
  }
  for(let y=0,k=0;y<h;y++)for(let x=0;x<w;x++,k+=4){
    const z=height(x,y)-height(x-.7,y-1),v=128+410*z;
    a.data[k]=v;a.data[k+1]=v;a.data[k+2]=v;a.data[k+3]=255
  }
  g.putImageData(a,0,0);return p
}
function backdrop(){
  box(0,0,480,1440,grad(0,0,0,1440,'#110c2b','#121340','#060a24','#0b1135','#101441'));
  glow(265,190,520,'#3049b198','#1d2aa255','#10104700');
  glow(-80,1380,470,'#365ad799','#11206600');
  for(let i=0;i<70;i++){
    const y=rand(i)*1600,x=rand(i+44)*650-190;
    c.save();c.translate(x,y);c.rotate(.46);
    const h=rand(i+4)*60+10;
    paint('M0 0Q-25 22 0 '+h+' Q18 21 0 0',grad(0,0,0,h,'#234bf100',i%4?'#466aff0e':'#811fd31c','#07136c00'));
    c.restore()
  }
  for(let i=0;i<33000;i++)box(480*rand(i),1440*rand(i*2.22),.6,1.6,i%2?'#00002530':'#586cb32c');
  for(let i=0;i<135;i++){
    const x=rand(i+347)*480,y=rand(i+390)*1440;
    disc(x,y,.3+rand(i),.5+rand(i),'#f4e6b270')
  }
  c.save();c.translate(255,246);glow(0,0,275,'#00000b','#000013ee','#070523cd','#03021200');c.restore()
}
function ribbon(){
  box(0,0,206,1060,grad(0,0,206,0,'#3871ff00','#76c9fe4f','#8d94ff00'));
  box(71,0,43,1060,grad(71,0,114,0,'#fff3c200','#fff3c23b','#fff3c200'));
  box(20,0,22,1060,grad(20,0,42,0,'#bbeaf000','#8a9dff2d','#bbeaf000'));
  c.globalCompositeOperation='destination-in';
  box(0,0,206,1060,grad(0,0,0,1060,'#fff0','#fff','#fff','#ffffff79','#ffffff14','#fff0'))
}
// Tear-shaped panes with thin solder seams inside a heavy six-petal frame.
function windowGlass(){
  c.translate(245,245);
  disc(0,0,235,235,'#071031');
  for(let k=0;k<36;k++){
    c.save();c.rotate(k*T/36);
    const b=k%3===0;
    paint('M-20 -229L20 -229L0 -201Z',grad(-20,-219,15,-209,...(b?['#40178f','#cd66fa','#7524d7']:['#1421a2','#418fff','#1644c5'])),black,2);
    paint('M0 -202L20 -229L36 -200Q24 -183 0 -202',grad(10,-203,27,-211,'#0b2186','#3157f5','#2532b2'),black,2);
    if(b)star(0,-219,6);c.restore()
  }
  disc(0,0,202,202,grad(5,-211,20,215,'#2b1484','#1424be','#27116c','#0f2b8b'));
  for(let i=0;i<6;i++){
    c.save();c.rotate(i*T/6);
    for(let j=-1;j<=1;j+=2){
      c.save();c.scale(j,1);
      paint('M0 -31Q81 -90 101 -175Q50 -168 0 -31',grad(70,-124,48,-140,'#2b139a','#7822c0','#443ddf'),black,2);
      paint('M93 -154Q99 -103 36 -84Q93 -103 93 -154', '#677bff',black,1.5);
      paint('M81 -137Q63 -109 84 -92Q117 -100 119 -148Q94 -138 81 -137',grad(85,-124,113,-108,'#2339ed','#9955e6','#350f84'),black,2);
      c.restore()
    }
    const d='M0 -28C-6 -62 -75 -98 -68 -143C-60 -219 60 -219 68 -143C75 -98 6 -62 0 -28Z';
    paint(d,grad(0,-180,3,-54,'#0b1661','#123199','#1220a4','#175cf3'),black,6);
    c.save();c.clip(new Path2D(d));
    for(let j=-1;j<=1;j+=2){
      c.save();c.scale(j,1);
      paint('M0 -56C0 -106 16 -198 75 -153Q67 -210 0 -211Z',grad(0,-195,28,-142,'#2120aa','#1c60fd','#2c167f'),black,2);
      paint('M0 -25Q14 -142 83 -125L70 -103Q28 -99 0 -25',grad(21,-95,49,-86,'#20119d','#498afc','#2136c5'),black,1.7);
      paint('M0 -56Q30 -136 74 -116L48 -65L0 -12',grad(13,-82,69,-77,'#5466ff','#251480'),black,1.8);
      paint('M0 -56Q19 -151 42 -167Q57 -139 0 -56',grad(0,-56,27,-165,'#030d48','#724dff','#101c56'),black,1.8);
      c.restore()
    }
    c.restore();
    gild(d,6);
    if(i%2===0){
      c.save();c.translate(0,-152);c.rotate(-.2);bud(0,0,1.14,0);c.restore();
      for(let j=-1;j<=1;j+=2){c.save();c.scale(j,1);leaf(0,-62,.62,.82,0);c.restore()}
    }
    c.restore()
  }
  bezel(232,6);bezel(203,5);bezel(62,6);
  for(let i=0;i<6;i++){
    c.save();c.rotate((i+.5)*T/6);
    gild('M0 -126Q8 -149 0 -199',2);
    bud(0,-170,.8,.22);
    disc(0,-199,5,5,'#632367','#f9bf5c',1.5);
    c.restore()
  }
  disc(0,0,59,59,'#061146');
  glow(3,13,53,'#3257df','#212698','#06114600');
  for(let i=0;i<50;i++){
    const a=i*11,r=53*rand(i)**.5;
    disc(r*sin(a),r*cos(a),.65,.65,'#fff3deab')
  }
  for(let i=0;i<36;i++){c.save();c.rotate(i*T/36);disc(0,55,1,1,'#ffd585');c.restore()}
  c.save();c.beginPath();c.arc(0,0,234,0,T);c.clip();
  c.globalCompositeOperation='overlay';c.globalAlpha=.78;c.drawImage(hammer,-240,-240,480,480);c.restore()
}
function bud(x,y,s,a){
  c.save();c.translate(x,y);c.rotate(a);c.scale(s,s);
  paint('M0 16Q-22 4 0 -25Q26 3 0 16',grad(-11,0,9,0,'#220938','#9d3da9','#ed64b1','#620957','#260d3d'),black,2.5);
  paint('M0 15Q-10 3 0 -24Q15 6 0 15',grad(-4,-21,4,12,'#f77fdf','#9b228e','#290735'),black,1.3);
  paint('M0 -20Q-10 -5 -3 8',null,'#fcd5ec',.8);
  paint('M-8 11Q0 14 9 11Q6 17 1 20L0 33L-2 18Z',gold,black,.9);
  c.restore()
}
function leaf(x,y,s,a,t){
  c.save();c.translate(x,y);c.rotate(a-.1*sin(t));c.scale(s*(1+.05*cos(t)),abs(s)*(1+.09*sin(t)));
  const d='M0 0C-8 -64 10 -105 59 -123C33 -98 54 -60 0 0Z';
  paint(d,grad(5,-100,44,-79,'#2830ac','#73beff','#274ed9','#0e206b'),black,4.5);
  paint(d,null,'#e4a95d',1.3);
  paint('M0 0Q12 -91 59 -123Q19 -88 0 0',grad(8,-42,45,-118,'#100d3e','#7db5fb','#fdefcd'),black,1);
  paint('M5 -44Q12 -89 48 -117Q10 -86 5 -44','#98c4ff');
  paint('M12 -24Q17 -43 35 -65M17 -54Q24 -78 47 -94M5 -34Q3 -56 10 -77',null,'#002564',1.3);
  c.restore()
}
function flower(x,y,s,a,t){
  c.save();c.translate(x,y);c.rotate(a+.04*cos(t));c.scale(s,s*.87);
  for(let i=0;i<7;i++){
    c.save();c.rotate(i*T/7);c.scale(1+.08*sin(i*20),.86+.16*rand(i+9)+.08*sin(t+3*i));
    const d='M0 5C-20 -10 -50 -32 -28 -57Q-20 -68 -10 -64Q7 -80 21 -65C45 -63 45 -22 0 5';
    paint(d,grad(-30,-47,29,-42,...(i%2===0?['#680419','#f01034','#cd022b','#5e0320']:['#2c0018','#780625','#cc0428','#57031e'])),black,4);
    paint(d,null,'#eaa361',.95);
    paint('M0 3Q-11 -48 -10 -64M-12 -12Q-27 -44 -20 -57M10 -7Q28 -36 21 -65M-2 -30Q-1 -55 9 -69',null,'#38061ab8',1.4);
    paint('M-24 -56Q-16 -65 -9 -62Q5 -75 15 -65',null,'#ff8c86',1.3);
    for(let k=0;k<13;k++){
      const u=rand(k+17*i)*38-19,v=rand(k+4)*29+23;
      disc(u,-v,.8,1.5,'#ff749744')
    }
    c.restore()
  }
  glow(0,0,47,'#120017','#200422c0','#40001800');
  for(let i=0;i<18;i++){
    c.save();c.rotate(i*T/18);const u=18+5*rand(i*34);
    disc(0,-u,3.3,8,'#07072b','#ffd68d',1.2);disc(1,-u-6,1,1.4,'#fff9db');c.restore()
  }
  disc(0,1,14,14,'#050521','#ffc566',1.7);
  glow(-4,-4,10,'#4b79f8','#142370','#150d3000');
  for(let i=0;i<4;i++)paint('M-9 5Q-2 '+(i*3-10)+' 10 2',null,'#344299',.9);
  c.restore()
}
function moon(t){
  c.save();c.translate(-5+10*sin(t),3+5*cos(t));c.rotate(-.42+.23*cos(t));
  glow(0,0,56,'#ffe27791','#fff7c124','#ffd78800');
  const d='M13 -34C-34 -41 -53 15 -17 32C1 42 26 34 35 10C3 33 -27 -10 13 -34';
  paint(d,grad(-25,30,19,-30,'#bd5e19','#ffbc3a','#fffcd1','#ffe589'),black,2.9);
  paint(d,null,'#fff3a2',1.4);c.clip(new Path2D(d));
  for(let i=0;i<150;i++){
    const x=rand(i*17)*66-36,y=rand(i*37)*74-37;
    disc(x,y,.3+rand(i),1.2,i%3?'#fff5adab':'#c4812f96')
  }
  c.restore();
  star(19+8*sin(t),-13+5*cos(t),10+4*sin(2*t),.14);
  star(7+6*sin(t),-29+4*cos(t),4+cos(t))
}
function vines(t){
  c.save();
  c.globalAlpha=.72;
  gild('M500 197C399 313 482 371 481 427C475 529 404 484 435 602C449 656 484 666 498 713',2.7);
  gild('M-10 270C102 333 -13 433 42 467C139 533 -32 575 13 720C33 781 53 761 -7 832',2.6);
  gild('M65 538Q43 529 29 495Q15 461 -7 454M35 581Q53 567 63 583Q77 609 57 611',1.8);
  gild('M478 454Q451 426 460 407Q470 387 486 382M434 592Q425 551 449 542Q470 531 467 559',1.9);
  leaf(26,419,.73,.15,t+2);leaf(34,502,-.52,-.21,t+4);bud(66,501,.94,-.36+.08*sin(t));
  leaf(456,478,-.74,-.23,t);bud(453,436,.56,-2.92+.07*cos(t));
  leaf(431,554,.58,.38,t+.4);leaf(450,640,-.55,.19,t);
  leaf(14,720,.64,.25,t+3);leaf(4,680,-.47,-.15,t+1.4);
  leaf(446,637,.46,.54,t+2.3);bud(62,605,.59,-2.91+.11*cos(t));
  bud(468,559,.6,2.9+.1*sin(t));
  c.restore();
  gild('M-26 1053C85 1114 -29 1247 47 1285C128 1325 140 1086 269 1161C312 1185 261 1258 223 1204',3);
  gild('M514 932C381 977 533 1129 398 1224C271 1312 232 1238 190 1399Q171 1461 100 1477',4);
  gild('M454 1134C445 1074 366 1104 365 1013M454 1085Q393 1064 435 968C470 887 383 954 406 972',2.6);
  gild('M99 1267C69 1222 112 1151 72 1104Q46 1069 39 1107M192 1401Q194 1371 246 1350Q282 1329 285 1213Q287 1166 330 1179',2.6);
  gild('M290 1284C304 1227 379 1179 386 1260C392 1311 441 1340 462 1297',2.6);
  gild('M-20 1390C53 1301 124 1337 221 1398C393 1507 492 1348 396 1299Q352 1272 337 1300',4);
  leaf(27,1220,.8,.32,t);leaf(94,1242,-.9,.04,t+2);
  leaf(118,1245,1.18,.48,t+1.3);leaf(259,1288,.76,.57,t+1);
  leaf(170,1370,.95,.39,t-1);leaf(256,1436,1.23,.3,t+1.1);
  leaf(189,1408,-1.49,-.91,t+1.6);leaf(215,1404,1.76,1.13,t+2.1);
  leaf(196,1384,-.79,-.19,t+1);leaf(278,1260,.98,-.13,t+2);
  leaf(80,1120,.85,.01,t+1.2);leaf(40,1350,-1.31,.07,t);
  leaf(34,1125,.56,-.18,t+2.5);leaf(457,1085,.8,-.25,t+1);
  bud(408,976,.69,2.71+.11*cos(t));
  leaf(452,1150,-1.1,-.01,t);leaf(453,1047,-.87,-.65,t+2);
  leaf(352,1246,-1.29,-.65,t+3);leaf(455,1394,-1.04,.48,t+1.3);
  bud(222,1214,1.26,-2.65+.12*sin(t));bud(325,1301,1.18,-1.91+.13*cos(t));
  bud(367,1027,1.04,-.63+.14*sin(t+1));bud(41,1107,.75,3+.1*sin(t));
  bud(326,1179,.74,1.19+.12*cos(t));
  flower(78,1294,1.38,.25,t);flower(411,1185,.93,-.32,t+1.2)
}
module.exports=(ctx,t)=>{
  t%=T;c=ctx;
  if(!wall){
    hammer=texture();wall=layer(480,1440,backdrop);glass=layer(490,490,windowGlass);
    beam=layer(206,1060,ribbon);
    lower=layer(480,480,()=>{
      c.drawImage(hammer,0,0,480,480);c.globalCompositeOperation='destination-in';
      box(0,0,480,480,grad(0,0,0,170,'#fff0','#fff'))
    })
  }
  c.drawImage(wall,0,0,480,1440);c.drawImage(glass,10,1,490,490);
  c.save();c.translate(255,246);moon(t);
  for(let j=0;j<3;j++){
    c.save();c.rotate(T*(2*j+1)/6);
    leaf(0,-64,.93,.33,t+j);leaf(7,-76,-.79,.16,t+4+j);
    flower(0,-139,.83,j*.43,t+j*2);c.restore()
  }
  c.restore();vines(t);
  c.save();c.globalCompositeOperation='overlay';c.globalAlpha=.46;
  c.drawImage(hammer,0,0,480,480);c.drawImage(lower,0,960,480,480);c.restore();
  c.save();c.globalCompositeOperation='screen';
  const x=270+368*sin(t-.76);
  c.save();c.translate(240,223);c.rotate(.46);
  c.drawImage(beam,x-340,-396,206,1060);
  c.restore();
  glow(232+206*cos(t),220+163*sin(t),139,'#279aff71','#187aff30','#458cff00');
  glow(153+126*sin(t),1270+72*cos(t),132,'#4486fc59','#204ddd00');
  for(let i=0;i<22;i++){
    const a=T*rand(i+27),r=61+172*rand(i*7),k=.5+.5*cos(2*t+a*11);
    const x=255+r*cos(a),y=246+r*sin(a);
    star(x,y,k*k*10+.01,.5*sin(t+i));glow(x,y,17*k+.1,'#ffca8c83','#f6995100')
  }
  for(let i=0;i<36;i++){
    const x=rand(i*4)*480+18*cos(t+i),y=560+rand(i+33)*890+43*sin(t+i),s=.5+.5*cos(t*2+i);
    star(x,y,s*s*(y<980?2.5:6)+.02,.15)
  }
  c.restore()
}
