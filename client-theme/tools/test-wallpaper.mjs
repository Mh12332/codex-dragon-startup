import {RendererPipe} from '../source/renderer-pipe.mjs';
import renderer from './renderer-source.cjs';
import {readFile, mkdtemp, writeFile} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import assert from 'node:assert/strict';
const profile=await mkdtemp(join(tmpdir(),'dragon-wall-test-'));
const pipe=new RendererPipe(process.argv[2],['--headless=new','--no-first-run','--disable-extensions','--disable-background-networking','--user-data-dir='+profile,'--window-size=1440,900','about:blank']);
try{
 const id=(await pipe.call('Target.getTargets')).targetInfos.find(t=>t.type==='page').targetId;
 const {sessionId}=await pipe.call('Target.attachToTarget',{targetId:id,flatten:true});
 const call=(m,p)=>pipe.call(m,p,sessionId);
 const evaluate=async expression=>{
   const r=await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});
   if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
   return r.result.value;
 };
 const html='<style>body{margin:0;display:flex;color:#263554;background:#f1edff;--color-surface:#f1edff;--color-surface-secondary:#f1edff;font:16px Microsoft YaHei UI}aside{width:264px;height:840px}nav{padding:40px 24px;line-height:3}main{width:1176px;height:840px}.thread-scroll-container{height:670px}article{max-width:630px;margin:150px auto}textarea{box-sizing:border-box;width:650px;display:block;margin:auto;padding:24px;border-radius:23px;border:none;background:#f6f2ff;font:16px Microsoft YaHei UI}</style><aside class="app-shell-left-panel"><nav class="sidebar-navigation">Codex<br>新聊天<br>项目<br>龙娘外观</nav></aside><main><section class="thread-scroll-container"><article><h2>今天想做点什么？</h2>试试在这里阅读一段文字。中央区域降低壁纸强度，边缘保留光影。</article></section><div class="composer-surface-chrome"><textarea placeholder="和 Codex 一起工作"></textarea></div></main>';
 await evaluate('document.body.innerHTML='+JSON.stringify(html));
 const source=renderer(process.argv[3]==='--bundle');
 const image=async name=>'data:image/png;base64,'+(await readFile(new URL('../assets/intro-'+name+'.png',import.meta.url))).toString('base64');
 const photo={enabled:true,strength:50,blur:5,fit:'cover',x:0,y:50,zoom:100,fadeMode:'auto',hash:'A'};
 const opts={mode:'independent',chat:photo,sidebar:{...photo,hash:'B',strength:30,blur:10,x:79},reading:68,readWidth:58,edge:115,frost:86};
 const first=await evaluate('('+source+')('+JSON.stringify({...opts,images:{chat:await image('eye'),sidebar:await image('portrait')}})+')');
 assert(first.applied && first.sidebar);
 const update=data=>evaluate('globalThis.__codexDragonWallpaper.set('+JSON.stringify(data)+')');
 const next=await update({...opts,reading:74});
 assert(next.applied && next.sidebar);
 assert((await evaluate("document.querySelector('#dragon-chat-wallpaper>div').style.maskImage")).includes('0.26'));
 await writeFile(new URL('../bin/workspace-v2.png',import.meta.url),Buffer.from((await call('Page.captureScreenshot',{format:'png'})).data,'base64'));
 assert((await update({...opts,mode:'shared'})).sidebar);
 await call('Emulation.setDeviceMetricsOverride',{width:1302,height:793,deviceScaleFactor:1,mobile:false});
 const crowded='<style>body{margin:0;display:flex;background:#f2edfa;color:#253659;--color-surface:#efe9fc;--color-surface-secondary:#f3edf6;font:15px Microsoft YaHei UI}aside{width:297px;height:793px}nav{padding:16px 14px;height:761px;overflow:auto;background:#f6f3ff}nav button{background:transparent;color:inherit;border:0;display:block;padding:0 14px;height:36px;font:inherit}main{width:1005px;height:793px;position:relative}.thread-scroll-container{height:793px;overflow-y:auto}article{margin:0 100px;padding-top:82px;line-height:2;min-height:1300px}header{position:absolute;inset:0 0 auto;height:46px;line-height:46px;padding-left:22px;z-index:2} [data-app-shell-fade]{position:absolute;top:46px;width:100%;height:58px;background:linear-gradient(#fff,transparent);z-index:1}</style><aside class="app-shell-left-panel"><nav class="sidebar-navigation"><h3>ChatGPT</h3>项目'+Array.from({length:32},(_,n)=>'<button>项目记录　'+(n+1)+'</button>').join('')+'</nav></aside><main><header>优化美化程序片头效果</header><div data-app-shell-fade="true" class="bg-[image:var(--app-shell-content-fade)]" aria-hidden="true"></div><section class="thread-scroll-container"><article><h3>聊天工作区</h3>滚动时，正文从标题下方渐入。<br>固定侧栏中的项目保持可点击。<br>图层与滚动内容相互独立。</article></section></main>';
 await evaluate('document.body.innerHTML='+JSON.stringify(crowded));
 const art={...opts,mode:'art',chat:{...photo,strength:63},reading:49,readWidth:57,edge:95,sidebar:{...photo,strength:52,zoom:200,blur:0},crown:{design:"aurora",hue:"dawn",level:62}};
 const iris=await update({...art,images:{sidebar:await image('eye')}});
 assert(iris.applied && iris.sidebar);
 const styleOf=(selector,name)=>evaluate("getComputedStyle(document.querySelector("+JSON.stringify(selector)+"))["+JSON.stringify(name)+"]");
 assert.equal(await styleOf('[data-app-shell-fade]','visibility'),'hidden');
 assert.notEqual(await styleOf('.thread-scroll-container','maskImage'),'none');
 assert.equal(await styleOf('#dragon-sidebar-wallpaper>div','backgroundSize'),'594px 334.125px');
 assert.equal(await styleOf('#dragon-sidebar-wallpaper','pointerEvents'),'none');
 const glass='#dragon-chat-wallpaper > div:last-child > canvas';
 const glassCount=()=>evaluate("document.querySelectorAll("+JSON.stringify(glass)+").length");
 const glassPixels=()=>evaluate("document.querySelector("+JSON.stringify(glass)+").toDataURL()");
 assert.equal(await glassCount(),1);
 assert.equal(await styleOf(glass,'pointerEvents'),'none');
 assert.equal(await styleOf(glass,'opacity'),'0.62');
 const firstGlass=await glassPixels();
 assert(await evaluate(`(()=>{
    const title=document.querySelector("header");
    title.dataset.pageToolbar="1";
    const button=document.createElement("button");
    button.textContent="共享"; button.style.cssText="position:absolute;right:18px;top:7px;height:32px";
    title.append(button);
    const r=button.getBoundingClientRect();
    return document.elementFromPoint(r.x+10,r.y+10)===button;
 })()`),"toolbar buttons stay reachable");
 await evaluate(`(()=>{
    window.headerSample=document.querySelector(${JSON.stringify(glass)});
    window.headerResets=0;
    window.headerObserver=new MutationObserver(records=>window.headerResets+=records.length);
    headerObserver.observe(headerSample,{attributes:true,attributeFilter:["width","height"]});
 })()`);
 await update({...art,crown:{...art.crown,level:21}});
 assert(await evaluate(`headerSample===document.querySelector(${JSON.stringify(glass)})`),"opacity must reuse the header");
 assert.equal(await evaluate("headerObserver.disconnect(); headerResets"),0,"opacity must not reset the canvas");
 assert.equal(await glassPixels(),firstGlass,"intensity changes only composite opacity");
 assert.equal(await styleOf(glass,'opacity'),'0.21');
 const signatures=new Set([firstGlass]);
 for(const [design,hue] of [['aurora','violet'],['aurora','rose'],['lunar','glacier'],['line','dawn']]){
   await update({...art,crown:{design,hue,level:62}});
   signatures.add(await glassPixels());
 }
 assert.equal(signatures.size,5,"palette and geometry choices must render different artwork");
 for(const crown of [{...art.crown,level:0},{...art.crown,design:"classic"}]){
    assert((await update({...art,crown})).applied);
    assert.equal(await glassCount(),0,"classic and disabled designs leave native toolbar");
 }
 await update(art);
 await evaluate("document.querySelector('header').style.height='62px'");
 const frames=()=>evaluate("new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve(true)))))");
 await frames();
 assert.equal(await styleOf(glass,'height'),'80px');
 assert((await styleOf('.thread-scroll-container','maskImage')).includes("62px"));
 await evaluate("document.querySelector('header').style.height='46px'");
 await frames();
 await evaluate("document.querySelector("+JSON.stringify(glass)+").remove();globalThis.__codexDragonWallpaper.layout()");
 await frames();
 assert.equal(await glassPixels(),firstGlass,"recover lost glass layer");
 await evaluate("document.body.style.setProperty('--color-surface','#171329')");
 await frames();assert.notEqual(await glassPixels(),firstGlass,"follow client palette");
 await evaluate("document.body.style.removeProperty('--color-surface')");
 await frames();assert.equal(await glassPixels(),firstGlass);
 await evaluate("document.querySelector('main').style.width='318px'");
 await frames();
 assert.equal(await styleOf(glass,'width'),'318px');
 assert.equal(await evaluate(`(()=>{const b=document.querySelector("header button"),r=b.getBoundingClientRect();return document.elementFromPoint(r.x+4,r.y+4)===b})()`),true);
 await evaluate(`(()=>{
    const main=document.querySelector("main");
    main.style.removeProperty("width");
    window.savedTitle=main.querySelector("header");
    savedTitle.remove();
    main.style.setProperty("--app-shell-header-height","54px");
 })()`);
 await frames();
 assert.equal(await styleOf(glass,'height'),'72px',"recognize the native overlapping title fade");
 await evaluate(`(()=>{
    window.savedFade=document.querySelector("[data-app-shell-fade]");
    savedFade.remove();
    const code=document.createElement("div");
    code.className="monaco-editor";
    code.innerHTML='<div data-page-toolbar style="position:absolute;inset:0 0 auto;height:46px"></div>';
    document.querySelector("main").append(code);
 })()`);
 await frames();
 assert.equal(await glassCount(),0,"a code toolbar alone must not create an accent");
 await evaluate(`(()=>{
    const main=document.querySelector("main");
    main.querySelector(".monaco-editor").remove();
    main.style.removeProperty("--app-shell-header-height");
    main.prepend(savedTitle,savedFade);
    delete window.savedTitle; delete window.savedFade;
 })()`);
 await frames();assert.equal(await glassPixels(),firstGlass);
 console.log("PASS glass toolbar / controls / palettes / opacity / resize / recovery");
 await evaluate("document.querySelector('nav').scrollTop=120;document.querySelector('section').scrollTop=35");
 await new Promise(r=>setTimeout(r,250));
 await writeFile(new URL('../bin/sidebar-fix.png',import.meta.url),Buffer.from((await call('Page.captureScreenshot',{format:'png'})).data,'base64'));
 // Instrument only the mock document to catch unnecessary full-page scans.
 const scans=await evaluate(`(async()=>{
    const frame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
    const original=document.querySelectorAll, article=document.querySelector("article");
    let count=0;
    document.querySelectorAll=function(...args){count++;return original.apply(this,args)};
    try {
        for(let i=0;i<12;i++){
            const token=document.createElement(i%2?"span":"code");
            token.className="token";token.textContent="x";article.append(token);
            await frame();token.remove();
        }
        await frame();await frame();return count;
    } finally {delete document.querySelectorAll}
 })()`);
 assert.equal(scans,0,"inline streaming should not scan the document for wallpaper targets");
 await evaluate("const marker=document.createElement('span');marker.dataset.orbitProfile='1';marker.textContent='Dot';document.querySelector('article').append(marker)");
 await new Promise(r=>setTimeout(r,250));
 assert.equal(await evaluate("document.querySelectorAll('.dragon-wallpaper-layer').length"),0,"inline Dot markers must still hide the wallpaper");
 await evaluate("document.querySelector('[data-orbit-profile]').remove()");
 await new Promise(r=>setTimeout(r,250));
 assert.equal(await styleOf('[data-app-shell-fade]','visibility'),'hidden');
 console.log('PASS streamed tokens / inline Dot marker / automatic recovery');
 const solo=await update({...art,chat:{enabled:false}});
 assert(!solo.applied && solo.sidebar);
 assert.equal(await styleOf('[data-app-shell-fade]','visibility'),'visible');
 assert.equal(await styleOf('.thread-scroll-container','maskImage'),'none');
 assert.equal(await glassCount(),0);
 assert.equal(await evaluate("document.querySelector('section').style.getPropertyValue('--dragon-title-height')"),"");
 await update({...opts,images:{chat:await image('eye'),sidebar:await image('portrait')}});
 assert.notEqual(await styleOf('#dragon-sidebar-wallpaper>div:last-child','backgroundImage'),'none');
 console.log('PASS dense sidebar / current header / scroll / art alone / switch back');
 const count=()=>evaluate("document.querySelectorAll('.dragon-wallpaper-layer').length");
 await call('Emulation.setEmulatedMedia',{features:[{name:'forced-colors',value:'active'}]});
 await new Promise(r=>setTimeout(r,250));assert.equal(await count(),0);
 await call('Emulation.setEmulatedMedia',{features:[]});
 await new Promise(r=>setTimeout(r,250));assert((await count())>0);
 // A client view can transition to and from Dot on the same DOM nodes.
 // Don't insert a helper child or call layout(), either would hide a missed mutation.
 await evaluate("document.body.setAttribute('data-orbit-profile','1')");
 await new Promise(r=>setTimeout(r,250));assert.equal(await count(),0);
 await evaluate("document.body.removeAttribute('data-orbit-profile')");
 await new Promise(r=>setTimeout(r,250));assert((await count())>0);
 await update({mode:'off',chat:{enabled:false}});assert.equal(await count(),0);
 console.log('PASS independent / cached adjustment / shared / forced colors / Dot / disabled');
}finally{await pipe.call('Browser.close').catch(()=>{});}
