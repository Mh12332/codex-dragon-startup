import fs from 'node:fs'
import assert from 'node:assert/strict'
import vm from 'node:vm'
import {Deck} from './gateway/deck.mjs'
const src=fs.readFileSync('live.mjs','utf8')
const deck=new Deck()
let now=Date.now()
const ctx=vm.createContext({Date:class extends Date{static now(){return now}},fs,console,brief:()=>null,report:async()=>{},api:async data=>{
 if(data)return deck.apply(data)
 return {connected:true,wire:2,templates:[],cards:[...deck.cards.values()].map(c=>({...c,version:c.layout.version})),card:deck.current}
},setTimeout(){},send(o){assert.equal(o.state,'已连接')},scan(){}})
vm.runInContext('const active=new Map();let notice=null,enabled=true,last="",finish=0,result="",connected=false,g=null;'+src.slice(src.indexOf('function record'),src.indexOf('function scan'))+src.slice(src.indexOf('const read='))+';globalThis.actions={loop,record}',ctx)
const {record,loop}=ctx.actions
function event(f,type){record(f,{timestamp:new Date(now).toISOString(),type:'event_msg',payload:{type}})}
event('a','task_started');event('b','task_started');await loop()
assert.match(deck.current.data.stamp,/×2/)
event('a','task_complete');await loop()
assert.equal(deck.current.data.stamp,'')
event('b','turn_aborted');await loop()
assert.match(deck.current.data.stage,/中止/)
now+=4500;await loop()
assert.equal(deck.current.data.visible,0)
assert.match(deck.current.data.stamp,/^\d{2}:\d{2}$/)
now=new Date(2026,11,20,23,59,10).getTime();await loop()
assert.equal(deck.current.data.stamp,'23:59')
const seq=deck.current.seq
now+=30000;await loop();assert.equal(deck.current.seq,seq)
now+=20000;await loop();assert.equal(deck.current.data.stamp,'00:00')
assert.equal(deck.current.seq,seq+1)
console.log('PASS clock rollover and deduplication')
event('c','task_started');await loop();assert.equal(deck.current.id,'dragon-progress')
event('c','task_complete');await loop();assert.equal(deck.current.data.stage,'本轮已结束')
console.log('PASS parallel, abort, idle, next turn, completion')

const hud=JSON.parse(fs.readFileSync('progress.json'))
assert.equal(hud.version,5)
const idleNodes=hud.nodes.filter(n=>!n.when||n.when.equals===({visible:0,stage:'待机'})[n.when.bind])
assert.ok(idleNodes.length>0&&idleNodes.every(n=>n.tone!=='normal'))
for(const n of hud.nodes){
 const p=n.points||[0,0,n.w||0,n.kind==='text'?22:0]
 for(let i=0;i<p.length;i+=2){
  const x=n.x+p[i],y=n.y+p[i+1],pad=n.r||1
  assert.ok(x-pad>=16&&x+pad<=523&&y-pad>=8&&y+pad<=211)
  assert.ok(y<=34||x>=510)
 }
}
for(const stage of [...src.matchAll(/stage[=:]'([^']+)'/g)].map(m=>m[1]).filter(s=>s!=='待机')){
 assert.ok(hud.nodes.some(n=>n.when?.equals===stage),stage)
}
console.log('PASS edge bounds, quiet idle, stage labels')
