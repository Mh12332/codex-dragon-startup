// A curtain of parallel luminous filaments, an inclined planet and its travelling moons.
const {PI,sin,cos,abs,pow}=Math, tau=2*PI;
const rnd=i=>{let v=sin(i*45.139+8.27)*41978.21;return v-Math.floor(v)};
module.exports=function halo(c,t){
 t=t%tau;
 const grad=(g,...stops)=>{for(const [u,s] of stops)g.addColorStop(u,s);return g};
 const disk=(x,y,r,color)=>{c.beginPath();c.arc(x,y,r,0,tau);c.fillStyle=color;c.fill()};
 const glow=(x,y,r,color)=>disk(x,y,r,grad(c.createRadialGradient(x,y,0,x,y,r),[0,color],[1,color.slice(0,7)+'00']));
 c.fillStyle=grad(c.createLinearGradient(160,0,370,1450),[0,'#162055'],[.26,'#1a3564'],[.54,'#100f2a'],[.75,'#1d1644'],[1,'#39317c']);
 c.fillRect(0,0,480,1440);
 c.globalCompositeOperation='screen';
 glow(79,190+25*cos(t),325,'#0a9e9660');
 glow(418,58,340,'#674fe555');
 for(let i=0;i<540;i++){
   let x=rnd(i+12)*485,y=rnd(i+970)*1450;
   const a=.4+.27*cos(t*(1+i%3)+13*i);
   c.globalAlpha=a*(y>470&&y<900?.4:1);
   const r=.25+1.3*pow(rnd(i+11),5);
   disk(x,y,r,i%8===0?'#ffffc2':'#a4dfff');
   if(i%18===1){glow(x,y,r*8,'#6b9bfb9c');c.fillStyle='#dafaff';c.fillRect(x-.4,y-r*3,.8,r*6);c.fillRect(x-r*2,y-.3,r*4,.6);}
 }
 c.save();
 c.transform(1,0,-.24,1,40,0);
 for(let j=0;j<3;j++){
  let palette=j===0?['#a8baff','#7352ff']:j===1?['#77ffd9','#17aecb']:['#b8fff2','#618de7'];
  const curtain=x=>148+j*68+.24*x+56*sin(x/97-1.6+.67*sin(t+j*.41)+j*.7)+
    24*sin(x/51+.56*cos(t*2+j*.42)+j*.46)+15*sin(t+j*1.9)+7*cos(x/27+sin(t)+j*.6);
  const veil=grad(c.createLinearGradient(0,-315,0,10),[0,palette[1]+'00'],[.62,palette[1]+'53'],[.93,palette[0]+'ad'],[.98,palette[0]+'bd'],[1,palette[0]+'00']);
  for(let x=-120;x<620;x+=1){
    let amp=.46+.27*sin(x/65-t+j*1.9)+.13*cos(x/15+sin(t))+ .065*sin(x/3.1-.9*sin(2*t))+.08*rnd(x+12*j);
    c.globalAlpha=Math.min(1,Math.max(.02,amp*((j===2)?.59:1.05)));
    c.save();c.translate(x,curtain(x));
    c.scale(1,.83+.25*sin(x/103+t)+.08*rnd(x+541));
    c.fillStyle=veil;c.fillRect(0,-315,1.4,325);c.restore();
  }
 }
 c.restore();
 c.globalAlpha=1;
 const px=235+6*cos(t),py=1100+21*sin(t);
 glow(px,py,315,'#5468d970');
 glow(px+82,py-76,168,'#58ccdf95');
 c.globalCompositeOperation='source-over';
 c.save();c.translate(px,py);c.rotate(-.36+.04*cos(t));
 // Render back rings behind the globe, the near arcs in front.
 function bands(front){
  for(let k=0;k<74;k++){
   const r=146+k*.99;
   if((k>28&&k<35)||k===60||k===61)continue;
   c.beginPath();c.ellipse(0,0,r,r*.238,0,front?0:PI,front?PI:tau);
   c.lineWidth=(k%9===0?1.9:.97);
   c.globalAlpha=(.22+.72*rnd(k+81))*(front?1:.53);
   c.strokeStyle=k%11===0?'#fff1cb':(k<30?'#a0d3fc':'#ae99ef');c.stroke();
  }
  c.globalAlpha=1;
 }
 function moon(front){
   for(let i=0;i<3;i++){
     const u=t*(1+i%2)+i*2.12+.64,r=232+24*i;
     if((sin(u)>0)!==front)continue;
     const x=cos(u)*r,y=sin(u)*.238*r,s=i===0?9:i===1?4:6;
     glow(x,y,s*3,'#d1faff80');disk(x,y,s,grad(c.createLinearGradient(x,y-s,x-s*.5,y+s),[0,'#fff8d7'],[.6,'#98c9fa'],[1,'#6361af']));
   }
 }
 bands(false);moon(false);
 c.save();
 const r=113;
 disk(0,0,r,grad(c.createLinearGradient(83,-80,-76,96),[0,'#ccfff6'],[.07,'#51caca'],[.31,'#477dc1'],[.56,'#38467e'],[1,'#242747']));
 c.clip();
 for(let j=-110;j<120;j+=1.65){
   c.globalAlpha=.035+.24*rnd(j);c.strokeStyle=sin(j*.105)>0?'#b2f2ff':'#1d1f62';c.lineWidth=.6+2*rnd(j+49);
   c.beginPath();
   for(let x=-114;x<=115;x+=4)c.lineTo(x,j+16*cos(x/98)+.9*sin(x/18+2*t+j*.19)+2*sin(x/37+t+j*.06));
   c.stroke();
 }
 c.globalAlpha=1;
 c.fillStyle=grad(c.createRadialGradient(-71,53,32,-64,58,189),[0,'#111537f5'],[.47,'#141839eb'],[.8,'#3943874d'],[1,'#9adaff00']);c.fillRect(-118,-118,236,236);
 c.restore();
 c.beginPath();c.arc(0,0,r,0,tau);c.strokeStyle=grad(c.createLinearGradient(-66,49,84,-61),[0,'#8e90e057'],[1,'#befff9']);c.lineWidth=1.4;c.stroke();
 bands(true);moon(true);
 c.restore();
 // Silhouettes along the very bottom leave the project list quiet.
 for(let j=0;j<3;j++){
  c.beginPath();c.moveTo(0,1440);
  for(let x=0;x<=480;x+=2)c.lineTo(x,1334+39*j+sin(x/74+j*1.71)*26+13*sin(x/23+.7*j)+7*cos(x/13)+4*rnd(x+j));
  c.lineTo(480,1440);c.closePath();c.fillStyle=['#34356d','#202552','#111837'][j];c.fill();
 }
};