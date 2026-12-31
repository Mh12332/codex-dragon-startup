// node tools/build-playground.cjs [--bundle]
// A portable, offline file with the WPF preset catalog and release renderer.
"use strict";
const fs=require("node:fs"),path=require("node:path"),crypto=require("node:crypto"),assert=require("node:assert/strict");
const file=name=>path.resolve(__dirname,"..",name);
const read=name=>fs.readFileSync(file(name),"utf8").replace(/\r\n?/g,"\n");
const fixture=read("tools/workspace-fixture.html");
const renderer=require("./renderer-source.cjs")(process.argv.includes("--bundle")).replace(/\r\n?/g,"\n");
const source="bin/appearances44/catalog.json";
const version="4.8.0";
if(!fs.existsSync(file(source)))throw Error("缺少主题目录，请在仓库根目录运行 .\\client-theme\\build.ps1 -Catalog -SkipInstall");
const catalog=JSON.parse(read(source).replace(/^\uFEFF/,""));
const sharp=require("sharp");
const uri=(type,data)=>"data:"+type+";base64,"+data.toString("base64");

// Read the original poster and loop duration from each shipped MP4. The
// static reading mode and motion reduction use only the embedded JPEG.
function movie(bytes){
    const marker=bytes.indexOf("covr"),header=bytes.indexOf("mvhd");
    assert(marker>=4 && header>=4 && bytes.toString("ascii",marker+8,marker+12)==="data");
    const cover=bytes.subarray(marker+20,marker+4+bytes.readUInt32BE(marker+4));
    assert(cover.readUInt16BE(0)===0xffd8 && cover.readUInt16BE(cover.length-2)===0xffd9);
    const v=bytes[header+4],scale=header+(v?24:16);
    const ticks=v?Number(bytes.readBigUInt64BE(scale+4)):bytes.readUInt32BE(scale+4);
    const seconds=Math.round(ticks/bytes.readUInt32BE(scale));
    assert(seconds>0 && Number.isFinite(seconds));
    return {src:uri("image/jpeg",cover),movie:uri("video/mp4",bytes),seconds};
}

async function collect(){
    assert(catalog.length===51 && catalog.some(t=>t.key==="lunasol"),"请重新导出本版主题目录");
    assert(catalog.every(t=>Number.isInteger(t.groupIndex) && t.groupIndex>=0),"缺少主题系列顺序");
    const themes=[],assets={};
    // Use the same series order as the settings menu and retain the gallery's
    // page order inside each series. Luna and Sol stay on the welcome screen.
    const ordered=[...catalog].sort((a,b)=>a.groupIndex-b.groupIndex || Number(b.key==="lunasol")-Number(a.key==="lunasol"));
    for(const {key,name,group,hint,style,asset,payload} of ordered){
        assert(group && hint && style && payload.workspace?.tones?.light && payload.workspace?.tones?.dark,key+" incomplete catalog");
        assert(/^[\w.-]+\.(png|jpg|mp4)$/i.test(asset) && !payload.images);
        if(!assets[asset]){
            const input=file("assets/"+asset);
            // Compress a single illustration at a time without resizing it,
            // changing the originals or duplicating shared art in the HTML.
            assets[asset]=/\.mp4$/i.test(asset)?movie(fs.readFileSync(input)):
                {src:uri("image/webp",await sharp(input).webp({quality:94,effort:4}).toBuffer())};
        }
        themes.push({key,name,group,note:hint,style,asset,config:payload});
    }
    return {themes,assets,version};
}

