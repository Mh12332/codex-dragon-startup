const {chromium} = require("playwright");
const fs = require("node:fs"), assert = require("node:assert/strict");
process.chdir(__dirname+"/..");
(async()=>{
    const browser = await chromium.launch({executablePath:process.argv[2],headless:true});
    try {
        const page = await browser.newPage({viewport:{width:1440,height:876},reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e));
        await page.setContent(`<style>
        body{display:flex;margin:0;background:#10141f;color:#eee;--color-surface:#10141f;font:15px Microsoft YaHei UI}
        aside{display:flex;position:relative;width:300px;height:100vh}
        .flex{display:flex;flex:1;overflow:hidden}
        nav{padding:30px 18px;line-height:3.25}
        .zone{position:absolute;inset:0;pointer-events:none}
        #handle{pointer-events:auto;position:absolute;right:-5px;width:10px;top:0;bottom:0;z-index:30;cursor:col-resize}
        main{position:relative;flex:1;height:100vh}
        section{height:100%;box-sizing:border-box;padding:14% 10%}
        </style><aside class="app-shell-left-panel"><div class="flex flex-1 overflow-hidden"><nav class="sidebar-navigation">Codex<br>新聊天<br>搜索<br>项目<br>　Astra · 星轨<br>　外观设置</nav></div>
        <div class="zone"><div id="handle" class="group/panel-resizer"><div class="sidebar-resize-handle-line"></div></div></div></aside>
        <main><section class="thread-scroll-container"><h2>今天想做点什么？</h2></section></main>`);
        await page.evaluate(()=>{
            const bar=document.querySelector("#handle");
            bar.onpointerdown=e=>bar.setPointerCapture(e.pointerId);
            bar.onpointermove=e=>{if(bar.hasPointerCapture(e.pointerId))document.querySelector("aside").style.width=e.clientX+"px"};
        });
        const pic={enabled:true,strength:37,zoom:125,blur:0,x:46,y:0,fit:"cover",fadeMode:"native"};
        const cfg={mode:"orbit",chat:{enabled:false},sidebar:{enabled:true,strength:62},reading:35,readWidth:45,edge:115,frost:100};
        const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");
        const set=o=>page.evaluate(next=>globalThis.__codexDragonWallpaper.set(next),o);
        const canvas=page.locator("aside canvas");
        assert((await page.evaluate("("+source+")("+JSON.stringify(cfg)+")")).sidebar);
        const pixels=()=>canvas.evaluate(c=>c.toDataURL());
        const still=await pixels();
        fs.writeFileSync("bin/Orbit.png",Buffer.from(still.split(",")[1],"base64"));
        // Chrome can round antialiased edges differently after reallocating
        // the backing store. Compare decoded pixels after an actual redraw.
        const checkChart=async message=>{
            const same=await canvas.evaluate(async(c,previous)=>{
                const image=new Image();image.src=previous;await image.decode();
                if(c.width!==image.width||c.height!==image.height)return false;
                const sample=document.createElement("canvas");
                sample.width=c.width;sample.height=c.height;
                const ctx=sample.getContext("2d",{willReadFrequently:true});
                const read=source=>{
                    ctx.drawImage(source,0,0);
                    return ctx.getImageData(0,0,c.width,c.height).data;
                };
                const a=read(image),b=read(c);
                let delta=0,outliers=0;
                for(let i=0;i<a.length;i++){
                    const error=Math.abs(a[i]-b[i]);
                    delta+=error;
                    if(error>32)outliers++;
                }
                return delta/a.length<.05 && outliers<24;
            },still);
            assert(same,message);
        };
        const changeTheme=async light=>{
            await page.evaluate(light=>{
                document.body.style.setProperty("--color-surface",light?"#f5f2ff":"#10141f");
                document.body.style.background="var(--color-surface)";
                document.body.style.color=light?"#283550":"#eee";
            },light);
            await page.waitForFunction(light=>getComputedStyle(document.querySelector("aside canvas"))
                .filter.includes("invert")===light,light,{timeout:2000});
        };
        await changeTheme(true);
        assert((await pixels())===still,"switching palette must preserve the static dial");
        await page.screenshot({path:"bin/Orbit-light.png"});
        await changeTheme(false);
        async function drag(to) {
            const x=await page.locator("aside").evaluate(el=>el.offsetWidth);
            assert.equal(await page.evaluate(x=>document.elementFromPoint(x+2,320).id,x),"handle");
            await page.mouse.move(x+2,320);await page.mouse.down();
            await page.mouse.move(to,320,{steps:6});await page.mouse.up();
            await page.waitForFunction(n=>globalThis.__codexDragonWallpaper.layout()?.SideWidth===n,to,{timeout:2500});
        }
        await drag(218);await drag(440);await drag(300);
        const frozen=await pixels(); await page.waitForTimeout(160); assert((await pixels())===frozen);
        await checkChart("restoring the sidebar width must restore the chart");
        // A renderer reset clears the backing store without replacing the canvas.
        await canvas.evaluate(c=>{c.width=c.width; c.dispatchEvent(new Event("contextrestored"))});
        await checkChart("the static chart must survive a context reset");
        const movie=fs.readFileSync("assets/Astra.mp4"),pos=movie.indexOf("covr");
        const poster="data:image/jpeg;base64,"+movie.subarray(pos+20,pos+4+movie.readUInt32BE(pos+4)).toString("base64");
        const chat={...pic,data:{poster,movie:"data:video/mp4;base64,"+movie.toString("base64")},hash:"A"};
        await page.emulateMedia({reducedMotion:"no-preference"});
        await set({...cfg,chat});
        await page.waitForFunction(()=>document.querySelector("video")?.currentTime>.3);
        assert.equal(await page.locator("video").count(),1);
        assert((await pixels())!==frozen);
        await page.screenshot({path:"bin/Orbit-chat.png"});
        // Model a minimized window without interacting with another desktop app.
        const hidden=hide=>page.evaluate(hide=>{
            if(hide)Object.defineProperty(document,"hidden",{configurable:true,value:true});
            else delete document.hidden;
            document.dispatchEvent(new Event("visibilitychange"));
        },hide);
        await hidden(true);
        const paused=await pixels();
        assert(await page.locator("video").evaluate(v=>v.paused));
        await page.waitForTimeout(180);
        assert((await pixels())===paused,"background dial should not redraw");
        await hidden(false);
        await page.waitForFunction(()=>!document.querySelector("video").paused);
        await page.emulateMedia({reducedMotion:"reduce"});
        await page.waitForFunction(()=>!document.querySelector("video"));
        await page.waitForFunction(()=>document.querySelector("aside canvas")?.lastFrame===5.5);
        const restored=await pixels();
        await page.waitForTimeout(180);
        assert((await pixels())===restored,"reduced motion should restore the static dial");
        await checkChart("animated content must leave no trails over the chart");
        await page.emulateMedia({forcedColors:"active"});
        await page.waitForFunction(()=>!document.querySelector(".dragon-wallpaper-layer"));
        await page.emulateMedia({forcedColors:"none"});
        await page.waitForFunction(()=>document.querySelector("aside canvas")?.lastFrame===5.5);
        await checkChart("leaving forced colors must rebuild the static chart");
        await page.emulateMedia({reducedMotion:"no-preference"});
        await page.waitForFunction(()=>document.querySelector("video")?.currentTime>.1);
        await set({...cfg,chat:{...pic,hash:"A",strength:44},sidebar:{enabled:true,strength:25}});
        await drag(240);
        await page.waitForTimeout(300);
        assert.equal(await canvas.evaluate(c=>c.width),240);
        await page.screenshot({path:"bin/Orbit-240.png"});
        const cached={...pic,hash:"A"};
        await set({...cfg,chat:cached,mode:"shared",sidebar:{enabled:false}});await drag(360);
        for(const mode of ["independent","art","off"]){
            await set({...cfg,chat:cached,mode,sidebar:{...pic,data:poster}});
            assert.equal(await canvas.count(),0);
            await drag(mode==="art"?400:270);
        }
        await set({...cfg,sidebar:{enabled:false}});
        assert.equal(await page.locator(".dragon-wallpaper-layer").count(),0);
        assert.deepEqual(errors,[]);
        console.log("PASS orbit themes, hidden window, reduced motion, forced colors, canvas recovery, video and native divider");
    } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
