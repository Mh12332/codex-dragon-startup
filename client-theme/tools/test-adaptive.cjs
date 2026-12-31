// node tools/test-adaptive.cjs <chrome.exe> [--bundle]
// Synthetic offline pages only. No client installation or user data needed.
"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=p=>path.resolve(__dirname,"..",p);
const render=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const out=file("bin/adaptive45");
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
const catalog=JSON.parse(fs.readFileSync(file("bin/appearances44/catalog.json"),"utf8").replace(/^\uFEFF/,""));
const astra=catalog.find(t=>t.key==="astra");
const data=fs.readFileSync(file("assets/"+astra.asset));
const pos=data.indexOf("covr");
assert(pos>=4);
const movie={poster:"data:image/jpeg;base64,"+data.subarray(pos+20,pos+4+data.readUInt32BE(pos+4)).toString("base64"),
    movie:"data:video/mp4;base64,"+data.toString("base64")};
const enabled={energyMetrics:true,motionPolicy:"theme",taskOverview:false,autoMotion:true,economy:false};

function fakeTiming(){
    const observers=[],alarms=new Map(),now=performance.now.bind(performance);
    const query=matchMedia;
    window.matchMedia=value=>{
        const media=query(value);
        if(value.includes("prefers-reduced-motion"))globalThis.reduced=media;
        return media;
    };
    let serial=0,intervals=0;
    const timeout=setTimeout,clear=clearTimeout,interval=setInterval;
    window.setInterval=(...args)=>{intervals++;return interval(...args);};
    // Drive only the one-shot recovery timer. Let decoding and orbit ticks run.
    window.setTimeout=(fn,ms,...args)=>{
        if(ms!==8000)return timeout(fn,ms,...args);
        const id=--serial;
        alarms.set(id,fn);return id;
    };
    window.clearTimeout=id=>{if(!alarms.delete(id))clear(id);};
    performance.now=()=>now()+10000;
    globalThis.PerformanceObserver=class {
        static supportedEntryTypes=["longtask"];
        constructor(cb){this.cb=cb;}
        observe(settings){
            if(settings.type!=="longtask" || settings.buffered)throw Error("unexpected timing request");
            observers.push(this);
        }
        disconnect(){this.closed=true;}
    };
    globalThis.monitor={
        status:()=>({active:observers.filter(o=>!o.closed).length,pending:alarms.size,intervals}),
        feed({n=4,ms=180,age=0,gap=500}={}){
            const end=performance.now()-age;
            const items=Array.from({length:n},(_,i)=>({
                startTime:end-(n-i-1)*gap-ms,duration:ms,
                get attribution(){throw Error("attribution accessed");}
            }));
            observers.at(-1).cb({getEntries:()=>items});
        },
        alarm:()=>alarms.keys().next().value,
        recover(){
            if(alarms.size!==1)throw Error("expected exactly one recovery timeout");
            const [id,fn]=alarms.entries().next().value;
            alarms.delete(id);fn();
        }
    };
}

