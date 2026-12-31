// 日月交辉. Two spot-colour prints in counterpoint, sharing Luna & Sol's inks.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {PI,cos,sin,abs}=Math,T=2*PI,N='#231942',V='#443477',C='#fff0cd',Y='#ffce2a',R='#fc421c',P='#c0a6dc';
let g,back;
function rnd(i){const r=sin(i*33.464+1.76)*9265;return r-Math.floor(r)}
function fill(p,color,w=0){
 if(typeof p==='string')p=new Path2D(p);
 if(w){g.lineWidth=w;g.strokeStyle=color;g.stroke(p)}else{g.fillStyle=color;g.fill(p)}
}
function disk(x,y,r,color,w=0){
 const a=new Path2D();a.arc(x,y,r,0,T);fill(a,color,w)
}
function spark(x,y,b,col){
 g.save();g.translate(x,y);g.scale(b,b);
 fill('M-1 0 Q-.04 -.08 0 -1.42 Q.07 -.05 1 0 Q.04 .07 0 1.4 Q-.08 .05 -1 0Z',col);g.restore();
}
function print(x,y,rad,col){
 for(let j=-rad;j<=rad;j+=6){
  for(let i=-rad+((j+rad)%12===0?3:0);i<=rad;i+=6){
    if(i*i+j*j>=rad*rad)continue;
    g.beginPath();g.arc(x+i,y+j,.38+(j+rad)/rad*.96,0,T);g.fillStyle=col;g.fill();
  }
 }
}
function plate(){
 const grad=g.createLinearGradient(0,0,0,1440);
 ['#34225b','#21173e','#191632','#2c1b4a','#3f2355'].forEach((c,i)=>grad.addColorStop(i/4,c));
 g.fillStyle=grad;g.fillRect(0,0,480,1440);
 for(let i=0;i<7800;i++){
   g.fillStyle=i%2?'#10062142':'#c6a8fa17';
   g.fillRect(480*rnd(i),1440*rnd(i+62),1.45,.81);
 }
 for(let i=0;i<158;i++){
   const x=rnd(i)*480,y=rnd(i+168)*1440;
   disk(x,y,.3+1.7*rnd(i*5),y>346&&y<820?'#9489a84c':i%4?C:Y)
 }
 // Screen-printed fans behind the twin seals.
 for(let i=0;i<68;i++){
   const a=i*T/68;
   g.save();g.translate(268,1100);g.rotate(a);
   fill('M0 -200L-9 -347L3 -347Z',i%2?'#b482a521':'#b082da17');g.restore()
 }
 for(let i=0;i<4;i++)disk(247,1089,199+i*16,i%2?'#ffcb5856':'#f5e7ca8f',i===1?2.3:1);
 for(let i=0;i<3;i++){
   disk(240,-142,272+i*23,i===1?P:C,i===0?3:1.2)
 }
 for(let i=-4;i<=4;i++){
   const a=i*.186,x=240+sin(a)*296,y=-142+cos(a)*296;
   disk(x,y,9,N);disk(x,y,6,i%2?Y:C)
 }
}
function knot(x,y,r,t){
 g.save();g.translate(x,y);g.rotate(.1*sin(t));g.scale(r,r);
 for(const [color,width]of[[N,12],[C,6],[N,1.45]]){
  for(let i=0;i<6;i++){
   fill('M-23 -2 C -58 -40 -8 -71 9 -33 Q 21 -9 27 4',color,width);g.rotate(PI/3)
  }
 }
 disk(0,0,16,Y);disk(0,0,11,N);spark(0,0,7,C);g.restore()
}
function scroll(x,y,size,dir,t){
 g.save();g.translate(x,y);g.scale(size*dir,size);g.rotate(sin(t)*.048);
 const shape='M-226 96 Q-108 28 -77 16 C-95 -71 58 -94 51 -1 C47 45 -31 39 -19 -3 C-10 -23 14 -13 6 0 C 42 -24 -22 -51 -31 -8 C-39 46 45 74 80 20 C103 -17 178 1 227 50 L300 240 L-235 240Z';
 fill(shape,N,8);fill(shape,C);fill('M-129 90 Q-34 34 -6 56 Q48 81 98 33 Q139 0 242 79 L270 184 L-162 168Z',P);
 fill('M-129 90 Q-34 34 -6 56 Q48 81 98 33 Q139 0 242 79',N,3.6);
 fill('M-64 6 C -54 -43 5 -60 28 -22',N,2.2);
 for(let i=0;i<3;i++)fill('M-138 '+(105+i*13)+' C-25 '+(56+i*12)+' 30 '+(104+i*13)+' 122 '+(51+i*14),N,1.9);
 g.restore()
}
function ribbon(t,y,color){
 g.save();g.translate(0,y);
 const p=34*sin(t),w=20*cos(t);
 const d='M-40 61 C 122 '+(p-83)+' 268 '+(p+144)+' 533 '+(-46+w)+' C266 '+(p+226)+' 102 '+(p-99)+' -40 130 Z';
 fill(d,N,8);fill(d,color);
 fill('M-40 98 C110 '+(p-90)+' 249 '+(p+196)+' 530 '+(-45+w),N,2.8);
 g.restore();
}
module.exports=(ctx,t)=>{
 t%=T;g=ctx;
 if(!back){back=createCanvas(960,2880);g=back.getContext('2d');g.scale(2,2);plate();g=ctx}
 g.drawImage(back,0,0,480,1440);
 for(let i=0;i<29;i++){
   const x=rnd(i+21)*470,y=i%2?190+rnd(i)*200:745+rnd(i)*550;
   spark(x,y,(2+9*rnd(8*i))*(.62+.36*sin(t*2+i*33)),i%4?C:Y)
 }
 // Celestial drapery and a hanging knot, gently driven by the two tides.
 for(let i=0;i<7;i++){
   const x=45+65*i,h=90+36*sin(i*4),y=33+95*sin((i+.15)/6.3*PI);
   g.save();g.translate(x,y);g.rotate(.095*sin(t+i*.71));fill('M0 0 L0 '+h,'#ffeece92',1.15);
   if(i===3){knot(0,h,.85,t);fill('M0 '+(h+35)+' l0 62',C,1.2);spark(0,h+105,13,Y)}
   else {disk(0,h-13,3.6,i%2?R:Y);spark(0,h,7+5*rnd(i),C)}
   g.restore()
 }
 const x=289+38*cos(t),y=1060-32*sin(t);
 g.save();g.translate(x,y);g.rotate(t/4);
 for(let j=0;j<48;j++){
   fill('M-2 -143 L0 '+(j%4?-155:-185)+' L2 -143Z',j%4?Y:C);g.rotate(T/48)
 }
 g.restore();
 disk(x,y,136,N);disk(x,y,133,R);print(x,y,129,'#ffe67c63');
 disk(x,y,118,Y,1.5);disk(x,y,113,'#ffe7a4',.8);
 for(let i=0;i<50;i++){
   const a=T*i/50+t;disk(x+cos(a)*116,y+sin(a)*116,i%5?1.45:3.3,Y)
 }
 spark(x+45*cos(t),y-42,28,Y);
 const mx=186-24*cos(t),my=1077+27*sin(t);
 g.save();g.translate(mx,my);g.rotate(.14*sin(t)+.15);
 const moon='M24 -154 A156 156 0 1 0 123 96 A145 145 0 0 1 24 -154Z';
 fill(moon,N,9);fill(moon,C);g.save();g.clip(new Path2D(moon));print(0,0,154,'#9377b699');g.restore();
 fill('M-18 -139 Q-165 -91 -131 46',N,2);
 spark(49,-22,35,C);spark(11,38,12,Y);g.restore();
 for(let i=0;i<6;i++){
   const a=t+T*i/6;disk(247+232*cos(a),1089+232*sin(a),4.8,N);disk(247+232*cos(a),1089+232*sin(a),3.5,C)
 }
 ribbon(t,1184,Y);ribbon(t+3,1251,R);
 scroll(35+18*sin(t),1296,1.37,1,t);scroll(406+15*cos(t),1272,1.02,-1,t+3);
 scroll(231+18*cos(t),1380,1.32,1,t+1);
 ribbon(t+1.8,1370,Y);
};
