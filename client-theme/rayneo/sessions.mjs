import fs from 'node:fs'
import path from 'node:path'
const block=1024*1024, maxLine=block, stale=3600000
// Walk backward in bounded chunks; large tool output lines need no parsing.
function latest(fd,size,now){
 const buf=Buffer.allocUnsafe(block)
 let right=Buffer.alloc(0),end=size,skip=false
 while(end>0){
  const pos=Math.max(0,end-block),n=end-pos
  if(fs.readSync(fd,buf,0,n,pos)!==n)throw Error('session changed')
  let i=n
  while(i>0){
   const j=buf.lastIndexOf(10,i-1)
   const fragment=buf.subarray(j+1,i)
   if(fragment.length+right.length>maxLine)skip=true
   if(!skip)right=right.length?Buffer.concat([fragment,right]):Buffer.from(fragment)
   if(j<0&&pos>0)break
   const offset=pos+j+1
   if(!skip&&right.includes('"event_msg"')){
    let e
    try{e=JSON.parse(right.toString())}catch{}
    if(e?.type==='event_msg'){
     if(e.payload?.type==='task_started')return offset
     if(['task_complete','turn_aborted','task_failed'].includes(e.payload?.type)&&now-Date.parse(e.timestamp)>15000)return size
    }
   }
   right=Buffer.alloc(0);skip=false;i=j
  }
  end=pos
 }
 return 0
}
export function scanner(root,manager){
 const states=new Map(), files=new Set()
 let refresh=0
 function collect(dir,depth){
  // A fresh profile may pair before Codex has written its first session.
  let entries
  try{entries=fs.readdirSync(dir,{withFileTypes:true})}
  catch(e){if(e.code==='ENOENT')return;throw e}
  for(const e of entries){
   if(depth<3&&e.isDirectory()&&/^\d{2,4}$/.test(e.name))collect(path.join(dir,e.name),depth+1)
   if(e.isFile()&&/^rollout-.*\.jsonl$/.test(e.name))files.add(path.join(dir,e.name))
  }
 }
 function read(file,now){
  const stat=fs.statSync(file)
  let s=states.get(file)
  if(stat.mtimeMs<now-stale){states.delete(file);manager.active.delete(file);files.delete(file);return}
  if(s&&(stat.size<s.pos||s.ino!==stat.ino)){s=null;manager.active.delete(file)}
  if(s?.pos===stat.size)return
  const fd=fs.openSync(file,'r')
  try{
   if(!s){
    s={pos:latest(fd,stat.size,now),ino:stat.ino,tail:Buffer.alloc(0),skip:false}
    states.set(file,s)
   }
   const buf=Buffer.allocUnsafe(block)
   while(s.pos<stat.size){
    const n=fs.readSync(fd,buf,0,Math.min(block,stat.size-s.pos),s.pos)
    if(!n)break
    let i=0
    while(i<n){
     const j=buf.subarray(0,n).indexOf(10,i)
     const part=buf.subarray(i,j<0?n:j)
     if(s.tail.length+part.length>maxLine)s.skip=true
     if(!s.skip){
      const bytes=s.tail.length?Buffer.concat([s.tail,part]):part
      if(j<0)s.tail=Buffer.from(bytes)
      else if(bytes.length){
       let event
       try{event=JSON.parse(bytes.toString())}catch{}
       if(event)manager.record(file,event)
      }
     }
     if(j<0)break
     s.skip=false;s.tail=Buffer.alloc(0);i=j+1
    }
    s.pos+=n
   }
  }finally{fs.closeSync(fd)}
 }
 return function scan(){
  const now=Date.now()
  if(now>=refresh){collect(root,0);refresh=now+5000}
  for(const file of files)try{read(file,now)}catch(e){
   if(e.code==='ENOENT'){files.delete(file);states.delete(file);manager.active.delete(file)}
  }
  for(const [file,a] of manager.active)if(now-a.time>stale){manager.active.delete(file);states.delete(file);files.delete(file)}
 }
}
