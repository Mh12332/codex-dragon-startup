const {chromium}=require("playwright");
const fs=require("node:fs"), assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
// Advance only the retry clock in a disposable page. Successful decodes use
// Chrome's real PNG decoder. No launcher or second image transfer is involved.
async function deferredDecode(page,source,test) {
    await page.setContent('<style>body{display:flex;margin:0}aside{width:240px;height:100vh}main{width:800px;height:100vh}.thread-scroll-container{height:100%}</style><aside class="app-shell-left-panel"></aside><main><section class="thread-scroll-container"></section></main>');
    const initial=await page.evaluate(test=>{
        const canvas=document.createElement("canvas");
        canvas.width=canvas.height=64;
        function picture(color) {
            const ctx=canvas.getContext("2d");
            ctx.fillStyle=color;ctx.fillRect(0,0,64,64);
            return {enabled:true,strength:42,zoom:100,blur:0,x:50,y:50,fit:"cover",
                fadeMode:"native",hash:color,data:canvas.toDataURL()};
        }
        const target=picture("purple"),other=picture("cyan"),off={enabled:false};
        const decode=HTMLImageElement.prototype.decode;
        const timer=window.setTimeout;
        let now=0;
        const state=window.probe={target,other,off,attempts:0,healthy:0,advance:n=>now+=n};
        performance.now=()=>now;
        window.setTimeout=(fn,ms,...args)=>timer(fn,[180,650,1500].includes(ms)?0:ms,...args);
        HTMLImageElement.prototype.decode=function(){
            if(this.src!==target.data) {state.healthy++;return decode.call(this);}
            if(++state.attempts<=4 || test==="bounded")return Promise.reject(new Error("renderer unavailable"));
            if(test.startsWith("inflight"))return new Promise(resolve=>state.resume=resolve).then(()=>decode.call(this));
            return decode.call(this);
        };
        return test==="sidebar"?{mode:"independent",chat:other,sidebar:target}:{mode:"off",chat:target,sidebar:off};
    },test);
    await page.evaluate("("+source+")("+JSON.stringify(initial)+")");
    await page.evaluate(async test=>{
        const app=globalThis.__codexDragonWallpaper, p=window.probe;
        const set=app.set;
        let pending;
        app.set=(...args)=>pending=set(...args);
        const check=(ok,msg)=>{if(!ok)throw new Error(msg+" (attempts "+p.attempts+")");};
        const poll=async ms=>{p.advance(ms);app.layout();await pending;};
        await poll(1499);
        check(p.attempts===4,"first batch or cooldown");
        if(test==="paused"){
            Object.defineProperty(document,"hidden",{configurable:true,value:true});
            await poll(5000);
            delete document.hidden;
            check(p.attempts===4,"retried hidden page");
            const dot=document.createElement("div");
            dot.setAttribute("data-orbit-profile","");dot.style.cssText="width:120px;height:80px";
            document.body.append(dot);
            await poll(5000);dot.remove();
            check(p.attempts===4,"retried Dot page");
        }
        if(test==="forced")return;
        if(test.startsWith("inflight")){
            p.advance(2000);app.layout();
            check(!!p.resume,"missing in-flight decode");
        }
        if(test==="inflight hidden"){
            Object.defineProperty(document,"hidden",{configurable:true,value:true});
            document.dispatchEvent(new Event("visibilitychange"));
            p.resume();await pending;
            await poll(9000);
            check(!document.querySelector("#dragon-chat-wallpaper") && p.attempts===5,"mounted hidden page");
            delete document.hidden;
            document.dispatchEvent(new Event("visibilitychange"));
            return;
        }
        if(test.endsWith("disable")||test.endsWith("replace")){
            const replace=test.endsWith("replace"),old=pending,attempts=p.attempts;
            await app.set({mode:"off",chat:replace?p.other:p.off,sidebar:p.off});
            if(p.resume){p.resume();await old;}
            await poll(9000);
            const frame=document.querySelector("#dragon-chat-wallpaper");
            check(p.attempts===attempts,"superseded image was retried");
            check(replace?frame?.firstElementChild.style.backgroundImage.includes(p.other.data):!frame,"old image remounted");
            return;
        }
        await poll(1);
        if(test==="bounded"){
            check(p.attempts===8,"first deferred batch");
            await poll(5999);check(p.attempts===8,"second batch ran too early");
            await poll(1);await poll(9000);await poll(9000);
            check(p.attempts===12 && !app.layout(),"malformed image retried forever");
        }else{
            const layout=app.layout();
            check(p.attempts===5 && layout?.ChatPainted,"chat did not recover");
            if(test==="sidebar")check(layout.SidebarPainted && p.healthy===1,"healthy layer decoded twice");
        }
    },test);
    if(test==="forced"){
        await page.emulateMedia({forcedColors:"active"});
        await page.evaluate(()=>{window.probe.advance(5000);globalThis.__codexDragonWallpaper.layout();});
        assert.equal(await page.evaluate(()=>window.probe.attempts),4);
        await page.emulateMedia({forcedColors:"none"});
        await page.waitForFunction(()=>globalThis.__codexDragonWallpaper.layout()?.ChatPainted,null,{timeout:2100});
        assert.equal(await page.evaluate(()=>window.probe.attempts),5);
    }
    if(test==="inflight hidden"){
        await page.waitForSelector("#dragon-chat-wallpaper",{state:"attached",timeout:2100});
        assert.equal(await page.evaluate(()=>window.probe.attempts),5);
    }
}
(async()=>{
    const browser=await chromium.launch({executablePath:process.argv[2],headless:true});
    try {
        const source=process.argv[3] && !process.argv[3].startsWith("--") ? fs.readFileSync(process.argv[3],"utf8") : require("./renderer-source.cjs")(process.argv[3]==="--bundle");
        const movie=fs.readFileSync("assets/Astra.mp4"), i=movie.indexOf("covr");
        const poster="data:image/jpeg;base64,"+movie.subarray(i+20,i+4+movie.readUInt32BE(i+4)).toString("base64");
        const settings={mode:"orbit",chat:{enabled:true,strength:44,zoom:125,blur:0,x:46,y:0,fit:"cover",fadeMode:"native",hash:"A"},
            sidebar:{enabled:true,strength:25},images:{chat:poster},reading:35,readWidth:45,edge:115};
        const failures=[];
        for(const test of ["zero width","decode once","lost style","lost video","lost orbit","delayed visibility","deep clone","lost paint"]){
            const page=await browser.newPage();
            try {
                await page.setContent('<style>body{display:flex;margin:0}aside{width:240px;height:100vh}main{width:800px;height:100vh}.thread-scroll-container{height:100%}</style><aside class="app-shell-left-panel"></aside><main><section class="thread-scroll-container"></section></main>');
                await page.evaluate(test=>{
                    if(test==="zero width")document.querySelector("main").style.width="0px";
                    if(test==="delayed visibility")document.querySelector("main").style.visibility="hidden";
                    const decode=HTMLImageElement.prototype.decode;
                    window.decodes=0;
                    HTMLImageElement.prototype.decode=function(){
                        if(++window.decodes===1 && test==="decode once")return Promise.reject(new Error("transient"));
                        return decode.call(this);
                    };
                },test);
                const opts=test==="lost video"?{...settings,images:{chat:{poster,movie:"data:video/mp4;base64,"+movie.toString("base64")}}}:settings;
                await page.evaluate("("+source+")("+JSON.stringify(opts)+")");
                await page.waitForTimeout(180);
                await page.evaluate(test=>{
                    if(test==="zero width")document.querySelector("main").style.width="800px";
                    if(test==="delayed visibility")document.querySelector("main").style.visibility="visible";
                    if(test==="lost style")document.querySelector("#dragon-chat-wallpaper-css").remove();
                    if(test==="lost video")document.querySelector("video").remove();
                    if(test==="lost orbit")document.querySelector("aside canvas").remove();
                    if(test==="lost paint"){
                        document.querySelector("#dragon-chat-wallpaper").firstElementChild.remove();
                        document.querySelector("#dragon-sidebar-wallpaper").lastElementChild.remove();
                    }
                    if(test==="deep clone"){
                        window.originalFrame=document.querySelector("#dragon-chat-wallpaper");
                        for(const pane of document.querySelectorAll("main,aside"))pane.replaceWith(pane.cloneNode(true));
                        // A third-party element with a colliding ID must survive.
                        const other=document.createElement("div");
                        other.id="dragon-chat-wallpaper";other.className="dragon-wallpaper-layer";
                        other.setAttribute("aria-hidden","true");other.dataset.unrelated="yes";
                        document.querySelector("main").append(other);
                    }
                },test);
                await page.waitForFunction(test=>{
                    const layout=globalThis.__codexDragonWallpaper.layout();
                    const layers=document.querySelectorAll("[data-dragon-wallpaper-owner]");
                    if(test==="deep clone" && !window.originalFrame.isConnected)return false;
                    return layers.length===2 && Array.from(layers).every(el=>el.children.length===2) &&
                        layout?.SidebarPainted && document.querySelector("aside canvas") && document.querySelector("#dragon-chat-wallpaper-css") &&
                        document.querySelector("#dragon-chat-wallpaper") && (test!=="lost video" || document.querySelector("video")?.currentTime>0);
                },test,{timeout:2100,polling:test==="zero width"?500:200});
                const state=await page.evaluate(()=>[globalThis.__codexDragonWallpaper.layout().ChatPainted,window.decodes]);
                assert.deepEqual(state,[true,test==="decode once"?2:1]);
                if(test==="deep clone"){
                    await page.evaluate(()=>globalThis.__codexDragonWallpaper.set({mode:"off",chat:{enabled:false}}));
                    assert.equal(await page.locator("[data-dragon-wallpaper-owner]").count(),0);
                    assert.equal(await page.locator("[data-unrelated]").count(),1);
                }
                console.log("PASS",test);
            }catch(e){failures.push(test);console.error(test,e.message.slice(0,130))}
            finally {await page.close()}
        }
        for(const test of ["chat","sidebar","bounded","paused","forced","pending disable","pending replace","inflight disable","inflight replace","inflight hidden"]){
            const page=await browser.newPage();
            try {await deferredDecode(page,source,test);console.log("PASS deferred decode",test);}
            catch(e){failures.push(test);console.error(test,e.message.slice(0,230));}
            finally {await page.close();}
        }
        assert.deepEqual(failures,[]);
    } finally {await browser.close()}
})().catch(e=>{console.error(e.message);process.exitCode=1});