const stylesheet=String.raw`
html{background:#12101f}
body{--paper:#1c192c;--accent:#d2bef9;--highlight:#403653;--surface2:#292439;--sun:#ff8665;--gold:#ffe081;--chrome-border:#ffffff13;
    color-scheme:dark;display:flex;flex-direction:column;overflow:hidden;height:100dvh;min-height:0}
body.light{--paper:#fffdfb;--accent:#5d419b;--highlight:#eee8fe;--surface2:#f4f1f6;--sun:#b83124;--gold:#8d5014;--chrome-border:#32173b14;color-scheme:light}
body,body.light{
    --muted:color-mix(in srgb,var(--color-text-foreground) 76%,var(--paper));
    --surface2:color-mix(in srgb,var(--paper) 93%,var(--accent));
    --highlight:color-mix(in srgb,var(--paper) 83%,var(--accent));
}
#stage{display:flex;flex:auto;min-height:0;overflow:hidden;position:relative}
#stage aside{min-height:0}
#desk{flex:none;padding:0 clamp(12px,1.7vw,30px);color:var(--color-text-foreground);
    border-bottom:1px solid var(--chrome-border);
    background:radial-gradient(ellipse 320px 120px at 0% 14%,color-mix(in srgb,var(--accent) 9%,transparent),transparent),
        linear-gradient(100deg,transparent 64%,color-mix(in srgb,var(--sun) 4%,transparent)),var(--paper)}
#desk .inner,#desk .picker,#desk .modes,#desk .actions,#desk .brand,#art .controls{display:flex;align-items:center;gap:8px}
#desk .inner{min-height:68px;gap:clamp(10px,1vw,18px)}
#desk .brand{gap:11px;min-width:178px}
#desk .brand strong{font:600 16px/1.3 "Segoe UI",sans-serif;display:block}
#desk small,#art small{display:block;color:var(--muted);font-size:11px;line-height:1.6;letter-spacing:.07em}
#desk .logo{width:43px;height:43px;color:var(--accent);stroke-width:1.2}
#desk button,#art button,#desk select{display:flex;align-items:center;justify-content:center;gap:6px;box-sizing:border-box;
    border:1px solid transparent;border-radius:9px;padding:0 11px;height:34px;cursor:pointer;white-space:nowrap;
    font:500 13px/1.25 "Microsoft YaHei UI",sans-serif;color:inherit}
#desk :is(.picker,.actions,.scheme){gap:2px;padding:3px;background:var(--surface2);border:1px solid var(--chrome-border);border-radius:13px}
#desk .scheme{display:flex;align-items:center;gap:4px;padding-left:9px;color:var(--muted)}
#desk select{padding:0 6px;background:var(--surface2);color:var(--color-text-foreground)}
#desk #select{width:154px;font-weight:600;letter-spacing:.03em}
#desk #scheme{width:94px;padding:0 2px}
#desk .actions{margin-left:auto}
#desk .actions button{color:var(--muted)}
#desk .actions button[aria-pressed=true]{box-shadow:inset 0 0 0 1px color-mix(in srgb,var(--accent) 26%,transparent),0 1px 4px #19092816}
#desk .actions button[aria-pressed=true],#desk button:enabled:hover,#desk select:hover{color:var(--accent);background:var(--highlight)}
#desk :focus-visible,#art :focus-visible,#stage button:focus-visible{outline:2px solid var(--accent);outline-offset:1px}
#desk .picker button,#desk #collapse{width:32px;padding:0}
#desk #openart{border-color:var(--chrome-border);background:var(--highlight);color:var(--accent);font-weight:600;height:40px}
#desk #motion{min-width:96px;padding-inline:5px}
#desk #adaptive{color:var(--muted);border:1px solid var(--chrome-border)}
#desk #adaptive[aria-pressed=true]{color:var(--accent);background:var(--highlight);border-color:currentColor}
#desk #adaptive[data-paused=true]{color:var(--sun)}
#desk #adaptive:disabled{opacity:.7;cursor:default}
#desk #motion:disabled,#art #artMotion:disabled{color:var(--muted);cursor:default}
#desk #motion[aria-pressed=true] svg,#art #artMotion[aria-pressed=true] svg{color:var(--sun)}
#desk #openart:hover{border-color:var(--accent)}
#desk #folded{display:none}
#desk button svg,#desk .scheme svg,#art button svg{height:16px;width:16px}
#desk.fold .inner{min-height:34px;display:flex;flex-wrap:nowrap;padding:0;gap:14px}
#desk.fold .inner>*:not(#folded,#collapse){display:none}
#desk.fold #folded{display:block;color:var(--muted);font-size:12px;margin-left:auto;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#desk.fold #collapse{flex:0 0 32px;width:32px}
#desk.fold #collapse svg{transform:rotate(180deg)}
#stage .ProseMirror{caret-color:var(--accent);-webkit-user-modify:read-only}
#stage .ProseMirror:focus{outline:none}
#stage button,#stage a,#stage [role=button]{cursor:default}
#stage main{display:grid;grid-template-rows:46px minmax(0,1fr) auto;grid-template-columns:minmax(0,1fr)}
#stage header{position:relative;grid-row:1}
#stage .thread-scroll-container{grid-row:2;min-height:0;mask-image:linear-gradient(transparent,black 11px,black calc(100% - 20px),transparent)}
#stage [data-thread-scroll-footer]{position:relative;grid-row:3}
#stage .turn{padding-top:29px;padding-bottom:22px}
@media(max-width:1040px){#stage .turn{padding-top:17px}}
#art{margin:auto;background:#161424;color:#fff7f0;display:none;padding:0;border:1px solid #ffffff26;max-height:96dvh;
    max-width:96vw;width:max-content;overflow:auto;border-radius:16px;box-shadow:0 30px 100px #0009}
#art[open]{display:flex;flex-direction:column}
#art::backdrop{background:#070612ed}
#art .media{position:relative;min-height:0;display:flex;justify-content:center}
#art img{display:block;max-height:calc(96dvh - 96px);max-width:calc(96vw - 2px);width:auto;height:auto;object-fit:contain}
#art video{position:absolute;inset:0;width:100%;height:100%;object-fit:contain;background:#161424}
#art .controls{margin:12px 17px;gap:9px}
#art .copy{flex:auto;min-width:0}
#art strong{font-size:17px}
#art small{color:#c3c0d3;letter-spacing:0;font-size:13px}
#art button{background:#322c47;color:white}
#art button:hover{background:#4b4167}
#artRune{color:#d4c2ff;margin-left:12px;font-size:12px}
[hidden]{display:none!important}
@media(max-width:1290px){
    #desk #adaptive span{display:none}
    #desk #adaptive{width:32px;padding:0}
}
@media(max-width:1160px){
    #desk .brand{min-width:40px}#desk .brand div{display:none}
    #desk button{padding:0 8px}#desk .inner{gap:8px}#desk .modes{gap:6px}
}
@media(min-width:721px) and (max-width:965px){
    #desk .inner{min-height:57px;gap:6px}
    #desk .brand,#desk #openart span,#desk .scheme svg{display:none}
    #desk #select{width:142px}#desk .scheme{padding:3px}
    #desk #motion{min-width:77px;font-size:12px}
    #desk .actions button{padding:0 4px}
    #desk #openart{width:36px;padding:0}
}
@media(min-width:721px) and (max-width:795px){
    #desk #select{width:118px}#desk .picker button{width:26px}
}
@media(max-width:720px){
    #desk{padding:0 9px}
    #desk .inner{display:grid;grid-template-columns:minmax(0,1fr) auto auto auto;gap:6px 8px;padding:7px 0}
    #desk .brand{display:none}#select{flex:auto;min-width:0}
    #desk .picker{grid-area:1/1;min-width:0}
    #desk .actions{grid-area:2/1;margin:0;justify-self:start}
    #desk .actions button{padding:0 10px}
    #desk .scheme{grid-area:2/2/3/4;justify-content:center}
    #desk .modes{display:contents}
    #desk #adaptive{grid-area:1/3}
    #desk #openart{grid-area:1/4;padding:0 12px}
    #desk #collapse{grid-area:2/4;width:100%}
    #desk #motion{grid-area:1/2;margin:0 4px;padding:0 4px;justify-self:end;min-width:0}
    #desk .actions,#desk .modes button,#desk .scheme,#desk #collapse{height:34px}
    #desk .actions button,#desk #scheme{height:27px}
    #art .controls{margin:9px;flex-wrap:wrap;justify-content:center;gap:6px}
    #art .copy{flex-basis:100%;text-align:center}
    #art img{max-height:calc(96dvh - 156px)}
    #art button{padding:0 9px}
    #stage .turn .markdown,#stage .bubble{font-size:14px}
}
@media(max-width:475px){
    #desk{padding:0 6px}#desk .inner{gap:5px}
    #desk .scheme svg,#desk #openart span{display:none}
    #desk #openart{width:34px;padding:0}#desk .scheme{padding:2px}
    #desk .actions{width:100%;max-width:211px}#desk .actions button{flex:auto;padding:0 2px;font-size:12px}
    #desk #motion{font-size:12px}
    #desk #select{font-size:12px;letter-spacing:0;padding:0}#desk .picker button{width:26px;flex:none}
    #desk #motion,#desk #adaptive,#desk #openart{height:36px}
    #art .copy strong{font-size:15px}#art small{font-size:12px}
}
@media(max-width:370px){
    #desk #motion svg{display:none}
    #desk #motion{margin:0;padding:0 2px}
}
@media(max-height:565px){
    #desk .inner{min-height:44px;padding:3px 0}
    #stage .context{display:none}#stage .ProseMirror{min-height:24px}#stage [data-composer-body]{padding:6px}
    #stage h2{font-size:17px}
}
/* Leave at least 280px for the actual renderer at 640 × 360. */
@media(max-width:720px) and (max-height:370px){
    #desk .inner{padding:2px 0;row-gap:3px}
    #desk #openart,#desk #adaptive,#desk #motion,#desk .picker,#desk .actions,#desk .scheme,#desk #collapse{height:34px}
    #desk .picker button,#desk #select,#desk #scheme,#desk .actions button{height:26px}
}
`;

