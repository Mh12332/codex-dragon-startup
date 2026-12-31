// node tools/test-playground.cjs <chrome.exe> [--bundle]
"use strict";
const fs=require("node:fs"),path=require("node:path"),crypto=require("node:crypto"),assert=require("node:assert/strict");
const {pathToFileURL}=require("node:url");
const {chromium}=require("playwright");
const demo=path.resolve(__dirname,"../bin/聊天体验-4.8.0.html");
const out=path.resolve(__dirname,"../bin/playground45");
const groups=["精选主题","龙语来信","无界艺境","奇遇放映","工作日记","漫游手记","四季来信","角色新作","风格特辑"];
const sourceCatalog=JSON.parse(fs.readFileSync(path.resolve(__dirname,"../bin/appearances44/catalog.json"),"utf8")
    .replace(/^\uFEFF/,""));
assert(sourceCatalog.length===51 && sourceCatalog.every(t=>groups[t.groupIndex]===t.group));
const catalog=groups.flatMap(group=>sourceCatalog.filter(t=>t.group===group))
    .sort((a,b)=>Number(b.key==="lunasol")-Number(a.key==="lunasol"));
assert(catalog[0].key==="lunasol" && new Set(catalog.map(t=>t.key)).size===51);
assert.deepEqual(catalog.slice(7,23).map(t=>t.key),[
    "bell","sumi","pop","wick","relay","seal","echo","volt",
    "prism","folio","orrery","rosette","arcade","karst","loom","orbit"
]);
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
function verify(){
    const source=fs.readFileSync(demo,"utf8");
    const start=source.indexOf("<script>"),end=source.lastIndexOf("</script>");
    assert(start>0 && end>start && source.lastIndexOf("<script>")===start);
    const script=source.slice(start+8,end);
    const renderer=require("./renderer-source.cjs")(process.argv.includes("--bundle")).replace(/\r\n?/g,"\n");
    assert(script.endsWith("("+renderer+"));\n"),"Stale playground renderer");
    const hash=crypto.createHash("sha256").update(script).digest("base64");
    const policy=source.slice(0,start).match(/http-equiv="Content-Security-Policy" content="([^"]+)"/)[1];
    assert.equal(policy,"default-src 'none'; script-src 'sha256-"+hash+"'; style-src 'unsafe-inline'; img-src data:; media-src data:; connect-src 'none'; base-uri 'none'; form-action 'none'; object-src 'none'");
}
verify();
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1740,height:980},serviceWorkers:"block",colorScheme:"dark",reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>{errors.push(e.message.slice(0,130));console.error(errors.at(-1));});
        page.on("console",m=>{if(m.type()==="error"){errors.push(m.text().slice(0,140));console.error(errors.at(-1));}});
        page.on("request",r=>{if(r.url()!==pathToFileURL(demo).href&&!r.url().startsWith("data:"))errors.push("request "+r.url().slice(0,80));});
        page.setDefaultTimeout(12000);
        // Exercise the toolbar deterministically. Native observation and
        // quiet-time recovery are checked separately in test-adaptive.cjs.
        await page.addInitScript(()=>{
            globalThis.PerformanceObserver=class{
                static supportedEntryTypes=["longtask"];
                constructor(callback){this.deliver=callback;}
                observe(){globalThis.timing=this;}
                disconnect(){delete globalThis.timing;}
            };
        });
        await page.goto(pathToFileURL(demo).href,{timeout:60000});
        const shot=name=>page.screenshot({path:path.join(out,name+".png"),animations:"disabled"});
        const change=key=>page.waitForFunction(n=>document.getElementById("stage").dataset.applied===n,key);
        const clean=async()=>assert.equal(await page.locator("#dragon-task-monitor,.dragon-activity-pin,[data-dragon-activity]").count(),0);
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        const movie=(seconds,dialog=false)=>page.waitForFunction(([seconds,dialog])=>{
            const videos=document.querySelectorAll("video"),v=videos[0];
            const state=document.getElementById("stage").dataset;
            if(!seconds)return !videos.length && state.motion==="still";
            return videos.length===1 && Boolean(v.closest("dialog"))===dialog && state.motion==="live" &&
                v.currentTime>0 && !v.paused && !v.hidden && v.muted && v.loop && v.videoWidth>0 &&
                Math.abs(v.duration-seconds)<.1 && v.currentSrc.startsWith("data:video/mp4;base64,");
        },[seconds,dialog]);
        const theme=async light=>{
            await page.waitForFunction(light=>document.body.classList.contains("light")===light &&
                !!document.querySelector("[data-dragon-day]")===light,light);
            await frames();
        };
        const art=async()=>page.locator("#picture").evaluate(img=>img.decode());
        async function checkPlayback(seconds,dialog=false){
            // Simulate hiding a tab, then an unavailable decoder. Both the
            // chat and full illustration must recover without duplicate video.
            for(const hidden of [true,false]){
                await page.evaluate(hidden=>{
                    if(hidden)Object.defineProperty(document,"hidden",{configurable:true,value:true});
                    else delete document.hidden;
                    document.dispatchEvent(new Event("visibilitychange"));
                },hidden);
                if(hidden)assert(await page.locator("video").evaluate(video=>video.paused));
                else await movie(seconds,dialog);
            }
            await page.locator("video").dispatchEvent("error");
            await movie(0);
            const button=dialog?"#artMotion":"#motion";
            assert((await page.getAttribute(button,"title")).includes("重试"));
            await page.click(button);await movie(seconds,dialog);
            if(!dialog)return;
            await page.evaluate(()=>{
                const play=HTMLMediaElement.prototype.play;
                HTMLMediaElement.prototype.play=function(){
                    HTMLMediaElement.prototype.play=play;
                    return new Promise((resolve,reject)=>{
                        globalThis.oldRejection=()=>reject(new DOMException("old","NotAllowedError"));
                    });
                };
                for(const hidden of [true,false,true,false]){
                    if(hidden)Object.defineProperty(document,"hidden",{configurable:true,value:true});
                    else delete document.hidden;
                    document.dispatchEvent(new Event("visibilitychange"));
                }
            });
            await movie(seconds,true);
            await page.evaluate(()=>globalThis.oldRejection());await frames();await movie(seconds,true);
            await page.click(button);await movie(0);
            await page.evaluate(()=>{
                globalThis.playArt=HTMLMediaElement.prototype.play;
                globalThis.aborts=0;
                HTMLMediaElement.prototype.play=function(){
                    globalThis.aborts++;
                    return Promise.reject(new DOMException("interrupted","AbortError"));
                };
            });
            await page.click(button);
            await page.waitForFunction(()=>document.getElementById("artMotion").title.includes("重试"));
            await movie(0);
            assert.equal(await page.evaluate(()=>{
                HTMLMediaElement.prototype.play=globalThis.playArt;
                return globalThis.aborts;
            }),2);
            await page.click(button);await movie(seconds,true);
            console.log("PASS artwork interrupted start, superseded failure, bounded abort and manual recovery");
        }
        await change("lunasol");await movie(8);await clean();await theme(false);
        assert.deepEqual(await page.locator("#select option").allTextContents(),catalog.map(t=>t.name));
        assert.deepEqual(await page.locator("#select optgroup").evaluateAll(items=>items.map(g=>g.label)),groups);
        assert((await page.title()).includes("4.8.0"));
        assert((await page.locator("#select option").first().textContent()).includes("日月背靠背"));
        assert.equal(await page.locator("#scheme").inputValue(),"system");
        assert(await page.locator("[data-dragon-motif=duet]").count());
        await shot("desktop");
        assert.equal(await page.getAttribute("#adaptive","aria-pressed"),"false");
        await page.click("#adaptive");
        await page.waitForFunction(()=>!!globalThis.timing);
        await page.evaluate(()=>globalThis.timing.deliver({getEntries:()=>[1900,1400,900,400]
            .map(age=>({startTime:performance.now()-age,duration:180}))}));
        await page.waitForFunction(()=>document.getElementById("stage").dataset.motion==="adaptive" &&
            !document.querySelector("video"));
        assert.equal(await page.getAttribute("#adaptive","aria-pressed"),"true");
        assert((await page.getAttribute("#adaptive","title")).includes("恢复"));
        await page.setViewportSize({width:390,height:815});await frames();
        assert(await page.locator("#adaptive span").isHidden());
        assert.equal(await page.locator("#motion span").innerText(),"已暂停");
        assert((await page.getAttribute("#motion","title")).includes("静读"));
        await page.click("#collapse");
        assert((await page.textContent("#folded")).includes("暂停"));
        await page.click("#collapse");
        await page.click("#adaptive");await movie(8);
        assert((await page.locator("#motion span").innerText()).includes("动态"));
        await page.setViewportSize({width:1740,height:980});await frames();
        assert.equal(await page.getAttribute("#adaptive","aria-pressed"),"false");
        assert(await page.evaluate(()=>!globalThis.timing));
        console.log("PASS adaptive playback, pause indicator, folded label and opt-out");
        await checkPlayback(8);
        await page.click("#motion");await movie(0);
        await page.evaluate(()=>{
            const play=HTMLMediaElement.prototype.play;
            HTMLMediaElement.prototype.play=function(){
                HTMLMediaElement.prototype.play=play;
                return Promise.reject(new DOMException("synthetic playback denial","NotAllowedError"));
            };
        });
        await page.click("#motion");
        await page.waitForFunction(()=>document.getElementById("motion").title.includes("重试"));
        await movie(0);
        await page.click("#motion");await movie(8);
        await page.click(".ProseMirror");
        await page.keyboard.insertText("unexpected");
        assert(!(await page.locator(".ProseMirror").textContent()).includes("unexpected"));
        const ime=await page.context().newCDPSession(page);
        await ime.send("Input.imeSetComposition",{text:"ri yue",selectionStart:6,selectionEnd:6});
        await ime.send("Input.insertText",{text:"日月输入测试"});
        await ime.detach();
        assert(await page.locator(".ProseMirror").evaluate(n=>document.activeElement===n && !n.textContent));
        await page.keyboard.press("Escape");
        assert(await page.locator(".ProseMirror").evaluate(n=>document.activeElement!==n && !n.textContent));
        await page.click("#motion");await movie(0);
        await page.emulateMedia({colorScheme:"light"});await theme(true);await shot("light");
        await page.selectOption("#scheme","dark");await theme(false);
        await page.emulateMedia({colorScheme:"dark"});
        await page.selectOption("#scheme","light");await theme(true);
        await page.selectOption("#scheme","system");await theme(false);
        for(const style of ["quiet","reading","off","full"]){
            await page.click('[data-style="'+style+'"]');
            await page.waitForSelector('#stage[data-mode="'+style+'"]');
            assert.equal(await page.locator("#desk .actions button[aria-pressed=true]").count(),1);
            assert.equal(!!await page.locator("[data-dragon-tone]").count(),style!=="off");
            assert.equal(await page.locator("[data-dragon-code-sheet],[data-dragon-rail-ink],[data-dragon-utility-ink]").count(),style==="reading"?3:0);
            if(style==="reading")await shot("reading");
            await clean();
        }
        await page.click("#motion");await movie(8);
        await page.emulateMedia({forcedColors:"active"});await movie(0);
        assert(await page.isDisabled("#motion"));
        assert.equal(await page.locator("#dragon-chat-wallpaper-css").count(),0);
        assert((await page.textContent("#motion")).includes("高对比"));
        await page.emulateMedia({forcedColors:"none"});await movie(8);
        await page.emulateMedia({reducedMotion:"reduce"});await movie(0);
        assert(await page.isDisabled("#motion"));
        await page.click("#openart");await art();await movie(0);
        assert(await page.isDisabled("#artMotion"));
        assert(await page.locator("#picture").evaluate(img=>img.src.startsWith("data:image/jpeg") && img.naturalWidth>1000));
        await page.emulateMedia({reducedMotion:"no-preference"});await movie(8,true);await shot("art");
        await checkPlayback(8,true);
        await page.click("#artMotion");await movie(0);
        await page.click("#artNext");await change("astra");await movie(0);await art();
        await page.click("#artMotion");await movie(16,true);
        await page.keyboard.press("Escape");await movie(16);await shot("astra");
        await page.keyboard.press("F8");await movie(16,true);
        await page.keyboard.press("ArrowRight");await change(catalog[2].key);await movie(0);await art();
        assert(!await page.isVisible("#artMotion"));
        await page.click("#artNext");await change(catalog[3].key);await art();await shot("illustration");
        await page.keyboard.press("F8");
        await page.waitForSelector("#art",{state:"hidden"});
        for(const [i,t] of catalog.entries()){
            await page.selectOption("#select",String(i));await change(t.key);
            if(!/\.mp4$/i.test(t.asset)){
                assert(await page.isDisabled("#motion"));await movie(0);
                const source=await require("sharp")(path.resolve(__dirname,"../assets",t.asset)).metadata();
                const artSize=await page.evaluate(async()=>{
                    const url=document.querySelector("#dragon-chat-wallpaper > div").style.backgroundImage;
                    const image=new Image();image.src=url.slice(5,-2);await image.decode();
                    return [image.naturalWidth,image.naturalHeight];
                });
                assert.deepEqual(artSize,[source.width,source.height],t.key+" resized art");
            }
            for(const mode of ["light","dark"]){
                await page.selectOption("#scheme",mode);await theme(mode==="light");
                const paint=await page.evaluate(()=>{
                    const scope=document.querySelector("[data-dragon-composer]");
                    const nav=document.querySelector("[data-dragon-navigation]");
                    const part=(el,name)=>getComputedStyle(el).getPropertyValue(name).trim().toLowerCase();
                    return [part(document.body,"--color-surface"),part(document.body,"--color-text-foreground"),
                        part(scope,"--dragon-accent"),part(scope,"--dragon-skill"),scope.dataset.dragonTone,!!nav];
                });
                const {surface,ink,accent,skill}=t.payload.workspace.tones[mode];
                assert.deepEqual(paint,[...[surface,ink,accent,skill].map(c=>c.toLowerCase()),t.payload.crown.hue,t.payload.mode!=="off"],t.key+" "+mode);
            }
            if(t.payload.mode==="off"){
                await page.click('[data-style="off"]');
                await page.waitForSelector('#stage[data-mode="off"]');
                assert.equal(await page.locator("#dragon-sidebar-wallpaper").count(),0);
                await page.click('[data-style="full"]');
                await page.waitForSelector('#stage[data-mode="full"]');
            }
            await clean();
        }
        await page.selectOption("#scheme","system");await theme(false);
        await shot("story");
        await page.click("#next");await change("lunasol");await movie(8);
        await page.evaluate(()=>{
            for(const id of ["next","next","back","back","next"])document.getElementById(id).click();
        });
        await change("astra");await movie(16);
        await page.selectOption("#select","0");await change("lunasol");await movie(8);
        await page.keyboard.press("F8");await movie(8,true);
        await page.click("#closeart");await movie(8);
        await page.click("#motion");await movie(0);
        console.log("PASS strict CSP, offline-only,",catalog.length,"themes × 2 colors, real MP4 decoding, still covers, motion reduction, F8, system colors, read-only input, 4 styles");
        const viewports=[[1491,845],[1391,840],[1291,720],[1280,720],[1161,720],[1120,720],[1101,720],[1051,720],[1010,761],[966,720],[921,720],[920,720],[796,720],
            [841,745],[825,760],[748,790],[721,790],[720,790],[681,745],[590,745],[481,730],[476,730],[475,730],[390,815],[360,710],[320,480]];
        async function bounds(){
            const issue=await page.evaluate(()=>{
                const r=s=>document.querySelector(s).getBoundingClientRect();
                const dialog=document.getElementById("art").open;
                const shell=document.getElementById(dialog?"art":"desk");
                if(shell.scrollWidth>innerWidth || document.body.scrollWidth>innerWidth ||
                    (!dialog && (r("main").height<280 || r("form").bottom>innerHeight+1)))return "page overflow";
                if(shell.classList.contains("fold") && (r("#folded").height>24 || r("#collapse").width>36))return "folded toolbar wrapping";
                const controls=Array.from(shell.querySelectorAll("button:not([hidden]),select"))
                    .filter(n=>!n.closest(".fold")||n.id==="collapse");
                for(const e of controls){
                    const a=e.getBoundingClientRect();
                    if(a.x<0||a.right>innerWidth+1||a.y<0||a.bottom>innerHeight+1||a.height<24||e.scrollWidth>e.clientWidth+1)
                        return (e.id||e.textContent)+" clipped";
                    for(const f of controls){
                        const b=f.getBoundingClientRect();
                        if(e!==f && a.x<b.right && a.right>b.x && a.y<b.bottom && a.bottom>b.y)
                            return (e.id||e.textContent)+" overlaps "+(f.id||f.textContent);
                    }
                }
            });
            assert(!issue,page.viewportSize().width+"px "+issue);
        }
        for(const [width,height] of viewports){
            await page.setViewportSize({width,height});
            await frames();await clean();await bounds();
            if(width===748||width===390||width===320||width===1280){
                await shot("narrow-"+width);
                await page.click("#collapse");await clean();await bounds();
                if(width===390)await shot("folded");
                await page.click("#collapse");
                await page.click("#openart");await art();await bounds();
                if(width===390)await shot("narrow-art");
                await page.click("#closeart");
            }
        }
        await page.click("#motion");await movie(8);
        for(const width of [320,390,640,720,721]){
            await page.setViewportSize({width,height:360});
            await frames();await bounds();await movie(8);
            assert(await page.locator("#dragon-chat-wallpaper").count());
            if(width===640)await shot("small-viewport");
        }
        await page.setViewportSize({width:640,height:330});
        await frames();await movie(8);
        assert.equal(await page.getAttribute("#collapse","aria-expanded"),"false");
        await page.click("#collapse");await movie(0);
        assert(await page.isDisabled("#motion"));
        await page.click("#collapse");await movie(8);
        assert.deepEqual(errors,[]);
        console.log("PASS IME, forced colors, five short viewports, compact toolbar and automatic collapse");
        console.log("PASS unobstructed toolbar and artwork, no task overlay,",viewports.length+1,"widths");
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,500),e.stack?.split("\n").slice(-3).join("\n").slice(-420));process.exitCode=1;});
