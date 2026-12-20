import {scanner} from './sessions.mjs'
import {Tasks} from './tasks.mjs'
const manager=new Tasks()
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import readline from 'node:readline'
import QR from 'qrcode'
import {start} from './gateway/server.mjs'
const send=o=>console.log(JSON.stringify(o))
const sessions=path.join(process.env.CODEX_HOME||path.join(os.homedir(),'.codex'),'sessions')
const active=manager.active
let key,g,enabled=true,last='',connected=false,started=false
const io=readline.createInterface({input:process.stdin})
io.on('close',()=>{g?.close();process.exit()})
io.on('line',async line=>{
 if(line==='pause'||line==='resume'){enabled=line==='resume';last='';return}
 if(started)return
 started=true
 key=line
 try{if(!key)throw Error();await api()}catch{try{await host()}catch{send({error:'无法启动网关，请检查局域网和端口 7443、8769'});return}}
 loop()
})
async function host(){
 const ip=Object.values(os.networkInterfaces()).flat().find(i=>i.family==='IPv4'&&!i.internal&&/^(192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.)/.test(i.address))?.address
 if(!ip)throw Error()
 g=await start(ip);
 g.setTurnHandler((delta,wrap)=>{
  if(!enabled)return false
  const data=manager.choose(Date.now(),delta,wrap)
  if(!data)return false
  g.hud(hud,data,true);last=manager.current
  return true
 });
 key=g.secret
 send({key,url:g.pair.url,fp:g.pair.fp,png:(await QR.toDataURL(JSON.stringify(g.pair),{scale:8})).split(',')[1]})
}
async function api(data){
 const r=await fetch('http://127.0.0.1:8769/'+(data?'ui':'status'),{method:data?'POST':'GET',redirect:'error',signal:AbortSignal.timeout(2400),headers:{Authorization:'Bearer '+key,'Content-Type':'application/json'},body:data?JSON.stringify(data):undefined})
 if(!r.ok)throw Error(String(r.status))
 return r.json()
}
const scan=scanner(sessions,manager)
const read=n=>JSON.parse(fs.readFileSync(n,'utf8').replace(/^\uFEFF/,''))
const hud=read('progress.json')
async function external(s,data,focus){
 const id='dragon-progress',c=s.cards.find(x=>x.id===id)
 if(!s.templates.some(t=>t.name===hud.name&&t.version===hud.version))await api({type:'ui.define',layout:hud})
 if(!c||c.version!==hud.version)await api({type:'ui.present',id,title:'Codex Dragon',template:hud.name,version:hud.version,data})
 else{
  if(!s.card||JSON.stringify(s.card.data)!==JSON.stringify(data))await api({type:'ui.state',id,rev:c.rev,seq:c.seq+1,data})
  if(focus&&s.card?.id!==id)await api({type:'ui.focus',id,rev:c.rev})
 }
}
async function loop(){
 try{
  let s
  try{s=await api()}catch(e){if(g)throw e;await host();s=await api()}
  const online=s.connected&&s.wire===2
  if(online!==connected){last='';connected=online}
  if(enabled&&online){
   scan()
   const data=manager.choose()
   const focus=manager.current!==last&&manager.current!=='idle'
   if(g)g.hud(hud,data,focus)
   else await external(s,data,focus)
   last=manager.current
  }
  send({state:online?'已连接':s.connected?'协议不兼容':'等待扫码',mode:g?'内置网关':'外部网关',count:active.size,detail:s.card?.id==='dragon-progress'?s.card.data.title+' · '+s.card.data.stage+'   /   '+s.card.data.detail:'',ack:s.applied?.id==='dragon-progress'&&s.applied.rev===s.card?.rev&&s.applied.seq===s.card?.seq?'已显示':''})
 }catch(e){send({state:'连接异常 '+(Number(e.message)||''),mode:g?'内置网关':'外部网关'});last=''}
 setTimeout(loop,connected&&enabled?750:1600)
}
