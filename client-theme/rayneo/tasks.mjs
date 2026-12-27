import {brief} from './brief.mjs'

// Only predefined category names leave the computer.
const tags=[
 [/雷鸟|眼镜|rayneo|多任务管理/i,'眼镜'],[/壁纸/,'壁纸'],[/Astra|龙娘/i,'龙娘'],[/角色设计|人设|三视图/,'角色'],
 [/渲染/,'渲染'],[/视频|短片|剪辑|影片|动画/,'视频'],[/配音|音频/,'配音'],[/绘图|图像|图片|插画|海报/,'绘图'],
 [/排版|画册|印刷/,'排版'],[/调研|搜索|检索|研究/,'调研'],[/文案|稿件|写作/,'写作'],
 [/表格|excel/i,'表格'],[/测试|排错|故障/,'测试'],[/安装|配置|部署|skill/i,'配置'],
 [/网页|界面|前端/,'界面'],[/代码|程序|软件|开发|编译|升级|修复/,'开发'],[/整理|清理/,'整理']
]
const title=a=>a.tag+' '+String(a.num).padStart(2,'0')
const waiting=a=>a.stage==='等待确认'
function compact(text){
 const chars=Array.from(text)
 if(chars.length<=15)return [text,'']
 let cut=15
 for(let i=14;i>=8;i--)if('。；，！？、 '.includes(chars[i])){cut=i+1;break}
 const rest=Array.from(chars.slice(cut).join('').trim())
 return [chars.slice(0,cut).join(''),rest.length>15?rest.slice(0,14).join('')+'…':rest.join('')]
}
// Read only public assistant progress. Ignore tools, internal records and quoted code.
function summary(p){
 if(p.role!=='assistant'||p.phase!=='commentary'||!Array.isArray(p.content))return
 const text=p.content.filter(x=>x.type==='output_text'&&typeof x.text==='string').map(x=>x.text).join(' ')
 if(!text.trim()||/密码|令牌|私钥|验证码|密钥|口令|password|bearer|secret|api[_ -]?key|token|sk-[a-z0-9]|[\w.+-]+@[\w.-]+|\d{7,}/i.test(text))return
 const clean=text.replace(/```[\s\S]*?(?:```|$)|`[^`]*`/g,'')
  .replace(/!?\[([^\]]*)\]\([^)]+\)/g,'$1')
  .replace(/(?:https?:\/\/|[a-z]:[\\/]|\/Users\/|\/home\/)\S+/gi,'')
  .replace(/[\u0000-\u001f\u202a-\u202e\u2066-\u2069]+/g,' ').replace(/[*#~>|]/g,'').replace(/\s+/g,' ').trim()
 if(!clean||/[A-Za-z0-9_=-]{22,}|(?:^|\s)(?:npm|git|node|curl|python|powershell|pwsh|sudo|cmd)\s/i.test(clean))return
 const parts=clean.split(/(?<=[。！？；])/u)
 const first=parts.find(x=>/已|发现|通过|失败|完成|遇到|正在|确认/.test(x))||parts[0]
 const next=parts[parts.indexOf(first)+1]||''
 const [a,b]=compact(first+(Array.from(first).length<15?next:''))
 return {label:'进展',a,b}
}
export class Tasks {
 active=new Map()
 queue=[]
 history=[]
 updates=[]
 serialUpdate=0
 preview=null
 pending=null
 serial=0
 manual=null
 playing=null
 current=''
 constructor(started=Date.now()-1000){this.started=started}
 record(file,{timestamp,type,payload:p}){
  const t=Date.parse(timestamp)
  if(!p||!Number.isFinite(t))return
  let a=this.active.get(file)
  if(type==='event_msg'&&p.type==='task_started'){
   if(p.root_turn_id&&p.turn_id&&p.root_turn_id!==p.turn_id)return
   if(a&&a.id&&a.id===p.turn_id)return
   a={time:t,start:t,n:0,stage:'正在处理',id:p.turn_id,num:++this.serial,tag:'任务'}
   this.active.set(file,a);return
  }
  if(!a||p.turn_id&&a.id&&p.turn_id!==a.id)return
  if(type==='event_msg'&&['task_complete','turn_aborted','task_failed'].includes(p.type)){
   this.active.delete(file)
   if(this.preview?.num===a.num)this.preview=null
   if(this.pending?.num===a.num)this.pending=null
   if(t>=this.started&&Date.now()-t<15000){
    const alert=p.type!=='task_complete'
    const item={key:'r'+a.num,num:a.num,name:title(a),alert,time:t,data:brief(p)}
    this.queue.push(item)
    this.queue.sort((x,y)=>Number(y.alert)-Number(x.alert)||x.time-y.time)
    if(alert)this.manual=null
   }
   return
  }
  a.time=Math.max(a.time,t)
  const ask=()=>{a.stage='等待确认';a.time=t;this.manual=null}
  if(type==='event_msg'&&['request_user_input','exec_approval_request','apply_patch_approval_request'].includes(p.type)){ask();return}
  if(type!=='response_item')return
  if(p.type==='message'&&p.role==='user'){
   const text=p.content?.find(v=>v.type==='input_text')?.text?.trim()||''
   if(text.startsWith('<send_user_message_question_reply>')){a.ask=false;a.stage='正在处理';a.time=t;return}
   if(!text||/^(<|# AGENTS|# Response annotations)/.test(text))return
   if(a.tag==='任务')a.tag=tags.find(([r])=>r.test(text))?.[1]||'任务'
   return
  }
  if(p.type==='message'&&p.role==='assistant'&&p.phase==='commentary'){
   const data=summary(p)
   if(data&&t>=this.started&&Date.now()-t<10000){
    const sig=data.a+data.b
    if(sig!==a.lastBrief){
     a.lastBrief=sig
     const item={key:'p'+(++this.serialUpdate),num:a.num,name:title(a),time:t,data}
     this.updates=[item,...this.updates].sort((x,y)=>y.time-x.time).slice(0,5)
     if(this.updates[0]===item)this.pending=item
    }
   }
   if(!waiting(a)){a.stage='正在汇报进展';a.time=t}
   return
  }
  if(p.name==='request_user_input_async'){a.ask=true;ask();return}
  if(p.type==='message'&&p.phase==='final_answer'){a.ask=false;a.stage='正在回复'}
  else if(a.ask)return
  else if(['custom_tool_call','function_call'].includes(p.type)){a.n++;a.stage='正在调用工具'}
  else if(String(p.type).endsWith('_call_output'))a.stage='正在处理结果'
  else return
  a.time=t
 }
 choose(now=Date.now(),delta=0,wrap=true){
  const tasks=[...this.active.values()].sort((a,b)=>a.start-b.start||a.num-b.num)
  const wait=tasks.find(waiting)
  const keys=tasks.length?tasks.map(a=>'t'+a.num):['idle']
  const archive=[...this.history,...this.updates].sort((a,b)=>b.time-a.time)
  keys.push(...archive.map(h=>h.key))
  if(delta){
   if(keys.length<2)return null
   let i=keys.indexOf(this.current)+delta
   if(!wrap&&(i<0||i>=keys.length))return null
   this.manual={key:keys[(i+keys.length)%keys.length],until:now+15000}
  }
  if(this.manual&&(now>=this.manual.until||!keys.includes(this.manual.key)))this.manual=null
  if(this.playing&&now>=this.playing.until)this.playing=null
  if(this.playing&&(wait||(!this.playing.alert&&this.queue[0]?.alert)||this.manual)){
   if(!this.manual)this.queue.splice(this.queue.filter(v=>v.alert).length,0,this.playing)
   this.playing=null
  }
  if(!this.manual&&!wait&&!this.playing&&this.queue.length){
   this.playing=this.queue.shift()
   this.playing.until=now+12000
   this.history=[this.playing,...this.history.filter(x=>x.key!==this.playing.key)].slice(0,5)
  }
  if(this.pending&&now-this.pending.time>=10000)this.pending=null
  if(this.manual||wait||this.playing)this.preview=null
  else if(this.pending){
   this.preview={...this.pending,until:now+8000}
   this.pending=null
  }else if(this.preview&&now>=this.preview.until)this.preview=null
  const key=this.manual?.key||(wait?'t'+wait.num:this.playing?.key||this.preview?.key||keys[0])
  const item=this.history.find(x=>x.key===key)||this.updates.find(x=>x.key===key)
  const task=tasks.find(a=>'t'+a.num===key)
  this.current=key
  const date=new Date(now)
  const clock=[date.getHours(),date.getMinutes()].map(v=>String(v).padStart(2,'0')).join(':')
  const data={clock,visible:0,stamp:'',stage:'待机',detail:'已连接',title:'Astra',line1:'',line2:'',alert:0}
  if(task){
   const idx=tasks.indexOf(task)+1
   data.visible=1;data.stage=task.stage
   data.title=title(task)
   data.stamp=tasks.length>1?idx+'/'+tasks.length:''
   data.detail='工具调用 '+task.n+' 次 · 已用 '+Math.max(0,Math.floor((now-task.start)/5000)*5)+' 秒'
  }else if(item){
   data.visible=2;data.alert=Number(!!item.alert);data.title=item.name;data.stage=item.data.label
   const progress=item.key.startsWith('p')
   const lines=progress?[item.data.a,item.data.b]:compact(item.data.a+item.data.b)
   data.line1=lines[0];data.line2=lines[1];data.detail=progress?'进度简报':'最近结果'
  }
  return data
 }
}
