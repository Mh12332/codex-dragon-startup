const layout={name:'dragon-brief',version:1,fields:{a:'string',b:'string',label:'string'},nodes:[
 {kind:'text',x:22,y:10,w:402,size:18,align:'right',bind:'a'},
 {kind:'text',x:22,y:33,w:402,size:18,align:'right',tone:'muted',bind:'b'},
 {kind:'text',x:437,y:10,w:82,size:18,align:'right',tone:'muted',bind:'label'},
 {kind:'path',x:505,y:44,points:[0,-7,1,-1,6,0,1,1,0,7,-1,1,-6,0,-1,-1,0,-7],tone:'muted'}
]}
export function brief(p){
 const fail=p.type==='task_failed',stop=p.type==='turn_aborted'
 const label=fail?'出错':stop?'已中止':'结果'
 const fallback={label,a:fail?'执行出错，请查看电脑':stop?'任务已中止':'本轮已结束，请查看电脑',b:''}
 if(fail||stop||typeof p.last_agent_message!=='string')return fallback
 const raw=p.last_agent_message
 if(/密码|令牌|私钥|验证码|密钥|口令|password|bearer|secret|api[_ -]?key|token|sk-[a-z0-9]|[\w.+-]+@[\w.-]+|\d{7,}/i.test(raw))return fallback
 const clean=raw.replace(/```[\s\S]*?(?:```|$)/g,'').replace(/!?\[([^\]]*)\]\([^)]+\)/g,'$1').replace(/(?:https?:\/\/|[a-z]:[\\/]|\/Users\/|\/home\/)\S+/gi,'').replace(/<oai-mem-citation>[\s\S]*/g,'').replace(/:codex-annotation\{[^}]*\}/g,'').replace(/[\u0000-\u001f\u202a-\u202e\u2066-\u2069]+/g,' ').replace(/[*#`~>|]/g,'').replace(/\s+/g,' ').trim()
 if(!clean||/[A-Za-z0-9_=-]{22,}/.test(clean))return fallback
 const chars=Array.from(clean)
 let n=chars.slice(0,20).findIndex(c=>'。！？'.includes(c))+1
 if(n<6)n=Math.min(chars.length,20)
 const a=chars.slice(0,n).join('')
 const tail=Array.from(chars.slice(n).join('').trim())
 const end=tail.slice(0,20).findIndex(c=>'。！？'.includes(c))+1
 const b=end?tail.slice(0,end).join(''):tail.length>20?tail.slice(0,19).join('')+'…':tail.join('')
 return {label,a,b}
}
export function reporter(){
 let deadline=0,rev=0
 return async function report(api,data,now=Date.now()){
  if(!data&&(!deadline||now<deadline))return
  const s=await api()
  if(!s.connected||s.wire!==2)return
  const id='dragon-brief', progress=s.cards.find(c=>c.id==='dragon-progress')
  if(data){
   if(!s.templates.some(t=>t.name===layout.name&&t.version===1))await api({type:'ui.define',layout})
   rev=(await api({type:'ui.present',id,title:'最近结果',template:layout.name,version:1,data})).rev
   deadline=now+12000
  }else{
   if(s.card?.id===id&&s.card.rev===rev&&progress)await api({type:'ui.focus',id:progress.id,rev:progress.rev})
   deadline=0
  }
 }
}
