// node tools/build-playground.cjs [--bundle]
// One portable file. The only inputs are the synthetic fixture, release renderer,
// the WPF preset tables and the ten approved story illustrations.
"use strict";
const fs=require("node:fs"),path=require("node:path"),crypto=require("node:crypto"),assert=require("node:assert/strict");
const file=name=>path.resolve(__dirname,"..",name);
const read=name=>fs.readFileSync(file(name),"utf8").replace(/\r\n?/g,"\n");
const fixture=read("tools/workspace-fixture.html");
const renderer=require("./renderer-source.cjs")(process.argv.includes("--bundle")).replace(/\r\n?/g,"\n");
const gallery=read("source/StudioGallery.cs"),story=read("source/StudioGalleryStories.cs"),studio=read("source/DragonStudio.cs");
const list=(text,name)=>JSON.parse("["+text.match(new RegExp("\\b"+name+"\\s*=\\s*\\{([^}]+)\\}"))[1].replace(/(^|,)\s*\.(\d)/g,"$10.$2")+"]");
const first=Number(gallery.match(/\bStoriesStart\s*=\s*(\d+)/)[1]);
const offset=first-Number(gallery.match(/\bCharacterStart\s*=\s*(\d+)/)[1]);
const [keys,names,notes]=["galleryKeys","galleryNames","galleryHints"].map(k=>list(gallery,k).slice(first,first+10));
assert.deepEqual(keys,["pudding","whale","friday","bug","soda","cat","office","enter","quest","roof"]);
const heights=list(gallery,"focalY").slice(offset,offset+10);
const pixel=new Set([...studio.match(/\bo\.PixelTrim=([^;]+)/)[1].matchAll(/"(\w+)"/g)].map(m=>m[1]));
const fields=["Motifs","Hues","Crowns","Strength","Reading","Light","Scales","Styles"].map(k=>list(story,"Story"+k));
assert([heights,names,notes,...fields].every(a=>a.length===10));
const themes=keys.map((key,i)=>{
    const [motif,hue,design,strength,reading,level,portraitScale,style]=fields.map(a=>a[i]);
    return {key,name:names[i],note:notes[i],style,
        src:"data:image/png;base64,"+fs.readFileSync(file("assets/astra-"+key+".png")).toString("base64"),
        config:{mode:"shared",chat:{enabled:true,hash:key,strength,zoom:100,x:82,y:Math.round(heights[i]*100),blur:0,fit:"cover",fadeMode:"native"},
            sidebar:{enabled:false},reading,readWidth:48,edge:115,frost:94,crown:{design,hue,level},
            workspace:{mode:"full",framing:true,messages:true,composer:true,sidebar:true,energyMetrics:true,
                pixel:pixel.has(key),motif,portraitScale}}};
});
const stylesheet=String.raw`
html{background:#11111e}
body{--paper:#1a1b2b;--accent:#c5bcff;--highlight:#383458;--surface2:#27283c;display:flex;flex-direction:column;overflow:hidden;height:100dvh;min-height:0;color-scheme:dark}
body.light{--paper:#fff;--accent:#59449c;--highlight:#ebe7ff;--surface2:#f2f2fa;color-scheme:light}
#stage{display:flex;flex:auto;min-height:0;position:relative;overflow:hidden}
#stage aside{min-height:0}
#desk,#art,#art *{box-sizing:border-box}
#desk{flex:none;position:relative;background:var(--paper);color:var(--color-text-foreground);border-bottom:1px solid var(--line);padding:0 20px}
#desk .inner,#desk .picker,#desk .modes,#desk .actions,#desk .brand,#art .controls{display:flex;align-items:center;gap:8px}
#desk .inner{min-height:70px;gap:clamp(10px,1.05vw,22px)}
#desk .brand{gap:10px;min-width:158px}
#desk .brand strong{font:600 16px/1.3 "Segoe UI",sans-serif;display:block}
#desk small,#art small{display:block;letter-spacing:.07em;color:var(--muted);font-size:11px;line-height:1.5}
#desk .logo{width:37px;height:37px;stroke-width:1.5;color:var(--accent)}
#desk button,#art button,#desk select{display:flex;border:1px solid transparent;border-radius:10px;align-items:center;gap:6px;padding:0 11px;height:35px;justify-content:center;font:500 13px/1.2 "Microsoft YaHei UI",sans-serif;white-space:nowrap;cursor:pointer}
#desk select,#desk .picker,#desk .actions,#desk .modes{color:inherit;background:var(--surface2);border-radius:12px}
#desk select{padding:0 6px}
#select{width:154px}
#desk .picker,#desk .actions,#desk .modes{gap:2px;padding:3px}
#desk .actions{margin-left:auto}
#desk .actions button[aria-pressed=true],#desk .modes button[aria-pressed=true],#desk button:hover,#desk select:hover{color:var(--accent);background:var(--highlight)}
#desk button:focus-visible,#desk select:focus-visible,#art button:focus-visible,#stage button:focus-visible{outline:2px solid var(--accent);outline-offset:1px}
#desk .picker button,#desk #collapse{width:32px;padding:0}
#desk #openart{background:var(--highlight);color:var(--accent);font-weight:600}
#desk #folded{display:none}
#desk button svg,#art button svg{width:16px;height:16px}
#desk.fold .inner{min-height:36px;display:flex;gap:14px}
#desk.fold .inner>*:not(#folded,#collapse){display:none}
#desk.fold #folded{display:block;color:var(--muted);font-size:12px;margin-left:auto}
#desk.fold #collapse svg{transform:rotate(180deg)}
#stage .ProseMirror{caret-color:var(--accent)}
#stage .ProseMirror:focus{outline:none}
#stage button,#stage a,#stage [role=button]{cursor:default}
#stage main{display:grid;grid-template-rows:46px minmax(0,1fr) auto;grid-template-columns:minmax(0,1fr)}
#stage header{position:relative;grid-row:1}
#stage .thread-scroll-container{grid-row:2;min-height:0;mask-image:linear-gradient(transparent,black 11px,black calc(100% - 20px),transparent)}
#stage [data-thread-scroll-footer]{position:relative;grid-row:3}
#stage .turn{padding-top:29px;padding-bottom:22px}
@media(max-width:1040px){#stage .turn{padding-top:17px}}
#art{margin:auto;background:#10111a;color:#f6f6ff;padding:0;border:1px solid #ffffff26;max-height:98dvh;max-width:98vw;width:max-content;overflow:auto;border-radius:15px;box-shadow:0 30px 100px #0008}
#art::backdrop{background:#070811ee}
#art img{display:block;max-height:calc(96dvh - 102px);width:auto;max-width:97vw;height:auto;object-fit:contain;margin:auto}
#art .controls{margin:12px 17px;gap:9px}
#art .copy{flex:auto;min-width:0}
#art strong{font-size:17px}
#art small{color:#c3c0d3;letter-spacing:0;font-size:13px}
#art button{background:#29293c;color:white}
#art button:hover{background:#494765}
#artRune{color:#cec5ff;margin-left:12px;font-size:12px}
[hidden]{display:none!important}
@media(max-width:1490px){#desk{padding:0 12px}#desk .inner{gap:9px}#desk button{padding:0 8px}#desk .brand{min-width:154px;gap:8px}}
@media(max-width:900px){#desk .brand{display:none}}
@media(max-width:710px){#desk{padding:0 8px}#desk .inner{flex-wrap:wrap;justify-content:center;padding:8px 0;gap:6px}
#desk .picker{flex:1;min-width:0;max-width:236px}#select{flex:1;min-width:0;width:auto}
#desk .actions{order:2;flex-basis:100%;justify-content:center;margin:0;background:none;padding:0}
#desk .actions button{height:30px;min-width:70px}#desk.fold .inner{padding:0}
#art .controls{margin:9px;flex-wrap:wrap;justify-content:center}#art .copy{flex-basis:100%;text-align:center}
#art img{max-height:calc(96dvh - 156px)}.turn .markdown{font-size:14px}#stage .bubble{font-size:14px}}
@media(max-width:490px){#desk .modes button{width:34px;padding:0}#desk .modes span{display:none}}
@media(max-height:565px){#desk .inner{padding:2px 0;min-height:45px}#stage .context{display:none}#stage .ProseMirror{min-height:24px}#stage [data-composer-body]{padding:6px}#stage h2{font-size:17px}}
`;
const bar=String.raw`
<div id="desk" role="region" aria-label="本地交互体验">
 <div class="inner">
  <div class="brand"><svg class="logo" viewBox="0 0 40 40" aria-hidden="true"><circle cx="20" cy="20" r="13"/><ellipse cx="20" cy="20" rx="20" ry="7" transform="rotate(-38 20 20)"/><path d="M19 9q1 10 9 10-8 1-9 10-1-9-9-10 8 0 9-10" fill="currentColor" stroke="none"/><circle cx="32" cy="9" r="3" fill="#ffd18b" stroke="none"/></svg><div><strong>Codex Dragon</strong><small>4.2　离线体验</small></div></div>
  <div class="picker"><button id="back" aria-label="上一套" title="上一套 · ←"><i data-symbol="back"></i></button><select id="select" aria-label="主题"></select><button id="next" aria-label="下一套" title="下一套 · →"><i data-symbol="next"></i></button></div>
  <div class="modes"><button id="light" aria-label="切换浅色" title="切换浅色"><i data-symbol="sun"></i><span>浅色</span></button><button id="openart" aria-label="查看原画" title="查看原画"><i data-symbol="image"></i><span>原画</span></button></div>
  <div class="actions" role="group" aria-label="聊天装饰">
    <button data-style="full" aria-pressed="true">完整装饰</button>
    <button data-style="quiet" aria-pressed="false">轻装饰</button>
    <button data-style="off" aria-pressed="false">仅壁纸</button>
  </div>
  <span id="folded"></span>
  <button id="collapse" aria-label="收起控制栏" title="收起控制栏" aria-expanded="true"><i data-symbol="fold"></i></button>
 </div>
</div>
`;
const viewer=String.raw`
<dialog id="art" aria-labelledby="artName">
  <img id="picture" alt="">
  <div class="controls">
    <div class="copy"><strong id="artName"></strong><span id="artRune"></span><small id="artHint"></small></div>
    <button id="artPrev" aria-label="上一张"><i data-symbol="back"></i></button>
    <button id="artNext" aria-label="下一张"><i data-symbol="next"></i></button>
    <button id="closeart">返回聊天</button>
  </div>
</dialog>
`;

