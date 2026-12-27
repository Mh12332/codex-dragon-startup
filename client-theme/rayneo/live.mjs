import {ProgressBridge} from './progress-bridge.mjs'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import readline from 'node:readline'
import QR from 'qrcode'
import {start} from './gateway/server.mjs'
const send=o=>console.log(JSON.stringify(o))
const sessions=path.join(process.env.CODEX_HOME||path.join(os.homedir(),'.codex'),'sessions')
const hud=JSON.parse(fs.readFileSync('progress.json','utf8').replace(/^\uFEFF/,''))
const progress=new ProgressBridge(sessions,hud,!process.argv.includes('--paused'))
let key,g,started=false,timer,busy=false,refresh=false,closing=false
const io=readline.createInterface({input:process.stdin})
io.on('close',async ()=>{
 closing=true
 clearTimeout(timer)
 if(!started)process.exit()
 // The owner gives us 1.3 s to exit. Withdraw our card before the socket
 // closes, including when connected to a separately managed gateway.
 const timeout=setTimeout(()=>process.exit(),1000)
 try{
  progress.setEnabled(false)
  if(g){
   g.clearHud()
   await new Promise(done=>setTimeout(done,45))
  }else if(key){
   while(busy)await new Promise(done=>setTimeout(done,15))
   await progress.sync(await api(),api)
  }
 }catch{}finally{
  clearTimeout(timeout);g?.close();process.exit()
 }
})
io.on('line',async line=>{
 if(line==='pause'||line==='resume'){
  progress.setEnabled(line==='resume')
  if(busy)refresh=true
  else if(timer){clearTimeout(timer);loop()}
  return
 }
 if(started)return
 started=true
 key=line
 try{if(!key)throw Error();await api()}catch{if(closing)return;try{await host()}catch{send({error:'无法启动网关，请检查局域网和端口 7443、8769'});return}}
 if(!closing)loop()
})
async function host(){
 const ip=Object.values(os.networkInterfaces()).flat().find(i=>i.family==='IPv4'&&!i.internal&&/^(192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.)/.test(i.address))?.address
 if(!ip)throw Error()
 g=await start(ip);
 progress.attach(g)
 key=g.secret
 send({key,url:g.pair.url,fp:g.pair.fp,png:(await QR.toDataURL(JSON.stringify(g.pair),{scale:8})).split(',')[1]})
}
async function api(data,connectionId){
 const headers={Authorization:'Bearer '+key,'Content-Type':'application/json'}
 if(connectionId)headers['X-Dragon-Connection']=connectionId
 const r=await fetch('http://127.0.0.1:8769/'+(data?'ui':'status'),{method:data?'POST':'GET',redirect:'error',signal:AbortSignal.timeout(2400),headers,body:data?JSON.stringify(data):undefined})
 if(!r.ok)throw Error(String(r.status))
 return r.json()
}
async function loop(){
 busy=true
 let online=false
 try{
  let s
  if(g)s=g.status()
  else try{s=await api()}catch(e){if(closing)throw e;progress.reset();await host();s=g.status()}
  online=s.connected&&s.wire===2
  await progress.sync(s,api)
  if(g)s=g.status()
  const show=online&&progress.enabled&&progress.tasks&&s.card?.id==='dragon-progress'
  send({state:online?'已连接':s.connected?'协议不兼容':'等待扫码',mode:g?'内置网关':'外部网关',count:progress.count,detail:show?s.card.data.title+' · '+s.card.data.stage+'   /   '+s.card.data.detail:'',ack:show&&s.applied?.id==='dragon-progress'&&s.applied.rev===s.card.rev&&s.applied.seq===s.card.seq?'已显示':''})
 }catch(e){
  progress.reset()
  g?.clearHud()
  send({state:'连接异常 '+(Number(e.message)||''),mode:g?'内置网关':'外部网关'})
 }
 busy=false
 if(!closing)timer=setTimeout(loop,refresh?0:online&&progress.enabled?750:1600)
 refresh=false
}
