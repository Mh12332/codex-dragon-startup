import assert from 'node:assert/strict'
import fs from 'node:fs'
import {Tasks} from './tasks.mjs'
import {scanner} from './sessions.mjs'
const root=fs.mkdtempSync('fixtures-')
try{
 const fresh=new Tasks()
 scanner(root+'/not-created-yet',fresh)()
 assert.equal(fresh.choose().visible,0)
 const dir=root+'/2025/01/01';fs.mkdirSync(dir,{recursive:true})
 const file=dir+'/rollout-old.jsonl'
 const m=new Tasks(),scan=scanner(root,m)
 const line=(type,p={},age=0)=>JSON.stringify({timestamp:new Date(Date.now()-age).toISOString(),type:'event_msg',payload:{type,...p}})+'\n'
 fs.writeFileSync(file,line('task_started',{turn_id:'a'},7200000)+line('tool',{text:'z'.repeat(12*1024*1024)})+line('token_count'))
 fs.writeFileSync(dir+'/rollout-done.jsonl',line('task_started')+line('task_complete',{},60000))
 fs.writeFileSync(dir+'/rollout-child.jsonl',line('task_started',{turn_id:'b',root_turn_id:'a'}))
 scan();assert.equal(m.active.size,1);assert.equal([...m.active.values()][0].id,'a')
 fs.appendFileSync(file,line('task_complete').trimEnd());scan();assert.equal(m.active.size,1)
 fs.appendFileSync(file,'\n');scan();assert.equal(m.active.size,0)
 fs.writeFileSync(file,line('task_started',{turn_id:'next'}));scan();assert.equal(m.active.size,1)
 console.log('PASS old folder, long turn, large line, child, finished, partial append, truncation')
}finally{fs.rmSync(root,{recursive:true,force:true})}
