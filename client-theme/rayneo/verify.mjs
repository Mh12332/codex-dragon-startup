import {Tasks} from './tasks.mjs'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import {Deck} from './gateway/deck.mjs'
const hud=JSON.parse(fs.readFileSync('progress.json'))
const deck=new Deck()
deck.apply({type:'ui.define',layout:hud})
let t=Date.now()
const m=new Tasks()
function emit(file,type,extra={},kind='event_msg'){
 m.record(file,{timestamp:new Date(t).toISOString(),type:kind,payload:{type,...extra}})
}
function check(delta=0){
 const data=m.choose(t,delta)
 deck.apply({type:'ui.present',id:'dragon-progress',title:'Dragon',template:hud.name,version:hud.version,data})
 return data
}
assert.equal(check().visible,0)
for(const [id,name] of [['a','雷鸟眼镜'],['b','视频制作'],['c','测试']]){
 emit(id,'task_started');emit(id,'message',{role:'user',content:[{type:'input_text',text:name}]},'response_item')
}
assert.equal(check().stamp,'1/3')
assert.equal(check(1).title,'视频 02')
assert.equal(check(-1).title,'眼镜 01')
emit('b','exec_approval_request');assert.equal(check().stage,'等待确认')
emit('a','task_complete',{last_agent_message:'A 完成'})
emit('c','task_failed')
assert.equal(check().stage,'等待确认')
emit('b','task_complete',{last_agent_message:'B 完成'})
assert.equal(check().stage,'出错')
t+=12001;assert.equal(check().line1,'A 完成')
t+=12001;assert.equal(check().line1,'B 完成')
t+=12001;assert.equal(check().visible,0)
assert.equal(check(1).line1,'B 完成')
assert.equal(check(1).line1,'A 完成')
assert.equal(check(-1).line1,'B 完成')
t+=15001;assert.equal(check().visible,0)
for(const n of hud.nodes){
 const pts=n.points||[0,0,n.w||0,n.kind==='text'?22:0]
 for(let i=0;i<pts.length;i+=2){
  const x=n.x+pts[i],y=n.y+pts[i+1]
  assert.ok(x>=16&&x<=523&&y>=8&&y<=211)
  assert.ok(y<=55||x>=510)
 }
}
console.log('PASS task identity, priority, simultaneous queue, dial, history, idle and safe bounds')
