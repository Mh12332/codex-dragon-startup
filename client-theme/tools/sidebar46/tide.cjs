// Gilded waves. Each contour is an offset trochoid with phase varying by depth.
const {PI,cos,sin,pow}=Math,turn=2*PI;
function hash(n){let v=sin(n*24.231+746.3)*4634.443;return v-Math.floor(v);}
function ramp(g,...steps){for(const [offset,col] of steps)g.addColorStop(offset,col);return g;}
module.exports=function tide(c,t){
 t%=turn;
 const grad=(x,y,x1,y1,...s)=>ramp(c.createLinearGradient(x,y,x1,y1),...s);
 const area=(x,y,r,s,fill)=>{c.fillStyle=fill;c.beginPath();c.ellipse(x,y,r,s,0,0,turn);c.fill()};
 const disk=(x,y,r,color)=>area(x,y,r,r,color);
 const gold=grad(0,0,480,0,[0,'#e89e53'],[.35+.20*sin(t),'#fff4b4'],[.63+.2*sin(t),'#c78236'],[1,'#ffd893']);
 c.fillStyle=grad(0,0,0,1440,[0,'#4b1d36'],[.142,'#c15b49'],[.238,'#70303e'],[.38,'#381832'],[.64,'#25182f'],[1,'#652742']);
 c.fillRect(0,0,480,1440);
 const x=292+8*sin(t),y=247+12*cos(t);
 disk(x,y,290,ramp(c.createRadialGradient(x,y,20,x,y,290),[0,'#ffd2789a'],[1,'#ec635100']));
 const sun=grad(0,y-115,0,y+116,[0,'#fff5c4'],[.45,'#ffd87d'],[1,'#f6954a']);
 disk(x,y,101,sun);
 for(let i=0;i<3;i++){
  c.beginPath();c.arc(x,y,113+i*8+sin(t)*1.8,0,turn);
  c.lineWidth=i?.47:1.8;c.strokeStyle=gold;c.stroke();
 }
 // Low moving bands of stylised trailing cloud.
 for(let k=0;k<8;k++){
   const px=(k%2?456:12)+57*sin(k+t)+34*cos(k*43+t);
   const py=85+37*k+13*cos(t+k*2.4);
   const w=80+hash(186*k+3)*110;
   for(let j=0;j<5;j++){
    c.globalAlpha=.5+j*.1;
    const qx=px+41*sin(1.3*j+k),qy=py+j*4,r=w*(.7+hash(90+j*k+2)*.48);
    area(qx,qy,r,j==2?2.4:.94,j===2?'#8b3c45':gold);
   }
 }
 c.globalAlpha=1;
 const water=329;
 c.fillStyle=grad(0,water,0,809,[0,'#833441'],[.17,'#65253e'],[.6,'#381832'],[1,'#2c192f']);
 c.fillRect(0,water,480,1150);
 c.fillStyle=gold;c.fillRect(0,water,480,1.5);
 // Broken light reflected on the water, deliberately sparse behind the list.
 for(let i=1;i<165;i++){
   const v=i/165, px=x+sin(t*2+7*v+44*i)*(28+61*v)+47*cos(i+9*t/3)*v;
   const py=water+5+v*v*300+2.1*sin(51*i+2*t);
   const r=(13+51*hash(i+53))*(1-v*.6);
   c.globalAlpha=(1-v)*(.26+.24*sin(i*7+3*t)+.34*hash(i+66));
   area(px,py,r,.42+.94*hash(i-20),gold);
 }
 for(let j=0;j<180;j++){
   c.globalAlpha=.08+.15*hash(j+97);
   area(520*hash(702+j)+12*cos(t+j),341+266*hash(j+61),9+50*hash(12+j),.46,gold);
 }
 c.globalAlpha=1;
 function wave(band,base,dy,swing,front,back,spacing){
   const dir=band%2===0?1:-1;
   const phase=dir*t+band*2;
   const silhouette=(delta)=>{
    c.beginPath();
    let amp=1-delta*.0024;
    for(let px=-118;px<608;px+=3){
     const a=px/97+band*1.2+.32*sin(phase)-delta*.005;
     const b=px/41+band*3.3+.76*cos(phase)+delta*.004;
     const y=base+delta+dy*cos(phase+.6)+swing*amp*(.72*cos(a)+.29*cos(b)+.095*sin(2*b+.14*cos(phase)));
     const x=px+swing*amp*(.49*sin(a)+.196*sin(b));
     c.lineTo(x,y);
    }
   };
   silhouette(0);c.lineTo(720,1560);c.lineTo(-170,1560);c.closePath();
   c.fillStyle=grad(0,base-swing*.75,0,base+146,[0,front],[1,back]);c.fill();
   for(let k=0;k<28;k++){
     const deep=k*spacing;
     silhouette(deep);c.lineWidth=k===0?2.75:k%5===1?1.4:.78;
     c.globalAlpha=(1-k/29)*(k===0?.98:k%5===1?.75:.42);
     c.strokeStyle=gold;c.stroke();
   }
   c.globalAlpha=1;
 }
 wave(0,986,14,56,'#854048','#341634',7);
 wave(1,1069,23,95,'#c05441','#481e37',6);
 wave(2,1170,27,102,'#783448','#23192d',8);
 wave(3,1264,17,118,'#c75437','#5e1d30',7);
 wave(4,1358,22,104,'#602342','#30192b',6);
 for(let i=0;i<272;i++){
   const high=i<144;
   const px=hash(i+421)*522-21+18*cos(t+i*.43), py=(high?8:962)+hash(i-791)*(high?295:431)+19*sin(i+t);
   const r=.36+pow(hash(i+52),4)*2.7;
   c.globalAlpha=.34+.27*cos((1+i%3)*t+23*i);
   c.save();c.translate(px,py);c.rotate(i*.31+.72*sin(t));c.fillStyle=gold;c.fillRect(-r,-r*.7,r*2,r*1.4);c.restore();
 }
 c.globalAlpha=1;
};