const mark='<svg class="logo" viewBox="0 0 48 48" xmlns="http://www.w3.org/2000/svg" fill="none" aria-hidden="true">'+
    '<circle cx="24" cy="24" r="22" fill="#281e47" stroke="#bda8f0" stroke-opacity=".7"/>'+
    '<ellipse cx="24" cy="24" rx="23" ry="9.5" transform="rotate(-24 24 24)" stroke="#ffe299" stroke-opacity=".75"/>'+
    '<path d="M22 8C4 11 4 36 22 38C14 31 14 15 22 8Z" fill="#fdf2dc" stroke="none"/>'+
    '<circle cx="29.5" cy="23.5" r="8" fill="#ff684b" stroke="#ffe08a"/>'+
    '<path d="M29.5 10V13M40 23.5H43M29.5 34V37M37 16L39 14M37 31L39 33" stroke="#ffe08a" stroke-linecap="round"/>'+
    '<circle cx="6" cy="32" r="1.7" fill="#ffe08a" stroke="none"/></svg>';
const bar=`
<div id="desk" role="region" aria-label="离线聊天体验">
 <div class="inner">
  <div class="brand">${mark}<div><strong>Codex Dragon</strong><small>${version}　离线体验</small></div></div>
  <div class="picker">
    <button id="back" aria-label="上一套" title="上一套 · ←"><i data-symbol="back"></i></button>
    <select id="select" aria-label="选择主题"></select>
    <button id="next" aria-label="下一套" title="下一套 · →"><i data-symbol="next"></i></button>
  </div>
  <div class="modes">
    <button id="motion"><i data-symbol="pause"></i><span>动态</span></button>
    <button id="adaptive" aria-pressed="false" aria-label="性能自适应"><i data-symbol="gauge"></i><span>自适应</span></button>
    <button id="openart" aria-label="查看原画" title="查看原画 · F8"><i data-symbol="image"></i><span>原画</span></button>
  </div>
  <div class="actions" role="group" aria-label="聊天装饰">
    <button data-style="full" aria-pressed="true">星辉</button>
    <button data-style="quiet" aria-pressed="false">轻雾</button>
    <button data-style="reading" aria-pressed="false" title="同时预览长时间阅读、弱文字增强与代码阅读保护">长读</button>
    <button data-style="off" aria-pressed="false">仅壁纸</button>
  </div>
  <label class="scheme"><i data-symbol="system"></i>
    <select id="scheme" aria-label="界面明暗">
      <option value="system">跟随系统</option><option value="dark">深色</option><option value="light">浅色</option>
    </select>
  </label>
  <span id="folded"></span>
  <button id="collapse" aria-label="收起控制栏" title="收起控制栏" aria-expanded="true"><i data-symbol="fold"></i></button>
 </div>
</div>
`;
const viewer=`
<dialog id="art" aria-labelledby="artName">
  <div class="media"><img id="picture" alt=""></div>
  <div class="controls">
    <div class="copy"><strong id="artName"></strong><span id="artRune"></span><small id="artHint"></small></div>
    <button id="artMotion"><i data-symbol="pause"></i><span></span></button>
    <button id="artPrev" aria-label="上一张"><i data-symbol="back"></i></button>
    <button id="artNext" aria-label="下一张"><i data-symbol="next"></i></button>
    <button id="closeart">返回聊天</button>
  </div>
</dialog>
`;


