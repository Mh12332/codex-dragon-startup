// node tools/test-reading.cjs <chrome.exe> [--bundle]
// Offline regression with a synthetic workspace, no client settings or real sessions.
"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=p=>path.resolve(__dirname,"..",p);
const render=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const out=file("bin/reading44");
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
const catalog=JSON.parse(fs.readFileSync(file("bin/appearances44/catalog.json"),"utf8").replace(/^\uFEFF/,""));
const entry=key=>catalog.find(t=>t.key===key);
const preset=key=>structuredClone(entry(key).payload);
function artwork(key){
    const name=entry(key).asset,data=fs.readFileSync(file("assets/"+name));
    if(!name.endsWith(".mp4"))return "data:image/png;base64,"+data.toString("base64");
    const pos=data.indexOf("covr");
    assert(pos>=4);
    return {poster:"data:image/jpeg;base64,"+data.subarray(pos+20,pos+4+data.readUInt32BE(pos+4)).toString("base64"),
        movie:"data:video/mp4;base64,"+data.toString("base64")};
}

(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1366,height:820},serviceWorkers:"block",
            colorScheme:"dark",reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>errors.push(String(e).slice(0,175)));
        page.on("request",r=>{if(!r.url().startsWith("data:"))errors.push("Unexpected request "+r.url().slice(0,80));});
        page.setDefaultTimeout(8500);
        await page.setContent(fs.readFileSync(file("tools/workspace-fixture.html"),"utf8"));
        await page.evaluate("globalThis.paint=("+render+")");
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        async function set(config,img){
            const response=await page.evaluate(t=>globalThis.paint(t),img?{...config,images:{chat:img}}:structuredClone(config));
            await frames();return response;
        }
        const shot=name=>page.screenshot({path:path.join(out,name+".png"),animations:"disabled"});
        // Simulate a legacy singleton left behind in a reused isolated world.
        await set(preset("soft"),artwork("soft"));
        await page.evaluate(()=>{
            globalThis.oldDragon=globalThis.__codexDragonWallpaper;
            delete globalThis.oldDragon.revision;
            const style=document.createElement("style");
            style.id="dragon-chat-wallpaper-css";style.dataset.foreign="yes";document.head.append(style);
        });
        await set(preset("soft"),artwork("soft"));
        assert(await page.evaluate(()=>globalThis.oldDragon!==globalThis.__codexDragonWallpaper &&
            !globalThis.oldDragon.layout() && !!document.querySelector("style[data-foreign=yes]")));
        assert.equal(await page.locator("style#dragon-chat-wallpaper-css:not([data-foreign])").count(),1);
        await page.evaluate(()=>document.querySelector("style[data-foreign=yes]").remove());
        console.log("PASS reused world, legacy retirement and unrelated style preservation");
        const trace=()=>page.evaluate(()=>{
            const editor=document.querySelector("[data-composer-surface-variant]");
            const skin=getComputedStyle(editor,"::before");
            return {mask:skin.maskImage,corners:getComputedStyle(editor).borderRadius};
        });
        for(const key of ["pixel","bug","enter","quest"]){
            const t=preset(key);
            assert.equal(t.workspace.pixel,true);
            await set(t,artwork(key));
            const base=await trace();
            assert.equal(base.mask,"none",key+" native dots");
            const patterns=new Set();
            for(const motif of ["duet","sakura","leaf","radio"]){
                t.workspace.composerMotif=motif;await set(t);
                const now=await trace();patterns.add(now.mask);
                assert.equal(now.corners,base.corners,key+" geometry");
                assert(now.mask.startsWith("url("),key+" "+motif);
                if(key==="pixel"&&motif==="duet")await shot("pixel-duet");
            }
            assert.equal(patterns.size,4,key+" distinct composer patterns");
            t.workspace.composerMotif=null;await set(t);
            assert.deepEqual(await trace(),base);
        }
        console.log("PASS 4 pixel presets × 4 individual composer masks, corner preservation and reset");
        await page.addStyleTag({content:[
            "html[data-color-scheme=light] body,html[data-appearance=light] body{--color-surface:#f7f3fb;--color-text-foreground:#22202e}",
            "body.animate,body.animate .dragon-wallpaper-layer,body.animate .dragon-wallpaper-layer canvas{transition:color .42s}"
        ].join("\n")});
        const dusk=preset("eclipse");
        await set(dusk,artwork("eclipse"));
        async function checkTheme(light){
            await page.waitForFunction(light=>{
                const roots=[...document.querySelectorAll("[data-dragon-tone]")];
                const stamp=document.querySelector("#dragon-chat-wallpaper canvas")?.stamp;
                const color=getComputedStyle(document.querySelector("#dragon-chat-wallpaper")).color;
                return globalThis.__codexDragonWallpaper.layout()?.DragonDay===light &&
                    roots.length===3 && roots.every(el=>el.hasAttribute("data-dragon-day")===light) && stamp?.includes(color);
            },light);
        }
        for(const attr of ["data-color-scheme","data-appearance"]){
            await page.evaluate(a=>document.documentElement.setAttribute(a,"light"),attr);await checkTheme(true);
            await page.evaluate(a=>document.documentElement.removeAttribute(a),attr);await checkTheme(false);
        }
        await page.evaluate(()=>document.body.classList.add("animate"));await frames();
        await page.evaluate(()=>document.body.classList.add("light"));await checkTheme(true);
        await page.evaluate(()=>document.body.classList.remove("light"));await checkTheme(false);
        await page.evaluate(()=>document.body.classList.remove("animate"));await frames();
        console.log("PASS root color-scheme attributes and animated color changes without resize");
        const state=()=>page.evaluate(()=>globalThis.__codexDragonWallpaper.layout());
        const testRead=preset("soft");
        const bare=structuredClone(testRead);bare.workspace.mode="off";bare.crown.level=0;
        await set(bare,artwork("soft"));
        assert.equal((await state()).DragonDay,false);
        await page.evaluate(()=>document.body.classList.add("light"));await frames();
        assert.equal((await state()).DragonDay,true);
        assert.equal(await page.locator("[data-dragon-tone]").count(),0);
        await page.evaluate(()=>document.body.classList.remove("light"));await frames();
        const nativeSheet=()=>page.evaluate(()=>{
            const s=(selector,pseudo)=>getComputedStyle(document.querySelector(selector),pseudo);
            const rows=Array.from(document.querySelectorAll("header,nav button,.row,.bubble,h2,blockquote,pre,.ProseMirror,footer button"),
                node=>{const {x,y,width,height}=node.getBoundingClientRect();return [x,y,width,height];});
            return {
                token:s("pre span").color,code:s("pre").backgroundColor,rows,ink:s("nav small").color,
                context:s(".context").color,mat:s("[data-code-block]").backgroundColor,
                guard:s("#dragon-chat-wallpaper > div").maskImage,
                placeholder:s(".ProseMirror","::before").color,
                decor:s("[data-dragon-messages]").getPropertyValue("--dragon-alpha"),
                protected:s("nav [aria-live]").color,dialog:s("[role=dialog] [data-code-block]").backgroundColor
            };
        });
        await page.evaluate(()=>{
            const status=document.createElement("small");
            status.style.color="#e03050";status.setAttribute("aria-live","polite");
            document.querySelector("nav .row:last-child").append(status);
            const dialog=document.createElement("div");
            dialog.setAttribute("role","dialog");dialog.hidden=true;
            dialog.append(document.querySelector("[data-code-block]").cloneNode(true));
            document.querySelector(".markdown").append(dialog);
        });
        for(const light of [false,true]){
            await page.evaluate(light=>document.body.classList.toggle("light",light),light);
            const initial=await set(testRead,artwork("soft"));
            assert.equal(initial.MotionReason,"static");
            const before=await nativeSheet();
            const config=structuredClone(testRead);
            Object.assign(config.workspace,{longRead:true,codeGuard:true,boostMuted:true});
            await set(config);
            const after=await nativeSheet();
            for(const k of ["token","code","rows","protected","dialog"])assert.deepEqual(after[k],before[k],k+" changed");
            for(const k of ["guard","ink","context","mat","decor","placeholder"])assert.notEqual(before[k],after[k],k+" not applied");
            assert.equal(Number(after.decor),.65);
            assert(after.guard.includes("14%")&&after.guard.includes("86%"));
            assert.equal(await page.locator("[data-dragon-navigation]").count(),0,"native rail decorated");
            await shot(light?"reading-light":"reading-dark");
            await set(testRead);
            assert.deepEqual(await nativeSheet(),before,"read preferences not reset");
        }
        console.log("PASS reading contrast controls, syntax, native sidebar, status, dialog, focus regions, layout and reset");
        const astra=preset("astra"),video=artwork("astra");
        const playing=()=>page.waitForFunction(()=>{
            const v=document.querySelector("video");
            return v && v.readyState>=2 && v.currentTime>0 && !v.paused &&
                globalThis.__codexDragonWallpaper.layout().MotionReason==="playing";
        });
        const orbit=()=>page.locator("#dragon-sidebar-wallpaper canvas").evaluate(c=>c.lastFrame);
        const setFocus=async focused=>{
            await page.evaluate(focused=>{
                Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>focused});
                window.dispatchEvent(new Event(focused?"focus":"blur"));
            },focused);await frames();
        };
        const hide=hidden=>page.evaluate(hidden=>{
            if(hidden)Object.defineProperty(document,"hidden",{configurable:true,value:true});
            else delete document.hidden;
            document.dispatchEvent(new Event("visibilitychange"));
        },hidden);
        await hide(true);await set(astra,video);
        assert.equal((await state()).MotionReason,"hidden");
        assert.equal(await page.locator("video").count(),0,"decoder created while hidden");
        await page.evaluate(()=>{
            globalThis.realPlay=HTMLMediaElement.prototype.play;globalThis.attempts=0;
            HTMLMediaElement.prototype.play=function(){
                globalThis.attempts++;
                return Promise.reject(new DOMException("synthetic policy","NotAllowedError"));
            };
        });
        await hide(false);await frames();await frames();
        assert.equal((await state()).MotionReason,"unavailable");
        assert.equal(await page.locator("video").count(),0,"rejected decoder not released");
        const attempts=await page.evaluate(()=>{
            for(let i=0;i<30;i++)globalThis.__codexDragonWallpaper.layout();
            HTMLMediaElement.prototype.play=globalThis.realPlay;return globalThis.attempts;
        });
        assert.equal(attempts,1,"layout retried blocked playback");
        await hide(true);await hide(false);await playing();
        await page.locator("video").dispatchEvent("error");await frames();
        assert.equal((await state()).MotionReason,"unavailable");
        assert.equal(await page.locator("video").count(),0);
        console.log("PASS wallpaper-only color, hidden cold start, play rejection, no retry loop, resume and media error cleanup");
        await setFocus(true);await set(astra,video);await playing();
        const dual=structuredClone(astra);
        dual.schemes={light:[19,87,72,0,118,21,43,95,2],dark:[42,58,45,75,130,38,50,105,0]};
        await set(dual);await playing();
        await page.evaluate(()=>globalThis.testVideo=document.querySelector("video"));
        for(const day of [false,true,false,true,false]){
            await page.evaluate(d=>document.body.classList.toggle("light",d),day);await frames();
            await page.waitForFunction(d=>{
                const art=document.querySelector("#dragon-chat-wallpaper").firstElementChild;
                return globalThis.__codexDragonWallpaper.layout()?.DragonDay===d &&
                    art.style.opacity===(d?"0.19":"0.42") && art.style.filter===(d?"blur(2px)":"") &&
                    !!document.querySelector("[data-dragon-tone]")!==d;
            },day,{timeout:3500});
            assert(await page.evaluate(()=>globalThis.testVideo===document.querySelector("video")&&document.querySelectorAll("video").length===1));
        }
        await set(astra);await playing();
        assert.equal(await page.locator("#dragon-chat-wallpaper").evaluate(el=>+el.firstElementChild.style.opacity),astra.chat.strength/100);
        console.log("PASS active window numeric schemes, decoration off/on, decoder reuse and profile reset");
        await page.focus(".ProseMirror");
        const readOnly=structuredClone(astra);
        readOnly.chat.still=true;readOnly.chat.hash+=":poster";
        await set(readOnly,video.poster);
        assert.equal((await state()).MotionReason,"still");
        assert.equal(await page.locator("video").count(),0);
        assert.equal(await orbit(),5.5);await page.waitForTimeout(100);assert.equal(await orbit(),5.5);
        astra.workspace.motionPolicy="foreground";
        await set(astra,video);await playing();
        await page.evaluate(()=>globalThis.savedVideo=document.querySelector("video"));
        await setFocus(false);
        assert.equal((await state()).MotionReason,"background");
        assert(await page.locator("video").evaluate(v=>v.paused));
        const stopped=await orbit();await page.waitForTimeout(140);assert.equal(await orbit(),stopped);
        await setFocus(true);await playing();
        assert(await page.evaluate(()=>globalThis.savedVideo===document.querySelector("video")));
        assert(await page.locator(".ProseMirror").evaluate(n=>document.activeElement===n));
        // A slow start may be interrupted, then rejected after a later
        // successful resume of the very same element.
        await setFocus(false);
        await page.evaluate(()=>{
            globalThis.interrupted=0;
            HTMLMediaElement.prototype.play=function(){
                globalThis.interrupted++;
                return new Promise((resolve,reject)=>{
                    globalThis.rejectOld=()=>reject(new DOMException("old","NotAllowedError"));
                });
            };
        });
        await setFocus(true);
        const starts=await page.evaluate(()=>{
            for(let i=0;i<12;i++)globalThis.__codexDragonWallpaper.layout();
            HTMLMediaElement.prototype.play=globalThis.realPlay;
            return globalThis.interrupted;
        });
        assert.equal(starts,1,"status samples duplicated a pending play");
        await setFocus(false);await setFocus(true);await playing();
        await page.evaluate(()=>globalThis.rejectOld());await frames();
        assert.equal((await state()).MotionReason,"playing","an obsolete rejection stopped the new playback");
        assert(await page.evaluate(()=>globalThis.savedVideo===document.querySelector("video")));
        const buffering=await page.evaluate(()=>{
            const video=document.querySelector("video");
            video.dispatchEvent(new Event("waiting"));
            const {DragonPlaying,MotionReason}=globalThis.__codexDragonWallpaper.layout();
            video.dispatchEvent(new Event("playing"));
            return {DragonPlaying,MotionReason};
        });
        assert.equal(buffering.DragonPlaying,false);
        assert.equal(buffering.MotionReason,"buffering");
        await playing();
        await setFocus(false);
        await page.evaluate(()=>{
            globalThis.interrupted=0;
            HTMLMediaElement.prototype.play=function(){
                globalThis.interrupted++;
                return Promise.reject(new DOMException("interrupted","AbortError"));
            };
        });
        await setFocus(true);
        const aborts=await page.evaluate(async()=>{
            for(let i=0;i<12;i++){globalThis.__codexDragonWallpaper.layout();await Promise.resolve();}
            HTMLMediaElement.prototype.play=globalThis.realPlay;
            return globalThis.interrupted;
        });
        assert.equal(aborts,2,"aborted live playback must retry only once");
        assert.equal((await state()).MotionReason,"unavailable");
        assert.equal((await state()).DragonVideos,0);
        await setFocus(false);await setFocus(true);await playing();
        assert.equal((await state()).DragonVideos,1);
        console.log("PASS pending start deduplication, stale rejection, buffering status, bounded AbortError retry and foreground recovery");
        for(const hidden of [true,false]){
            await hide(hidden);
            if(hidden)assert.equal((await state()).MotionReason,"hidden");
            else await playing();
        }
        await page.emulateMedia({reducedMotion:"reduce"});await frames();
        assert.equal((await state()).MotionReason,"reduced");
        await page.emulateMedia({reducedMotion:"no-preference"});await playing();
        astra.workspace.economy=true;await set(astra);
        assert.equal((await state()).MotionReason,"economy");
        astra.workspace.economy=false;astra.workspace.motionPolicy="still";await set(astra);
        assert.equal((await state()).MotionReason,"still");
        assert.equal(await page.locator("video").count(),0);
        assert.equal(await orbit(),5.5);
        await setFocus(false);astra.workspace.motionPolicy="foreground";await set(astra);
        assert.equal((await state()).MotionReason,"background");
        assert.equal(await page.locator("video").count(),0,"background decoder");
        astra.workspace.motionPolicy="theme";await set(astra);await playing();
        assert.equal(await page.locator("video").count(),1);
        await set({mode:"off",workspace:{},chat:{enabled:false},sidebar:{enabled:false}});
        assert.equal(await page.locator("#dragon-chat-wallpaper-css").count(),0,"disabled stylesheet");
        assert.equal(await page.locator("video,[data-dragon-tone],[data-dragon-code-sheet],[data-dragon-rail-ink],[data-dragon-utility-ink],[data-dragon-trace]").count(),0);
        console.log("PASS static, still, playing, background, hidden, reduced, economy; orbit freeze, retained decoder and cleanup");
        assert.deepEqual(errors,[]);
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,350),e.stack?.split("\n").slice(-4).join("\n").slice(-550));process.exitCode=1;});
