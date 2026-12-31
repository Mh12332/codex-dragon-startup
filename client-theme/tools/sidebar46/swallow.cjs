// 墨燕穿云. Paper, distemper and a fork-tailed swallow banking over the ink pool.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {PI,cos,sin,abs,floor}=Math,T=2*PI;
let g,back;
const noise=i=>{const x=sin(i*7.393+18.42)*93241;return x-floor(x)};
function ink(path,col,w=0){
  const p=new Path2D(path);
  if(w){g.strokeStyle=col;g.lineWidth=w;g.stroke(p)}else{g.fillStyle=col;g.fill(p)}
}
function oval(x,y,a,b,col,w=0){
  g.beginPath();g.ellipse(x,y,a,b,0,0,T);
  if(w){g.strokeStyle=col;g.lineWidth=w;g.stroke()}else{g.fillStyle=col;g.fill()}
}
function grad(a,b,c,d,...cols){
  const f=g.createLinearGradient(a,b,c,d);
  cols.forEach((s,i)=>f.addColorStop(i/(cols.length-1),s));return f
}
function paper(){
  g.fillStyle=grad(0,0,0,1440,'#ebd4b1','#fff0ce','#ecead9','#dae4d9','#75aba8');
  g.fillRect(0,0,480,1440);
  oval(296,227,153,153,grad(240,80,345,382,'#106466','#3e9e99','#dce2ce'));
  for(let i=0;i<290;i++){
    const r=145+noise(i)*9,a=T*noise(i+8);
    g.beginPath();g.arc(296,227,r,a,a+.018+noise(i+1)*.66);
    g.strokeStyle=i%3?'#edf2d880':'#12353550';g.lineWidth=noise(4*i)*1.1;g.stroke();
  }
  oval(296,227,160,160,'#a57539',1.5);
  oval(296,227,164,164,'#fff2c9',2);
  for(let j=0;j<5;j++){
    const y=870+j*104;
    const ridge=(x)=>y+(j%2?x/2:(480-x)/2)+34*sin(x/55+j*4)+13*sin(x/24+j)+4*sin(x/7)+2*cos(x/2.9);
    for(let i=0;i<7;i++){
      g.beginPath();g.moveTo(0,1440);
      for(let x=0;x<=480;x+=2)g.lineTo(x,ridge(x)+i*3+noise(i*2+x*31)*15);
      g.lineTo(480,1440);g.closePath();g.fillStyle=grad(0,y+15,0,y+220,'#0c41451c','#54898606','#f3eadc00');g.fill();
    }
  }
  for(let i=0;i<36000;i++){
    const x=noise(i)*480,y=noise(i+27003)*1440;
    g.fillStyle=i%2?'#38271713':'#fffdf32f';g.fillRect(x,y,noise(i*141)*2.2+.2,.65);
  }
  ink('M -10 162 Q 97 -52 362 -49 Q 87 -36 -10 184 Z','#103039');
  for(let i=0;i<55;i++){
    const p=noise(30*i);
    g.beginPath();g.moveTo(-4,107+p*90);g.quadraticCurveTo(55,29+p*32,130+p*168,-8);
    g.lineWidth=noise(i)*2+.3;g.strokeStyle='#26383aad';g.stroke();
  }
  for(let i=0;i<76;i++){
    const x=noise(i+2)*215,y=100-x*.6+noise(i*17)*noise(i*29)*83;
    oval(x,y,noise(i)*2+.2,noise(i)*3+.2,i%4?'#0d3339a8':'#bc8843');
  }
  ink('M -20 1440 L-20 1335 Q 112 1394 466 1242 Q 301 1320 280 1354 Q 369 1349 490 1261 L490 1440Z','#123538');
  for(let i=0;i<65;i++){
    const x=noise(i*19)*370,y=1380-(x*x)/1490+noise(i+5)*60;
    g.beginPath();g.moveTo(x,y);g.quadraticCurveTo(x+70,y-15,x+156,y-82);
    g.lineWidth=.4+noise(i)*3;g.strokeStyle=i%4?'#132d33c9':'#f2d99ba0';g.stroke();
  }
}
function bamboo(x,y,angle,len,thick,t){
  g.save();g.translate(x,y);g.rotate(angle+.028*sin(t));
  const col=grad(-20,0,18,0,'#123031','#164340','#0c262c');
  for(let j=0;j<4;j++){
    const h=len*(1-j*.075),w=thick*(1-j*.17);
    g.rotate(.042*sin(t+j*.58));
    g.beginPath();g.moveTo(-w,0);g.quadraticCurveTo(-w*.46,-h/2,-w*.85,-h);
    g.lineTo(w*.8,-h);g.quadraticCurveTo(w*.39,-h/2,w,0);g.fillStyle=col;g.fill();
    g.translate(0,-h-2);oval(0,0,w*1.3,3.1,'#11262e');oval(3,-3,w*.79,1.2,'#c1b984');
    for(let i=0;i<2;i++){
      g.save();g.rotate((i===0?-1:1)*(.9+.26*sin(j+i+5))+.1*sin(t*2+i));
      const n=70+20*cos(j*3);
      g.beginPath();g.moveTo(0,0);g.quadraticCurveTo(-8,-28,0,-n);g.strokeStyle=col;g.lineWidth=2;g.stroke();
      for(let k=1;k<5;k++){
        g.save();g.translate(-2,-n*k/5);g.rotate((k%2?1:-1)*(.5+.25*sin(i*2+j+k))+.18*sin(t*2+k*.7+j));
        g.scale(.77+.25*cos(7*j+k),.71+.35*sin(j*3+k));
        ink('M0 0 Q-17 -39 15 -107 Q 6 -65 5 -42 Q 4 -14 0 0Z',k%3?'#103839ed':'#165656b5');g.restore()
      }
      g.restore();
    }
  }
  g.restore();
}
function swallow(x,y,a,size,t){
  g.save();g.translate(x,y);g.rotate(a);g.scale(size,size);
  const dark='#14232a',flap=sin(t),flex=sin(t-.62);
  // The foreshortened wing passes behind the breast. Primaries lag the wrist.
  for(const sign of [1,-1]){
    g.save();g.translate(0,sign*5);
    g.scale(sign===1?.83:1,sign*(.82+.21*flap*sign));g.rotate(-.16*flex);
    ink('M-32 -5 Q-7 30 -35 59 Q-64 96 -86 108 Q-28 92 5 57 Q27 31 17 -5 Z',sign>0?'#23444c':dark);
    for(let j=0;j<6;j++){
      g.save();g.translate(-15-j*2,57-j*4.5);g.rotate(j*.05-.1*flex);
      g.scale(1-j*.055,1-j*.098);
      ink('M 4 -14 Q-13 25 -116 64 Q-59 24 -15 -6 Z',j%2?dark:'#1a343c');
      ink('M-11 0 Q-32 27 -88 51','#56827e88',1.1);g.restore();
    }
    ink('M16 9 Q10 60 -63 91 Q-4 52 16 9','#45706d');
    g.restore();
  }
  ink('M-29 -6 Q-84 -14 -167 -46 Q-128 -21 -70 -1 Q-112 15 -158 55 Q-72 10 -29 8Z',dark);
  ink('M-66 0 Q-28 -7 -9 -19 Q21 -29 42 -16 Q64 -15 66 0 Q49 24 9 23 Q-28 17 -66 0Z',dark);
  ink('M-41 7 Q0 -7 32 3 L42 14 Q22 29 -41 7Z','#fff4df');
  ink('M24 0 Q38 9 60 2 Q45 24 30 20Z','#1ab2ab');
  ink('M62 -4 L88 -1 L61 3Z',dark);
  oval(49,-6,4,3.8,'#eec37c');oval(49,-6,2.1,2,'#0a262e');
  g.restore();
}
module.exports=(ctx,t)=>{
  t%=T;g=ctx;
  if(!back){back=createCanvas(960,2880);g=back.getContext('2d');g.scale(2,2);paper();g=ctx}
  g.drawImage(back,0,0,480,1440);
  for(let i=0;i<4;i++){
    const x=120+sin(t+i*2)*96,y=311+i*37+10*sin(t*2+i);
    g.save();g.translate(x,y);
    ink('M-360 27 Q-58 -8 10 -5 Q34 -34 89 -15 Q111 -23 160 -11 L520 -27 L520 -22 Q 407 -4 192 4 L58 9 Z',grad(-200,0,320,0,'#fff0d100','#fff2d596','#fff0d100'));
    g.restore();
  }
  swallow(125-48*sin(t),395+26*sin(t*2),.27*cos(2*t),.27,t*9);
  swallow(268+53*sin(t),215+36*cos(2*t),-.21+.21*cos(2*t),1+.085*sin(t),t*7);
  for(let i=0;i<3;i++){
    const v=(t/T*2+i/3)%1;
    g.save();g.globalAlpha=sin(PI*v)*.85;
    oval(168,1204,32+v*166,6+v*27,'#ebc582',2.3);
    oval(168,1204,17+v*166,4+v*27,'#174f51',1.2);g.restore();
  }
  bamboo(502,1502,-.31,170,12,t);
  bamboo(-8,1503,.32,102,8,t+2);
  for(let i=0;i<32;i++){
    const v=(t/T+i*.157)%1;
    g.save();g.globalAlpha=sin(PI*v);
    const x=25+427*noise(i)+34*sin(t+i);
    g.translate(x,1480-v*536);g.rotate(t*3+i);
    ink('M0 -7 L2 -1 L5 0 L1 2 L0 7 L-1 1 L-5 0 L-1 -1Z','#f9db92');g.restore();
  }
};
