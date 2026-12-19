import {brief,reporter} from './brief.mjs'
const report=reporter()
let notice=null
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import readline from 'node:readline'
import QR from 'qrcode'
import {start} from './gateway/server.mjs'
const send=o=>console.log(JSON.stringify(o))
const sessions=path.join(process.env.CODEX_HOME||path.join(os.homedir(),'.codex'),'sessions')
const cursors=new Map(), active=new Map()
let key,g,enabled=true,last='',finish=0,result='',connected=false,started=false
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
 g=await start(ip);key=g.secret
 send({key,url:g.pair.url,fp:g.pair.fp,png:(await QR.toDataURL(JSON.stringify(g.pair),{scale:8})).split(',')[1]})
}
async function api(data){
 const r=await fetch('http://127.0.0.1:8769/'+(data?'ui':'status'),{method:data?'POST':'GET',redirect:'error',signal:AbortSignal.timeout(2400),headers:{Authorization:'Bearer '+key,'Content-Type':'application/json'},body:data?JSON.stringify(data):undefined})
 if(!r.ok)throw Error(String(r.status))
 return r.json()
}
function record(file,{timestamp,type,payload:p}){
 const t=Date.parse(timestamp)
 if(!p||!Number.isFinite(t)||Date.now()-t>3600000)return
 let a=active.get(file)
 if(type==='event_msg'&&p.type==='task_started'){
  active.set(file,{time:t,start:t,n:0,stage:'正在处理',id:p.turn_id});finish=0;return
 }
 if(!a)return
 if(type==='event_msg'&&['task_complete','turn_aborted','task_failed'].includes(p.type)){
  if(p.turn_id&&a.id&&p.turn_id!==a.id)return
  active.delete(file)
  if(Date.now()-t<8000&&(!notice||notice.time<t))notice={time:t,data:brief(p)}
  if(t>=finish){finish=t;result=p.type==='task_complete'?'本轮已结束':p.type==='turn_aborted'?'任务已中止':'任务出错'}
  return
 }
 if(type==='response_item'){
  if(['custom_tool_call','function_call'].includes(p.type)){a.n++;a.stage='正在调用工具'}
  else if(p.type.endsWith('_call_output'))a.stage='正在处理结果'
  else if(p.type==='message'&&p.phase==='final_answer')a.stage='正在回复'
  else if(p.type==='message'&&p.phase==='commentary')a.stage='正在汇报进展'
  else return
  a.time=t
 }
 if(type==='event_msg'&&['request_user_input','exec_approval_request'].includes(p.type)){a.time=t;a.stage='等待确认'}
}
function scan(){
 const now=Date.now()
 for(const dt of [now,now-86400000]){
  let d=new Date(dt),dir=path.join(sessions,String(d.getFullYear()),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0'))
  if(!fs.existsSync(dir))continue
  for(const name of fs.readdirSync(dir)){
   if(!/^rollout-.*\.jsonl$/.test(name))continue
   const file=path.join(dir,name)
   try{
    const stat=fs.statSync(file)
    if(stat.mtimeMs<now-3600000)continue
    let pos=cursors.get(file)??Math.max(0,stat.size-8388608)
    if(pos>stat.size)pos=0
    if(pos===stat.size)continue
    const buf=Buffer.alloc(Math.min(stat.size-pos,8388608)),fd=fs.openSync(file,'r')
    try{fs.readSync(fd,buf,0,buf.length,pos)}finally{fs.closeSync(fd)}
    const end=buf.lastIndexOf(10)
    if(end<0){if(buf.length===8388608)cursors.set(file,pos+buf.length);continue}
    cursors.set(file,pos+end+1)
    for(const line of buf.subarray(0,end).toString().split('\n'))try{record(file,JSON.parse(line))}catch{}
   }catch{}
  }
 }
 for(const [f,a] of active)if(now-a.time>3600000)active.delete(f)
}
const read=n=>JSON.parse(fs.readFileSync(n,'utf8').replace(/^\uFEFF/,''))
async function present(s,layout,card){
 if(!s.templates.some(t=>t.name===layout.name&&t.version===layout.version))await api({type:'ui.define',layout})
 return api({...card,type:'ui.present'})
}
async function loop(){
 try{
  let s
  try{s=await api()}catch(e){if(g)throw e;await host();s=await api()}
  const online=s.connected&&s.wire===2
  if(online!==connected){last='';connected=online}
  if(enabled&&online){
   scan()
   let a=[...active.values()].sort((a,b)=>b.time-a.time)[0]
   const id='dragon-progress',card=s.cards.find(c=>c.id===id)
   const hud=read('progress.json')
   if(a||Date.now()-finish<4000){
    const stamp=a&&active.size>1?'×'+active.size:''
    const data={visible:1,stamp,title:'Codex Dragon   /   '+(a?active.size+' 个任务':'任务通知'),stage:a?a.stage:result,detail:a?'工具调用 '+a.n+' 次   ·   已用 '+Math.max(0,Math.floor((Date.now()-a.start)/5000)*5)+' 秒':'稍后待机'}
    const mark=JSON.stringify(data)
    if(last!==mark){
     if(!card||card.version!==hud.version||!last||last.startsWith('idle:')||(a&&last.includes('任务通知')))await present(s,hud,{id,title:'Codex 进度',template:hud.name,version:hud.version,data})
     else await api({type:'ui.state',id,rev:card.rev,seq:card.seq+1,data})
     last=mark
    }
   }else{
    const time=new Date(Date.now())
    const stamp=[time.getHours(),time.getMinutes()].map(n=>String(n).padStart(2,'0')).join(':')
    const mark='idle:'+hud.version+':'+stamp
    if(last!==mark){
     const data={visible:0,stamp,stage:'待机',title:'Astra',detail:'已连接'}
     if(card?.version===hud.version)await api({type:'ui.state',id,rev:card.rev,seq:card.seq+1,data})
     else if(!s.card||s.card.id===id)await present(s,hud,{id,title:'Codex 进度',template:hud.name,version:hud.version,data})
     last=mark
    }
   }
  }
  if(enabled&&online){
   const item=notice;notice=null
   try{await report(api,item&&Date.now()-item.time<8000?item.data:null)}catch{}
  }
  send({state:online?'已连接':s.connected?'协议不兼容':'等待扫码',mode:g?'内置网关':'外部网关',count:active.size,detail:s.card?.id==='dragon-progress'?s.card.data.stage+'   /   '+s.card.data.detail:'',ack:s.applied?.id==='dragon-progress'&&s.applied.seq===s.card?.seq?'已显示':''})
 }catch(e){send({state:'连接异常 '+(Number(e.message)||''),mode:g?'内置网关':'外部网关'});last=''}
 setTimeout(loop,1600)
}
