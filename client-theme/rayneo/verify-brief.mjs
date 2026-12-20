import {brief,reporter} from './brief.mjs'
import assert from 'node:assert/strict'
import {Deck} from './gateway/deck.mjs'
import fs from 'node:fs'
const d=new Deck()
const api=async p=>{if(!p)return {connected:true,wire:2,templates:d.templates.list(),cards:[...d.cards.values()],card:d.current}
const c=d.apply(p).card;return {rev:c?.rev}}
const hud=JSON.parse(fs.readFileSync('progress.json'))
await api({type:'ui.define',layout:hud})
await api({type:'ui.present',id:'dragon-progress',template:hud.name,version:hud.version,title:'任务',data:{clock:'08:00',line1:'',line2:'',alert:0,stamp:'',visible:0,stage:'待机',title:'Astra',detail:'已连接'}})
const report=reporter()
const sample=brief({type:'task_complete',last_agent_message:'**任务结果推送已开启。** 眼镜电量暂时无法读取。'})
assert.equal(sample.a,'任务结果推送已开启。')
assert.equal(brief({last_agent_message:'验证码 123456'}).b,'')
await report(api,sample,1)
assert.equal(d.current.id,'dragon-brief')
await report(api,null,12002);assert.equal(d.current.id,'dragon-progress')
assert.ok(d.turn(1));assert.equal(d.current.data.b,'眼镜电量暂时无法读取。')
console.log('PASS report, timeout, recall')
