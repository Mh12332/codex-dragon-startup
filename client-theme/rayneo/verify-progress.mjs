import {Tasks} from './tasks.mjs'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import {Deck} from './gateway/deck.mjs'
const hud=JSON.parse(fs.readFileSync('progress.json'))
const deck=new Deck()
deck.apply({type:'ui.define',layout:hud})
const m=new Tasks()
let t=Date.now()
const event=(type,fields={})=>m.record('a',{type:type==='message'?'response_item':'event_msg',payload:{type,...fields},timestamp:new Date(t).toISOString()})
const reply=(text,role='assistant',phase='commentary')=>event('message',{role,phase,content:[{type:'output_text',text}]})
function view(delta=0){
 const data=m.choose(t,delta)
 assert.match(data.clock,/^\d\d:\d\d$/)
 for(const k of ['line1','line2'])assert.ok([...data[k]].length<=15)
 deck.apply({type:'ui.present',id:'dragon-progress',template:hud.name,version:hud.version,title:'测试',data})
 return data
}
assert.equal(view().visible,0)
event('task_started')
reply('正在运行回归测试。')
assert.equal(view().line1,'正在运行回归测试。')
reply('用户消息','user');reply('验证码 123456');reply('git status');reply('内容','developer')
assert.equal(m.updates.length,1)
t+=8001;assert.equal(view().visible,1)
for(let i=1;i<=6;i++){t++;reply('已通过第'+i+'项检查。继续验证实际旋钮回看及多任务优先级。')}
assert.equal(m.updates.length,5)
assert.match(view().line1,/第6/)
assert.match(view(1).line1,/第5/)
reply('新进度')
assert.match(view().line1,/第5/)
event('exec_approval_request');assert.equal(view().stage,'等待确认')
event('task_complete',{last_agent_message:'测试已完成。'})
assert.equal(view().stage,'结果')
t+=12001;assert.equal(view().visible,0)
t=new Date(2026,11,20,23,59,59).getTime()
assert.equal(view().clock,'23:59')
t+=1100;assert.equal(view().clock,'00:00')
assert.equal(view(1).clock,'00:00')
assert.ok(hud.nodes.find(n=>n.bind==='clock'&&!n.when))
console.log('PASS 8s, latest wins, privacy, dial, priority, idle, midnight')
