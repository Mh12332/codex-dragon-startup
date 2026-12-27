import {scanner} from './sessions.mjs'
import {Tasks} from './tasks.mjs'

const id='dragon-progress'

// The scanner, pending messages and dial history belong to a single, continuous
// permission to display. Never reuse them across a pause or a change of peer.
export class ProgressBridge {
 constructor(root,layout,enabled=true,scanFactory=scanner){
  this.root=root
  this.layout=layout
  this.scanFactory=scanFactory
  this.enabled=enabled
  this.reset()
 }
 reset(){
  this.tasks=null
  this.scan=null
  this.last=''
  this.needsClear=true
  this.connectionId=null
  this.published=false
 }
 setEnabled(enabled){
  if(enabled===this.enabled)return
  this.enabled=enabled
  this.reset()
  if(!enabled)this.gateway?.clearHud()
 }
 attach(gateway){
  this.gateway=gateway
  this.reset()
  gateway.setDisconnectHandler(()=>this.reset())
  gateway.setTurnHandler((delta,wrap)=>{
   if(!this.enabled||!this.tasks||!gateway.status().connected)return false
   const data=this.tasks.choose(Date.now(),delta,wrap)
   if(!data)return false
   gateway.hud(this.layout,data,true)
   this.last=this.tasks.current
   return true
  })
 }
 get count(){return this.tasks?.active.size??0}

 async sync(status,api){
  const online=status.connected&&status.wire===2
  if(!online||!this.enabled){
   if(this.tasks)this.reset()
   this.gateway?.clearHud()
  }
  const card=status.cards.find(c=>c.id===id)
  const write=data=>api(data,status.connectionId)
  if(!this.gateway&&online&&this.enabled){
   const connectionId=status.connectionId??null
   // A fast handoff can have two online snapshots with no offline poll.
   // Older servers do not report identity: also forget history if a card
   // we successfully published has disappeared from their deck.
   if(connectionId!==this.connectionId||(this.published&&!card))this.reset()
   this.connectionId=connectionId
  }
  if(card&&card.template!==this.layout.name)return
  if(!this.gateway && card && (this.needsClear||!online||!this.enabled)){
   // An external gateway may have survived a desktop restart. Only touch
   // our own card and wait for a fresh revision before presenting again.
   await write({type:'ui.unmount',id,rev:card.rev})
   return
  }
  if(!online||!this.enabled)return
  this.needsClear=false
  if(!this.tasks){
   // Reconstruct active task stages, but never replay recent summaries
   // from before the current connection or resume.
   this.tasks=new Tasks(Date.now()+1)
   this.scan=this.scanFactory(this.root,this.tasks)
  }
  this.scan()
  const tasks=this.tasks
  const data=tasks.choose()
  const focus=tasks.current!==this.last&&tasks.current!=='idle'
  if(this.gateway)this.gateway.hud(this.layout,data,focus)
  else{
   const {name:template,version}=this.layout
   if(!status.templates.some(t=>t.name===template&&t.version===version))
    await write({type:'ui.define',layout:this.layout})
   // Pause can arrive while the template or previous state is in flight.
   if(this.tasks!==tasks)return
   if(!card||card.version!==version)
    await write({type:'ui.present',id,title:'Codex Dragon',template,version,data})
   else{
    if(status.card?.id!==id||JSON.stringify(status.card.data)!==JSON.stringify(data))
     await write({type:'ui.state',id,rev:card.rev,seq:card.seq+1,data})
    if(this.tasks===tasks&&focus&&status.card?.id!==id)
     await write({type:'ui.focus',id,rev:card.rev})
   }
  }
  if(this.tasks===tasks){this.last=tasks.current;this.published=true}
 }
}