function boot(themes,render){
    const $=id=>document.getElementById(id);
    const paths={
        back:"M15 5 8 12l7 7",next:"M9 5l7 7-7 7",fold:"M5 15l7-7 7 7",
        image:"M4 4h16v16H4ZM4 17l5-6 5 5 2-2 4 4M16 8a1 1 0 1 0 0 2a1 1 0 1 0 0-2",
        sun:"M17 12a5 5 0 1 0-10 0a5 5 0 1 0 10 0M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1",
    };
    for(const item of document.querySelectorAll("[data-symbol]")){
        const svg=document.createElementNS("http://www.w3.org/2000/svg","svg");
        const path=document.createElementNS(svg.namespaceURI,"path");
        svg.setAttribute("viewBox","0 0 24 24");svg.setAttribute("aria-hidden","true");
        path.setAttribute("d",paths[item.dataset.symbol]);svg.append(path);item.replaceWith(svg);
    }
    const sample=document.querySelector(".ProseMirror");
    let index=0,revision=0,mode="full";
    const showPicture=()=>{
        const t=themes[index];
        $("picture").src=t.src;$("picture").alt=t.name+" · "+t.note;
        $("artName").textContent=t.name;$("artHint").textContent=t.note;
        $("artRune").textContent=t.style+"　"+String(index+1).padStart(2,"0")+" / 10";
    };
    themes.forEach((t,i)=>$("select").add(new Option(String(i+1).padStart(2,"0")+"　"+t.name,i)));
    async function refresh(){
        const turn=++revision,t=themes[index],day=document.body.classList.contains("light");
        $("select").value=index;
        $("folded").textContent="离线体验　·　"+t.name;
        const scheme=day?"深色":"浅色";
        $("light").querySelector("span").textContent=scheme;
        $("light").title="切换"+scheme;
        $("light").setAttribute("aria-label",$("light").title);
        if($("art").open)showPicture();
        const c=t.config;
        const result=await render({...c,chat:{...c.chat},sidebar:{...c.sidebar},images:{chat:t.src},
            workspace:{...c.workspace,mode}});
        if(turn!==revision)return;
        if(result.applied)Object.assign($("stage").dataset,{applied:t.key,mode});
    }
    function advance(step){index=(index+step+themes.length)%themes.length;refresh();}
    $("back").onclick=$("artPrev").onclick=()=>advance(-1);
    $("next").onclick=$("artNext").onclick=()=>advance(1);
    $("select").onchange=()=>{index=$("select").selectedIndex;refresh();};
    $("light").onclick=()=>{document.body.classList.toggle("light");refresh();};
    const styles=[...document.querySelectorAll("#desk [data-style]")];
    for(const choice of styles)choice.onclick=()=>{
        mode=choice.dataset.style;
        for(const b of styles)b.setAttribute("aria-pressed",String(choice===b));
        refresh();
    };
    $("collapse").onclick=()=>{
        const hidden=$("desk").classList.toggle("fold");
        $("collapse").setAttribute("aria-expanded",String(!hidden));
        $("collapse").title=hidden?"展开控制栏":"收起控制栏";
        $("collapse").setAttribute("aria-label",$("collapse").title);
    };
    $("openart").onclick=()=>{showPicture();$("art").showModal();};
    $("closeart").onclick=()=>$("art").close();
    $("art").onclick=e=>{if(e.target===$("art"))$("art").close();};
    document.addEventListener("keydown",e=>{
        if(e.defaultPrevented||e.altKey||e.metaKey||e.ctrlKey||
            e.target.closest('select,input,textarea,[contenteditable]'))return;
        if(e.key==="ArrowRight"||e.key==="ArrowLeft"){e.preventDefault();advance(e.key==="ArrowLeft"?-1:1);}
    });
    sample.dataset.placeholder="离线预览 · 可用左右方向键切换主题";
    sample.setAttribute("aria-label","只读示例输入框，不会发送任何消息");
    sample.setAttribute("aria-readonly","true");
    sample.addEventListener("keydown",e=>{if(e.key==="Escape")sample.blur();});
    for(const event of ["paste","drop","dragover","beforeinput","submit"])document.addEventListener(event,e=>e.preventDefault(),true);
    document.querySelectorAll("#stage a").forEach(a=>a.removeAttribute("href"));
    document.querySelectorAll("#stage button").forEach(b=>{b.type="button";b.tabIndex=-1;b.setAttribute("aria-disabled","true");});
    document.querySelector(".context .right").textContent="离线演示 · 不发送";
    refresh();
}

