import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {once} from 'node:events'
import {setTimeout as wait} from 'node:timers/promises'
import WebSocket from 'ws'
import {start} from './gateway/server.mjs'
import {ProgressBridge} from './progress-bridge.mjs'

const hud=JSON.parse(readFileSync(new URL('progress.json',import.meta.url),'utf8'))
const offline={connected:false,wire:null,cards:[],templates:[]}
const online={...offline,connected:true,wire:2}
let scans=0
const fixture=[]
function mock(root,tasks){
 assert.equal(root,'mock')
 let next=0
 return ()=>{
  ++scans
  while(next<fixture.length)tasks.record('sample',fixture[next++])
 }
}
function record(type,extra={}){
 fixture.push({timestamp:new Date().toISOString(),type:type==='message'?'response_item':'event_msg',payload:{type,...extra}})
}
function message(text){
 record('message',{role:'assistant',phase:'commentary',content:[{type:'output_text',text}]})
}

// No real sessions, saved credentials, LAN listeners or fixed gateway ports.
const bridge=new ProgressBridge('mock',hud,false,mock)
await bridge.sync(online)
bridge.setEnabled(true)
await bridge.sync(offline)
await bridge.sync({...online,wire:1})
assert.equal(scans,0)

const gateway=await start('127.0.0.1',0,0)
const sockets=[]
const timeout=setTimeout(()=>{console.error('privacy test timed out');process.exit(1)},8000)
async function peer(){
 const ws=new WebSocket(gateway.pair.url,{ca:gateway.cert})
 sockets.push(ws)
 const received=[]
 ws.on('message',data=>received.push(JSON.parse(data)))
 await once(ws,'open')
 const ready=once(ws,'message')
 ws.send(JSON.stringify({type:'hello',wire:2,token:gateway.pair.token}))
 await ready
 assert.equal(received[0].type,'ready')
 return received
}
async function until(condition){
 for(let i=0;i<100;i++){if(condition())return;await wait(10)}
 assert.fail('expected simulated HUD change')
}
try{
 bridge.attach(gateway)
 const first=await peer()
 await bridge.sync(gateway.status())
 await wait(10)
 record('task_started');message('已完成第一项检查。')
 await bridge.sync(gateway.status())
 assert.equal(gateway.status().card.data.line1,'已完成第一项检查。')
 bridge.setEnabled(false)
 assert.equal(bridge.count,0)
 assert.equal(gateway.status().card,null)
 await until(()=>first.some(x=>x.type==='ui.unmount'))
 const before=scans
 await bridge.sync(gateway.status())
 assert.equal(scans,before)
 message('暂停期间的进展')
 record('task_complete',{last_agent_message:'暂停期间的结果'})
 bridge.setEnabled(true)
 await bridge.sync(gateway.status())
 assert.equal(gateway.status().card.data.visible,0)
 assert.equal(bridge.tasks.choose(Date.now(),1),null)
 await wait(10)
 record('task_started');message('已完成另一项检查。')
 await bridge.sync(gateway.status())
 assert.equal(gateway.status().card.data.visible,2)
 const second=await peer()
 assert.equal(bridge.count,0)
 assert.equal(gateway.status().card,null)
 await bridge.sync(gateway.status())
 await until(()=>second.some(x=>x.type==='ui.present'))
 assert.equal(gateway.status().card.data.visible,1)
 assert.equal(bridge.tasks.updates.length,0)
 assert.ok(!JSON.stringify(second).includes('另一项检查'))
 assert.equal(bridge.tasks.choose(Date.now(),1),null)
 sockets.at(-1).close()
 await until(()=>!gateway.status().connected&&gateway.status().card===null)
 assert.equal(bridge.count,0)

 // Poll through the external gateway API, never attaching this producer
 // to the disconnect callback. Both polls intentionally see online=true.
 const remote=new ProgressBridge('mock',hud,true,mock)
 const headers={Authorization:'Bearer '+gateway.secret,'Content-Type':'application/json'}
 async function status(){
  const res=await fetch(gateway.endpoint+'/status',{headers})
  assert.ok(res.ok)
  return res.json()
 }
 async function post(data,connectionId){
  assert.ok(connectionId)
  return fetch(gateway.endpoint+'/ui',{method:'POST',headers:{
   ...headers,'X-Dragon-Connection':connectionId
  },body:JSON.stringify(data)})
 }
 async function publish(data,connectionId){
  const res=await post(data,connectionId)
  await res.json()
  assert.ok(res.ok)
 }
 await peer()
 const a=await status()
 assert.ok(a.connected&&a.connectionId)
 await remote.sync(a,publish)
 await wait(10)
 message('已完成旧设备的进展。')
 await remote.sync(await status(),publish)
 const pending=(await status()).card
 assert.equal(pending.data.line1,'已完成旧设备的进展。')
 const nextPeer=await peer()
 const b=await status()
 assert.equal(b.connected,true)
 assert.notEqual(a.connectionId,b.connectionId)
 const stale=await post(pending,a.connectionId)
 assert.equal(stale.status,409)
 await stale.json()
 assert.equal((await status()).card,null)
 await remote.sync(b,publish)
 await until(()=>nextPeer.some(x=>x.type==='ui.present'))
 assert.equal(remote.tasks.updates.length,0)
 assert.ok(!JSON.stringify(nextPeer).includes('旧设备'))
 assert.equal((await status()).card.data.visible,1)
}finally{
 clearTimeout(timeout)
 for(const ws of sockets)ws.terminate()
 gateway.close()
}

// A pause arriving while an external gateway defines its template must
// prevent both a late presentation and a focus change.
const external=new ProgressBridge('mock',hud,true,mock)
const sent=[]
await external.sync(online,async x=>{sent.push(x.type);external.setEnabled(false)})
assert.deepEqual(sent,['ui.define'])
const card={id:'dragon-progress',template:hud.name,version:hud.version,rev:5}
await external.sync({...online,cards:[card]},async x=>sent.push(x.type))
await external.sync({...online,cards:[{...card,id:'dragon-read-1'}]},async x=>sent.push(x.type))
assert.deepEqual(sent,['ui.define','ui.unmount'])

// Old gateways without connection IDs are still usable. Loss of our
// previous card should also wipe queued briefs before publishing again.
const legacy=new ProgressBridge('mock',hud,true,mock)
const old={...online,templates:[hud]}
await legacy.sync(old,async()=>{})
await wait(10)
message('已完成此前的简报。')
await legacy.sync({...old,cards:[card]},async()=>{})
assert.equal(legacy.tasks.updates.length,1)
await legacy.sync(old,async x=>assert.equal(x.data.visible,1))
assert.equal(legacy.tasks.updates.length,0)
console.log('PASS opt-in, pause, clear, resume, rapid re-pair, no old summaries, external gateway')