(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    const errors=[];
    async function open(init){
        const page=await browser.newPage({offline:true,viewport:{width:1366,height:820},serviceWorkers:"block",
            colorScheme:"dark",reducedMotion:"no-preference"});
        page.on("pageerror",e=>errors.push(String(e).slice(0,175)));
        page.on("request",r=>{if(!r.url().startsWith("data:"))errors.push("Unexpected request "+r.url().slice(0,80));});
        page.setDefaultTimeout(13000);
        await page.setContent(fs.readFileSync(file("tools/workspace-fixture.html"),"utf8"));
        if(init)await page.evaluate(init);
        await page.evaluate("globalThis.paint=("+render+")");
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        const state=()=>page.evaluate(()=>globalThis.__codexDragonWallpaper.layout());
        async function reason(expected){
            try{
                await page.waitForFunction(expected=>{
                    const s=globalThis.__codexDragonWallpaper.layout();
                    return s?.MotionReason===expected && s.DragonPlaying===(expected==="playing");
                },expected);
            }catch(error){
                console.error({expected,actual:await state(),errors});
                throw error;
            }
        }
        let cold=true;
        const set=async changes=>{
            const config=structuredClone(astra.payload);
            Object.assign(config.workspace,enabled,changes);
            if(cold)config.images={chat:movie};
            await page.evaluate(t=>globalThis.paint(t),config);cold=false;
            await frames();
        };
        return {page,state,set,reason,frames};
    }
    try{
        const {page,state,set,reason,frames}=await open(fakeTiming);
        const feed=async opts=>{await page.evaluate(opts=>monitor.feed(opts),opts);await frames();};
        const timers=async (active,pending)=>assert.deepEqual(await page.evaluate(()=>monitor.status()),{active,pending,intervals:0});
        const focus=async focused=>{
            await page.evaluate(focused=>{
                Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>focused});
                window.dispatchEvent(new Event(focused?"focus":"blur"));
            },focused);await frames();
        };
        const hide=async hidden=>{
            await page.evaluate(hidden=>{
                if(hidden)Object.defineProperty(document,"hidden",{configurable:true,value:true});
                else delete document.hidden;
                document.dispatchEvent(new Event("visibilitychange"));
            },hidden);await frames();
        };
        await focus(true);
        await page.evaluate(()=>document.body.append(document.createElement("video")));
        await set({autoMotion:false});await reason("playing");await timers(0,0);
        await set();await reason("playing");await timers(1,0);
        const s=await state();
        assert.equal(s.DragonVisible,true);
        assert.equal(s.DragonFocused,true);
        assert.equal(s.DragonVideos,1);
        assert.equal(await page.locator("video").count(),2,"unrelated transcript media must not count");
        assert(Number.isFinite(s.DragonPaintMs) && s.DragonPaintMs>=0);
        const stable=await page.evaluate(()=>{
            const layout=globalThis.__codexDragonWallpaper.layout,initial=layout();
            for(let i=0;i<128;i++){
                const next=layout();
                if(next.PaintCount!==initial.PaintCount || next.DragonPaintMs!==initial.DragonPaintMs)return false;
            }
            return true;
        });
        assert(stable,"repeated status samples must not force repaint");
        await feed({n:1,ms:1400});
        await feed({n:8,ms:230,age:5000});
        await reason("playing");await timers(1,0);
        await set({autoMotion:false});await set();
        await feed({n:4,ms:180,gap:260}); // a brief burst
        await reason("playing");await timers(1,0);
        await set({autoMotion:false});await set();
        await feed();await reason("adaptive");await timers(1,1);
        assert.equal((await state()).DragonVideos,0);
        assert.equal(await page.locator("video").count(),1);
        assert.equal(await page.locator("#dragon-sidebar-wallpaper canvas").evaluate(c=>c.lastFrame),5.5);
        const alarm=await page.evaluate(()=>monitor.alarm());
        await feed({n:1,ms:120});await timers(1,1);
        assert.notEqual(await page.evaluate(()=>monitor.alarm()),alarm,"continued load must extend cooldown");
        await page.evaluate(()=>monitor.recover());await reason("playing");await timers(1,0);
        console.log("PASS lightweight renderer metrics, burst filter, sustained load, one-shot hysteresis, recovery, orbit freeze and owned video count");

        await set({motionPolicy:"foreground"});await focus(false);
        await reason("background");await timers(0,0);
        assert.equal((await state()).DragonFocused,false);
        assert.equal((await state()).DragonVisible,true);
        await feed();await timers(0,0); // stale delivery from a disconnected observer
        await focus(true);await reason("playing");await timers(1,0);
        await feed({ms:125});await reason("playing");await timers(1,0);
        await set({autoMotion:false});await focus(false);await set();
        await feed({ms:125});await reason("adaptive");await timers(1,1);
        await hide(true);await reason("hidden");await timers(0,0);
        assert.equal((await state()).DragonVisible,false);
        await focus(true);await hide(false);await reason("playing");await timers(1,0);
        await feed();await reason("adaptive");
        await page.emulateMedia({reducedMotion:"reduce"});await reason("reduced");await frames();await timers(0,0);
        await page.emulateMedia({reducedMotion:"no-preference"});await reason("playing");await timers(1,0);
        // Simulate missed media events. The normal layout reply repairs a
        // stale cover instead of leaving motion off until the next resize.
        await page.evaluate(()=>{Object.defineProperty(reduced,"matches",{configurable:true,value:true});});
        await reason("reduced");await frames();await timers(0,0);
        await page.evaluate(()=>{delete reduced.matches;});
        await reason("playing");await timers(1,0);
        for(const [choice,expected] of [[{economy:true},"economy"],[{motionPolicy:"still"},"still"],[{autoMotion:false},"playing"]]){
            await feed();await reason("adaptive");
            await set(choice);await reason(expected);await timers(0,0);
            await set();await reason("playing");await timers(1,0);
        }
        await feed();await reason("adaptive");
        await page.evaluate(()=>globalThis.paint({mode:"off",workspace:{},chat:{enabled:false},sidebar:{enabled:false}}));
        await timers(0,0);
        assert.equal(await state(),null);
        await page.close();
        console.log("PASS foreground, side-by-side window, visibility, reduced motion, economy, stills, opt-out and stale observer teardown");

        const fallback=await open(()=>{globalThis.PerformanceObserver=undefined;});
        await fallback.set();await fallback.reason("playing");await fallback.page.close();
        console.log("PASS unsupported performance API degrades to explicit playback policy");

        // Match the desktop renderer's isolated JS realm. Pressure comes
        // from work on the synthetic host page, never from the test bridge.
        const {page:host}=await open();
        const session=await host.context().newCDPSession(host);
        const frameId=(await session.send("Page.getFrameTree")).frameTree.frame.id;
        const {executionContextId:contextId}=await session.send("Page.createIsolatedWorld",{frameId,worldName:"DragonOfflineTest"});
        async function evaluate(expression){
            const reply=await session.send("Runtime.evaluate",{contextId,expression,returnByValue:true,awaitPromise:true});
            if(reply.exceptionDetails)throw Error(reply.exceptionDetails.text);
            return reply.result.value;
        }
        const config=structuredClone(astra.payload);
        Object.assign(config.workspace,enabled);
        config.images={chat:movie};
        await evaluate("("+render+")("+JSON.stringify(config)+")");
        assert(await host.evaluate(()=>!globalThis.__codexDragonWallpaper));
        async function expectPlayback(reason,count){
            const until=Date.now()+15000;
            let sample;
            do{
                sample=await evaluate("globalThis.__codexDragonWallpaper.layout()");
                if(sample?.MotionReason===reason && sample.DragonVideos===count && sample.DragonPlaying===!!count)return;
                await host.waitForTimeout(125);
            }while(Date.now()<until);
            assert.fail("expected "+reason+" in isolated world, got "+JSON.stringify(sample));
        }
        await expectPlayback("playing",1);
        // Four bounded stalls on a disposable test page exercise Chromium's
        // real delivery, followed by automatic recovery without input.
        await host.evaluate(async()=>{
            for(let i=0;i<4;i++){
                await new Promise(r=>setTimeout(r,300));
                const end=performance.now()+185;
                while(performance.now()<end){}
            }
        });
        await expectPlayback("adaptive",0);
        await expectPlayback("playing",1);
        assert.deepEqual(errors,[]);
        console.log("PASS native Chromium isolated-world longtask observer, video release and automatic resume");
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,350),e.stack?.split("\n").slice(-4).join("\n").slice(-550));process.exitCode=1;});