const fixtureBody=fixture.slice(fixture.indexOf("<aside"),fixture.indexOf("<script>"));
const svgSetup=fixture.match(/<script>([\s\S]*?)<\/script>/)[1];
const script=svgSetup+"\n;("+boot.toString()+")("+JSON.stringify(themes).replace(/</g,"\\u003c")+",("+renderer+"));\n";
assert(!script.match(/<\/script/i));
const digest=crypto.createHash("sha256").update(script).digest("base64");
const csp="default-src 'none'; script-src 'sha256-"+digest+"'; style-src 'unsafe-inline'; img-src data:; connect-src 'none'; base-uri 'none'; form-action 'none'; object-src 'none'";
const html=['<!doctype html><html lang="zh-CN"><head><meta charset="UTF-8">',
    '<meta http-equiv="Content-Security-Policy" content="'+csp+'">',
    '<meta name="viewport" content="width=device-width,initial-scale=1">',
    '<title>Codex Dragon 4.2 · 聊天主题体验</title>',fixture.match(/<style>[\s\S]*?<\/style>/)[0],
    '<style>',stylesheet,'</style></head><body>',bar,'<div id="stage" data-app-shell-workspace>',fixtureBody,'</div>',viewer,
    '<script>'+script+'</script></body></html>'].join("\n");
const dest=file("bin/聊天体验-4.2.html");
fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,html);
console.log("Built "+dest+" ("+Math.ceil(fs.statSync(dest).size/1048576)+" MiB)");
