// node tools/test-sidebar-video.cjs <chrome.exe> [--bundle]
// Synthetic chat and local MP4s only. No desktop settings or user sessions.
"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=name=>path.resolve(__dirname,"..",name);
const source=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const out=file("bin/sidebar-video46");
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
const rails=["jelly","mist","halo","tide","swallow","equinox","paper","tracery"].map(key=>"side-"+key);
const fixture=process.argv.includes("--fixture");
function film(key){
    const data=fs.readFileSync(file("assets/"+key+".mp4"));
    const i=data.indexOf("covr");
    assert(data.length<=12*1024*1024 && i>=4 && data.toString("ascii",i+8,i+12)==="data",key+" cover");
    const poster=data.subarray(i+20,i+4+data.readUInt32BE(i+4));
    assert.equal(poster.readUInt16BE(0),0xffd8);
    return {movie:"data:video/mp4;base64,"+data.toString("base64"),poster:"data:image/jpeg;base64,"+poster.toString("base64")};
}
const wide={width:1520,height:886},compact={width:755,height:810};
(async()=>{
    const browser=await chromium.launch({executablePath:process.argv[2],headless:true,
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:wide,serviceWorkers:"block",reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message.slice(0,150)));
        page.on("request",r=>{if(!r.url().startsWith("data:"))errors.push(r.url().slice(0,96));});
        await page.setContent(fs.readFileSync(file("tools/workspace-fixture.html"),"utf8"));
        await page.evaluate(()=>{
            globalThis.state=()=>globalThis.__codexDragonWallpaper.layout();
            globalThis.chatVideo=()=>document.querySelector("#dragon-chat-wallpaper video");
            globalThis.railVideo=()=>document.querySelector("#dragon-sidebar-wallpaper video");
            globalThis.dial=()=>document.querySelector("#dragon-sidebar-wallpaper canvas");
            globalThis.artwork={};
            globalThis.focused=true;
            document.hasFocus=()=>globalThis.focused;
            // Deterministic local load signal; media decoding stays native.
            globalThis.PerformanceObserver=class{
                static supportedEntryTypes=["longtask"];
                constructor(cb){this.send=cb;}
                observe(){globalThis.pressure=this;}
                disconnect(){if(globalThis.pressure===this)globalThis.pressure=null;}
            };
        });
        await page.evaluate("globalThis.paint=("+source+");void 0");
        // A partial run is useful while the new encodes are being produced.
        // The normal release test always requires every vertical film.
        const available=fixture?rails.filter(name=>fs.existsSync(file("assets/"+name+".mp4"))):rails;
        for(const key of ["LunaSol",...available])
            await page.evaluate(({key,art})=>{artwork[key]=art;},{key,art:film(key)});
        const keys=available.length?available:["LunaSol"];
        const first=keys[0];
        const frames=()=>page.evaluate(async()=>{for(let i=0;i<4;i++)await new Promise(requestAnimationFrame);});
        const state=()=>page.evaluate(()=>state());
        const set=async(options={})=>{
            await page.evaluate(async({side,chat="image",mode="independent",still=false,economy=false,
                policy="theme",auto=false,sideCold=false,hashOnly=false,level=45})=>{
                const chatStill=chat==="cover";
                const picture=(hash,on,posterOnly,strength)=>({enabled:on,hash,strength,zoom:100,x:50,y:50,
                    blur:0,fit:"cover",fadeMode:"native",still:posterOnly});
                const opt={mode,chat:picture(chat,chat!=="off",chatStill,55),
                    sidebar:mode==="orbit"?{enabled:true,strength:level}:
                        picture(side+(sideCold?"-cover":""),mode==="independent",sideCold,level),
                    workspace:{mode:"full",messages:true,sidebar:true,composer:true,energyMetrics:true,
                        motionPolicy:still?"still":policy,economy,autoMotion:auto},
                    frost:95,reading:80,readWidth:52,edge:115,crown:{level:55,design:"line",hue:"lagoon"}};
                if(!hashOnly)opt.images={chat:chat==="movie"?artwork.LunaSol:artwork.LunaSol.poster,
                    sidebar:mode==="independent"?(sideCold?artwork[side].poster:artwork[side]):null};
                await paint(opt);
            },{side:first,...options});
            await frames();
        };
        const playing=async(chat,side)=>{
            await page.waitForFunction(({chat,side})=>{
                const ok=node=>node && !node.paused && node.readyState>=2 && node.currentTime>0 &&
                    node.style.visibility==="visible" && !node.error && node.muted && node.defaultMuted &&
                    node.loop && node.playsInline && !node.controls && node.disablePictureInPicture;
                const m=state(),n=Number(chat)+Number(side);
                return (chat?ok(chatVideo()):!chatVideo()) && (side?ok(railVideo()):!railVideo()) &&
                    m?.DragonVideos===n && m?.DragonPlayingCount===n && m?.DragonPlaying===!!n && (!n||m.MotionReason==="playing");
            },{chat,side},{timeout:9000});
        };
        const release=async()=>{
            assert(await page.evaluate(()=>!oldRail.isConnected && oldRail.paused && !oldRail.hasAttribute("src")),
                "auxiliary decoder retained");
        };
        const remember=()=>page.evaluate(()=>{globalThis.oldRail=railVideo();});
        const visible=async show=>{
            await page.evaluate(show=>{
                if(show)delete document.hidden;
                else Object.defineProperty(document,"hidden",{configurable:true,value:true});
                document.dispatchEvent(new Event("visibilitychange"));
            },show);
            await frames();
        };
        await page.focus(".ProseMirror");
        await set({chat:"off"});
        await playing(false,true);
        assert.equal((await state()).ChatPainted,false);
        for(const side of keys){
            await remember();
            await set({side});
            await playing(false,true);
            if(side!==first)await release();
            const geometry=await page.evaluate(()=>{
                const v=railVideo(),box=v.getBoundingClientRect(),pane=v.closest(".dragon-wallpaper-layer").getBoundingClientRect();
                const art=v.parentElement.style;
                return {width:v.videoWidth,height:v.videoHeight,duration:v.duration,passive:getComputedStyle(v).pointerEvents==="none",
                    poster:art.backgroundImage.startsWith('url("data:image/jpeg'),opacity:+art.opacity,
                    covered:box.width>=pane.width-.1&&box.height>=pane.height-.1,
                    aligned:Math.abs(box.width-parseFloat(art.backgroundSize))<1&&Math.abs(box.left-pane.left-parseFloat(art.backgroundPositionX))<1};
            });
            assert(geometry.passive&&geometry.covered&&geometry.aligned&&geometry.poster&&geometry.opacity===.45,side+" "+JSON.stringify(geometry));
            if(side!=="LunaSol")assert(geometry.width===480&&geometry.height===1440&&Math.abs(geometry.duration-12)<.1,side+" vertical 12s");
            await page.screenshot({path:path.join(out,side+".png"),animations:"disabled"});
        }
        await page.evaluate(()=>{const v=railVideo();v.currentTime=v.duration-.18;});
        await page.waitForFunction(()=>railVideo().currentTime>0&&railVideo().currentTime<2&&!railVideo().paused,null,{timeout:5000});
        // The first item on the moving sidebar shelf is a live canvas. No
        // movie should remain mounted while it runs without a chat wallpaper.
        await remember();
        await set({mode:"orbit",chat:"off",level:62});
        await release();await playing(false,false);
        assert.equal((await state()).MotionReason,"playing");
        assert(await page.evaluate(()=>{
            globalThis.oldDial=dial();
            globalThis.firstFrame=oldDial?.lastFrame;
            return Number.isFinite(firstFrame)&&+oldDial.parentElement.style.opacity===.62;
        }),"live dial with independent opacity");
        await page.waitForFunction(()=>oldDial.lastFrame!==firstFrame,null,{timeout:3000});
        await set({mode:"orbit",chat:"off",still:true});
        await playing(false,false);
        assert.equal((await state()).MotionReason,"still");
        assert.equal(await page.evaluate(()=>dial()?.lastFrame),5.5);
        await set({chat:"cover"});await playing(false,true);
        assert(await page.evaluate(()=>!oldDial.isConnected&&!dial()),"switching to film must release the dial");
        await remember();
        await set({chat:"movie"});await playing(true,true);
        assert(await page.evaluate(()=>oldRail===railVideo()),"chat switch recreated side");
        await page.evaluate(()=>{globalThis.oldChat=chatVideo();});
        await set({chat:"movie",hashOnly:true,level:52});await playing(true,true);
        assert(await page.evaluate(()=>oldChat===chatVideo()&&oldRail===railVideo()&&railVideo().parentElement.style.opacity==="0.52"));
        await page.evaluate(()=>railVideo().dispatchEvent(new Event("waiting")));
        assert.equal((await state()).DragonPlayingCount,1);
        await page.evaluate(()=>railVideo().dispatchEvent(new Event("playing")));
        await playing(true,true);
        assert(await page.evaluate(()=>document.activeElement===document.querySelector(".ProseMirror")));
        console.log("PASS independent dock, image and still chat, cold start, crop, loop, concurrent players and cached updates");
        await remember();
        await set({chat:"movie",mode:"orbit"});await release();await playing(true,false);
        assert(await page.evaluate(()=>oldChat===chatVideo()&&Number.isFinite(dial()?.lastFrame)));
        await set({chat:"movie"});await playing(true,true);
        assert(await page.evaluate(()=>oldChat===chatVideo()&&!dial()),"dial switch replaced chat decoder");
        await remember();
        console.log("PASS film to native dial and back, independent clock, still frame and primary decoder continuity");
        await page.setViewportSize(compact);await frames();await playing(true,false);await release();
        await page.setViewportSize(wide);await frames();await playing(true,true);
        await remember();await visible(false);await release();
        assert.equal((await state()).MotionReason,"hidden");
        await visible(true);await playing(true,true);
        await set({chat:"movie",policy:"foreground"});await remember();
        for(const on of [false,true]){
            await page.evaluate(on=>{globalThis.focused=on;window.dispatchEvent(new Event(on?"focus":"blur"));},on);
            await frames();
            if(!on){await release();assert.equal((await state()).MotionReason,"background");}
            else await playing(true,true);
        }
        assert(await page.evaluate(()=>chatVideo()===oldChat),"primary decoder replaced");
        await remember();await page.evaluate(()=>railVideo().dispatchEvent(new Event("error")));
        await frames();await playing(true,false);await release();
        assert(await page.evaluate(()=>chatVideo()===oldChat),"side decoder failure restarted chat");
        await set({chat:"movie"});await playing(true,true);
        await page.evaluate(()=>chatVideo().dispatchEvent(new Event("error")));
        await frames();await playing(false,true);
        await set({chat:"movie",auto:true});await playing(true,true);
        await page.evaluate(()=>{
            const now=performance.now();
            pressure.send({getEntries:()=>[1800,1200,600,0].map(age=>({startTime:now-age-200,duration:200}))});
        });
        await frames();await playing(false,false);assert.equal((await state()).MotionReason,"adaptive");
        await set({auto:false});await playing(false,true);
        assert(await page.evaluate(()=>!globalThis.pressure));
        console.log("PASS dock collapse, hidden release, foreground, recovery, media errors and adaptive pressure");
        for(const [opts,reason] of [[{still:true,sideCold:true},"still"],[{economy:true,sideCold:true},"economy"]]){
            await remember();await set(opts);await playing(false,false);await release();
            assert.equal((await state()).MotionReason,reason);
            await set();await playing(false,true);
        }
        await page.emulateMedia({reducedMotion:"reduce"});await frames();await playing(false,false);
        assert.equal((await state()).MotionReason,"reduced");
        await page.emulateMedia({reducedMotion:"no-preference"});await playing(false,true);
        await remember();await set({chat:"movie",mode:"shared"});await release();await playing(true,false);
        await page.waitForSelector("#dragon-sidebar-wallpaper canvas",{timeout:5000});
        await set({chat:"movie"});await playing(true,true);
        assert.equal(await page.locator("#dragon-sidebar-wallpaper canvas").count(),0);
        await remember();await page.emulateMedia({forcedColors:"active"});await frames();await release();
        assert.equal(await page.locator(".dragon-wallpaper-layer,video").count(),0);
        await page.emulateMedia({forcedColors:"none"});await playing(true,true);
        await remember();await set({mode:"off",chat:"off"});await release();
        assert.equal(await page.locator(".dragon-wallpaper-layer,video").count(),0);
        assert.deepEqual(errors,[]);
        console.log("PASS global stills, energy, reduced motion, single shared decoder, forced colors, teardown,",keys.length,"films");
    }finally{await browser.close();}
})().catch(error=>{console.error(error.stack?.slice(0,700));process.exitCode=1;});