function boot({themes,assets,version},render){
    const $=id=>document.getElementById(id);
    const paths={
        back:"M15 5 8 12l7 7",next:"M9 5l7 7-7 7",fold:"M5 15l7-7 7 7",
        gauge:"M3 18a10 10 0 1 1 18 0H3ZM6 12l1 1m5-6v2m0 6 5-5M11 15a1 1 0 1 0 2 0a1 1 0 1 0-2 0",
        image:"M4 4h16v16H4ZM4 17l5-6 5 5 2-2 4 4M16 8a1 1 0 1 0 0 2a1 1 0 1 0 0-2",
        sun:"M17 12a5 5 0 1 0-10 0a5 5 0 1 0 10 0M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1",
        moon:"M19 16A9 9 0 0 1 8 4 9 9 0 1 0 19 16Z",
        system:"M3 4h18v13H3ZM12 17v3M8 20h8",pause:"M8 5v14M16 5v14",play:"M6 4L19 12 6 20Z"
    };
    for(const item of document.querySelectorAll("[data-symbol]")){
        const svg=document.createElementNS("http://www.w3.org/2000/svg","svg");
        const path=document.createElementNS(svg.namespaceURI,"path");
        svg.setAttribute("viewBox","0 0 24 24");svg.setAttribute("aria-hidden","true");
        path.setAttribute("d",paths[item.dataset.symbol]);svg.append(path);item.replaceWith(svg);
    }
    const sample=document.querySelector(".ProseMirror");
    const art=$("art"), picture=$("picture"), system=matchMedia("(prefers-color-scheme: light)");
    const reduced=matchMedia("(prefers-reduced-motion: reduce)");
    const forced=matchMedia("(forced-colors: active)");
    const stage=document.querySelector("#stage main");
    const fits=()=>stage.clientWidth>=240 && stage.clientHeight>=280;
    let enoughSpace=fits();
    let index=0,revision=0,mode="full",moving=true,player,artRequest,smart=false;
    const adaptive=$("adaptive");
    adaptive.disabled=!globalThis.PerformanceObserver?.supportedEntryTypes?.includes("longtask");
    let group;
    for(const [i,t] of themes.entries()){
        if(group?.label!==t.group){
            group=document.createElement("optgroup");
            group.label=t.group;
            $("select").append(group);
        }
        group.append(new Option(t.name,i));
        Object.assign(t,assets[t.asset]);
        if(t.movie)t.media={poster:t.src,movie:t.movie};
    }
    function pauseArt(){
        artRequest=null;
        player?.pause();
    }
    function stopArt(){
        if(!player)return;
        player.onplaying=player.onerror=null;
        pauseArt();player.removeAttribute("src");player.load();player.remove();player=null;
    }
    function unavailable(t){
        if(t===themes[index] && t.movie && !t.failed){t.failed=true;refresh();}
    }
    function resumeArt(video,t,retry=true){
        if(!video || !video.paused || document.hidden || artRequest)return;
        const request=artRequest={};
        video.play().then(()=>{
            if(artRequest===request)artRequest=null;
        },error=>{
            if(artRequest!==request)return;
            if(error?.name==="AbortError" && retry && video.paused){
                requestAnimationFrame(()=>{
                    if(artRequest!==request)return;
                    artRequest=null;
                    resumeArt(video,t,false);
                });
                return;
            }
            artRequest=null;
            if(!document.hidden)unavailable(t);
        });
    }
    function playArt(t){
        if(player || !art.open)return;
        const video=document.createElement("video");
        player=video;
        video.muted=video.defaultMuted=video.loop=video.playsInline=true;
        video.disablePictureInPicture=video.disableRemotePlayback=true;
        video.tabIndex=-1;video.hidden=true;video.dataset.key=t.key;
        video.setAttribute("aria-hidden","true");
        video.onplaying=()=>{if(player===video)video.hidden=false;};
        video.onerror=()=>{if(player===video)unavailable(t);};
        video.src=t.movie;
        picture.after(video);
        resumeArt(video,t);
    }
    function updateMotion(t,active,blocked,paused=false){
        const label=paused?"负载较高，已暂停":blocked || (t.movie?(active?"动态":"静读"):"");
        $("folded").textContent=version+" 离线体验　·　"+t.name+(label?"　"+label:"");
        adaptive.setAttribute("aria-pressed",String(smart));
        // The adaptive switch becomes icon-only at smaller widths. Keep the
        // actual state on the playback button in both toolbar layouts.
        if(paused || adaptive.dataset.paused==="true")updatePlayback(t,active,blocked,paused);
        adaptive.dataset.paused=String(paused);
        adaptive.title=adaptive.disabled?"当前浏览器不支持检测长任务":
            paused?"性能自适应已暂停聊天动画，负载回落后自动恢复":
            "性能自适应"+(smart?"已开启":"已关闭")+"，持续高负载时暂停聊天动画，负载回落后自动恢复";
        adaptive.setAttribute("aria-label",adaptive.title);
        $("stage").dataset.motion=paused?"adaptive":active?"live":"still";
    }
    function updateControls(t,active,blocked){
        const day=$("scheme").value==="system"?system.matches:$("scheme").value==="light";
        document.body.classList.toggle("light",day);
        // This is our synthetic demo surface. In the actual client, Codex
        // owns these colors and only the local accents are supplied to JS.
        const tone=t.config.workspace.tones[day?"light":"dark"];
        for(const [token,ink] of [["--color-surface",tone.surface],["--color-text-foreground",tone.ink],
                ["--paper",tone.surface],["--accent",tone.accent],["--sun",tone.skill]])
            document.body.style.setProperty(token,ink);
        document.querySelector(".scheme path").setAttribute("d",paths[$("scheme").value==="system"?"system":day?"sun":"moon"]);
        $("select").value=index;
        updatePlayback(t,active,blocked);
    }
    function updatePlayback(t,active,blocked,paused=false){
        for(const button of [$("motion"),$("artMotion")]){
            button.disabled=!t.movie || reduced.matches || !!blocked;
            button.hidden=!t.movie && button===$("artMotion");
            button.querySelector("path").setAttribute("d",paths[!t.movie?"image":paused || reduced.matches?"moon":active?"pause":"play"]);
            button.querySelector("span").textContent=blocked || (!t.movie?"静态插画":paused?"已暂停":active?"动态 · "+t.seconds+" 秒":"静读");
            button.title=forced.matches?"系统高对比度已停用聊天美化":blocked?"预览区域太小，请收起控制栏或增大窗口":
                !t.movie?"当前为静态插画":reduced.matches?"系统已启用减少动态效果":
                paused?"负载较高，动画已暂停。点击保持静读":
                t.failed?"动画未能播放，点击重试":active?"切换到静读封面":"播放动态壁纸";
            button.setAttribute("aria-label",button.title);
            button.setAttribute("aria-pressed",String(active));
        }
    }
    async function refresh(){
        const turn=++revision,t=themes[index],c=t.config;
        const blocked=forced.matches?"高对比":!art.open&&!enoughSpace?"空间不足":"";
        const active=Boolean(t.movie && moving && !reduced.matches && !t.failed && !blocked);
        if(!art.open || !active || player?.dataset.key!==t.key)stopArt();
        updateControls(t,active,blocked);
        if(art.open){
            if(picture.dataset.key!==t.key){
                picture.dataset.key=t.key;picture.src=t.src;picture.alt=t.name+" · "+t.note;
            }
            $("artName").textContent=t.name;$("artHint").textContent=t.note;
            $("artRune").textContent=t.style+"　"+String(index+1).padStart(2,"0")+" / "+themes.length;
        }else if(picture.hasAttribute("src")){
            picture.removeAttribute("src");delete picture.dataset.key;
        }
        // The dialog takes over playback only after the underlying renderer
        // has fallen back to its matching still. Never decode the movie twice.
        const live=active && !art.open;
        const still=Boolean(t.movie && !live);
        const background=mode==="off",reading=mode==="reading";
        const result=await render({...c,
            mode:background && c.mode==="orbit"?"shared":c.mode,
            chat:{...c.chat,hash:t.key+(live?":movie":":image"),still},
            sidebar:background?{enabled:false}:{...c.sidebar},
            images:{chat:live?t.media:t.src},
            crown:background?{...c.crown,level:0}:{...c.crown},
            onMovieFailure:()=>{if(turn===revision && live && !art.open)unavailable(t);},
            onAdaptiveChange:paused=>{if(turn===revision && !art.open)updateMotion(t,active,blocked,paused);},
            workspace:{...c.workspace,mode:reading?"full":mode,economy:false,autoMotion:smart && !art.open && !blocked,
                longRead:reading,boostMuted:reading,codeGuard:reading}});
        if(turn!==revision)return;
        if(active && art.open)playArt(t);
        updateMotion(t,active,blocked,!art.open && result.MotionReason==="adaptive");
        Object.assign($("stage").dataset,{applied:t.key,mode,painted:String(result.applied)});
    }
    function advance(step){index=(index+step+themes.length)%themes.length;refresh();}
    $("back").onclick=$("artPrev").onclick=()=>advance(-1);
    $("next").onclick=$("artNext").onclick=()=>advance(1);
    $("select").onchange=()=>{index=Number($("select").value);refresh();};
    $("scheme").onchange=refresh;
    adaptive.onclick=()=>{smart=!smart;refresh();};
    $("motion").onclick=$("artMotion").onclick=()=>{
        const t=themes[index];
        moving=t.failed || !moving;t.failed=false;refresh();
    };
    system.addEventListener("change",()=>{if($("scheme").value==="system")refresh();});
    reduced.addEventListener("change",refresh);
    forced.addEventListener("change",refresh);
    new ResizeObserver(()=>{
        const next=fits();
        if(enoughSpace!==next){enoughSpace=next;refresh();}
    }).observe(stage);
    document.addEventListener("visibilitychange",()=>{
        if(document.hidden)pauseArt();
        else if(art.open)resumeArt(player,themes[index]);
    });
    const styles=[...document.querySelectorAll("#desk [data-style]")];
    for(const choice of styles)choice.onclick=()=>{
        mode=choice.dataset.style;
        for(const b of styles)b.setAttribute("aria-pressed",String(choice===b));
        refresh();
    };
    function fold(hidden){
        $("desk").classList.toggle("fold",hidden);
        $("collapse").setAttribute("aria-expanded",String(!hidden));
        $("collapse").title=hidden?"展开控制栏":"收起控制栏";
        $("collapse").setAttribute("aria-label",$("collapse").title);
    }
    $("collapse").onclick=()=>fold(!$("desk").classList.contains("fold"));
    const short=matchMedia("(max-height:356px) and (max-width:720px), (max-height:329px)");
    if(short.matches)fold(true);
    short.addEventListener("change",()=>{if(short.matches)fold(true);});
    const show=()=>{if(!art.open){art.showModal();refresh();}};
    $("openart").onclick=show;
    $("closeart").onclick=()=>art.close();
    art.onclose=()=>{if(!art.open)refresh();};
    art.onclick=e=>{if(e.target===art)art.close();};
    document.addEventListener("keydown",e=>{
        if(e.defaultPrevented||e.altKey||e.metaKey||e.ctrlKey)return;
        if(e.key==="F8"&&!e.repeat){e.preventDefault();if(art.open)art.close();else show();}
        if(e.target.closest('select,input,textarea,[contenteditable]'))return;
        if(e.key==="ArrowRight"||e.key==="ArrowLeft"){e.preventDefault();advance(e.key==="ArrowLeft"?-1:1);}
    });
    sample.dataset.placeholder="点此预览输入效果，按 Esc 退出";
    sample.setAttribute("aria-label","只读示例输入框，不会发送任何消息");
    sample.setAttribute("aria-readonly","true");
    // IME composition may bypass a cancelable beforeinput. Preserve the
    // original editor selector and tab focus, but never keep entered text.
    sample.tabIndex=0;
    sample.addEventListener("input",()=>{if(sample.hasChildNodes())sample.replaceChildren();});
    sample.addEventListener("keydown",e=>{if(e.key==="Escape")sample.blur();});
    for(const event of ["paste","drop","dragover","beforeinput","submit"])document.addEventListener(event,e=>e.preventDefault(),true);
    document.querySelectorAll("#stage a").forEach(a=>a.removeAttribute("href"));
    document.querySelectorAll("#stage button").forEach(b=>{b.type="button";b.tabIndex=-1;b.setAttribute("aria-disabled","true");});
    document.querySelector(".context .right").textContent="离线演示 · 不发送";
    refresh();
}

