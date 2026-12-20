import {start} from './gateway/server.mjs'
import {Tasks} from './tasks.mjs'
import WebSocket from 'ws'
import assert from 'node:assert/strict'
import fs from 'node:fs'
const hud=JSON.parse(fs.readFileSync('progress.json'))
const g=await start('127.0.0.1',0,0)
const m=new Tasks()
for(const file of ['a','b','c'])m.record(file,{timestamp:new Date().toISOString(),type:'event_msg',payload:{type:'task_started'}})
g.setTurnHandler((delta,wrap)=>{g.hud(hud,m.choose(Date.now(),delta,wrap),true);return true})
g.hud(hud,m.choose(),true)
const ws=new WebSocket(g.pair.url,{ca:g.cert})
const send=x=>ws.send(JSON.stringify(x))
const timer=setTimeout(()=>{console.error('timeout');process.exit(1)},5000)
ws.on('open',()=>send({type:'hello',wire:2,token:g.pair.token}))
const stamps=['1/3','2/3','3/3','2/3','1/3','3/3']
const moves=[1,1,-1,-1,-1]
ws.on('message',buf=>{
 const x=JSON.parse(buf)
 if(!['ui.present','ui.state'].includes(x.type))return
 assert.equal(x.data.stamp,stamps.shift())
 send({type:'ui.applied',id:x.id,seq:x.seq,rev:x.rev})
 if(moves.length)send({type:'ui.turn',delta:moves.shift()})
 else{clearTimeout(timer);ws.close();g.close();console.log('PASS WSS 3 tasks, forward, reverse, wrap')}
})