async function build(){
    const pack=await collect();
    const fixtureBody=fixture.slice(fixture.indexOf("<aside"),fixture.indexOf("<script>"));
    const svgSetup=fixture.match(/<script>([\s\S]*?)<\/script>/)[1];
    const script=(svgSetup+"\n;("+boot.toString()+")("+JSON.stringify(pack).replace(/</g,"\\u003c")+",("+renderer+"));\n").replace(/\r\n?/g,"\n");
    assert(!script.match(/<\/script/i));
    const digest=crypto.createHash("sha256").update(script).digest("base64");
    const csp="default-src 'none'; script-src 'sha256-"+digest+"'; style-src 'unsafe-inline'; img-src data:; media-src data:; connect-src 'none'; base-uri 'none'; form-action 'none'; object-src 'none'";
    const html=['<!doctype html><html lang="zh-CN"><head><meta charset="UTF-8">',
        '<meta http-equiv="Content-Security-Policy" content="'+csp+'">',
        '<meta name="viewport" content="width=device-width,initial-scale=1">',
        '<link rel="icon" href="data:image/svg+xml,'+encodeURIComponent(mark)+'">',
        '<title>Codex Dragon '+version+' · 日月背靠背</title>',fixture.match(/<style>[\s\S]*?<\/style>/)[0],
        '<style>',stylesheet,'</style></head><body>',bar,'<div id="stage" data-app-shell-workspace>',fixtureBody,'</div>',viewer,
        '<script>'+script+'</script></body></html>'].join("\n");
    const dest=file("bin/聊天体验-"+version+".html");
    fs.mkdirSync(path.dirname(dest),{recursive:true});fs.writeFileSync(dest,html);
    console.log("Built "+pack.themes.length+" themes: "+dest+" ("+Math.ceil(fs.statSync(dest).size/1048576)+" MiB)");
}
build().catch(e=>{console.error(e.message);process.exitCode=1;});
