// node tools/test-focus.cjs <chrome> [--bundle]
// Synthetic thread, local artwork and an isolated, offline browser profile.
const fs=require("node:fs"),assert=require("node:assert/strict"),{chromium}=require("playwright");
process.chdir(__dirname+"/..");
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");
const out="bin/motifs30";
fs.mkdirSync(out,{recursive:true});
const config={
    mode:"shared",chat:{enabled:true,hash:"rain",strength:76,zoom:100,x:82,y:40,blur:0,fit:"cover",fadeMode:"native"},
    sidebar:{enabled:false},reading:67,readWidth:48,edge:115,frost:94,crown:{design:"lunar",hue:"lagoon",level:72},
    workspace:{mode:"full",framing:true,portraitScale:100,focusFade:true,motif:"ripple",messages:true,composer:true,sidebar:true}
};
const wide={width:1800,height:960};
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking"]});
    try{
        const page=await browser.newPage({offline:true,viewport:wide,reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",route=>{errors.push("unexpected request");return route.abort()});
        await page.setContent(fs.readFileSync("tools/workspace-fixture.html","utf8"));
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        const set=async(workspace={},strength=76)=>{
            const cfg={...config,workspace:{...config.workspace,...workspace},chat:{...config.chat,strength}};
            await page.evaluate(c=>globalThis.__codexDragonWallpaper.set(c),cfg);
            await frames();
        };
        const state=()=>page.evaluate(()=>{
            const frame=document.querySelector("#dragon-chat-wallpaper");
            const art=getComputedStyle(frame.firstElementChild);
            const side=document.querySelector("#dragon-sidebar-wallpaper");
            return {
                focused:frame.hasAttribute("data-dragon-focused"),
                opacity:Number(art.opacity),variable:frame.style.getPropertyValue("--dragon-focus-art"),
                sidebar:side?Number(getComputedStyle(side.firstElementChild).opacity):null,
                chart:getComputedStyle(frame).backgroundImage,
                size:art.backgroundSize.split(" ").map(parseFloat),left:parseFloat(art.backgroundPositionX),
                host:frame.getBoundingClientRect().width,framed:art.maskComposite.includes("intersect")
            };
        });
        // Inspect browser listeners without replacing the page's event methods.
        const session=await page.context().newCDPSession(page);
        const {result:{objectId}}=await session.send("Runtime.evaluate",{expression:"document"});
        const listeners=async()=>{
            const {listeners}=await session.send("DOMDebugger.getEventListeners",{objectId,depth:1});
            return ["focusin","focusout"].map(type=>listeners.filter(l=>l.type===type).length);
        };
        const baseline=await listeners();
        const watched=baseline.map(n=>n+1);
        const editor=page.locator(".ProseMirror");
        const draft="清空搜索框后，旧请求还能改动列表吗？帮我补一个回归测试。";
        const selection=()=>editor.evaluate(el=>{
            const range=getSelection();
            return [el.textContent,document.activeElement===el,el.contains(range.anchorNode),range.isCollapsed,range.anchorOffset];
        });
        const layout=()=>page.evaluate(()=>Array.from(document.querySelectorAll("form,form button,.ProseMirror,.turn,.bubble,.markdown h2,.markdown pre,nav button,nav a,h1"),el=>{
            const {x,y,width,height}=el.getBoundingClientRect();
            return [x,y,width,height];
        }));
        const assertFade=async(focused,enabled=true,strength=76)=>{
            const s=await state();
            assert.equal(s.focused,focused);
            assert(Math.abs(s.opacity-strength*(focused ? .0035 : .01))<1e-5,"unexpected portrait opacity "+s.opacity);
            assert.equal(s.sidebar,strength/100,"sidebar must not fade with the composer");
            assert.equal(!!s.variable,enabled);
            assert.deepEqual(await listeners(),enabled?watched:baseline);
        };
        const image="data:image/png;base64,"+fs.readFileSync("assets/astra-rain.png").toString("base64");
        await page.evaluate("("+source+")("+JSON.stringify({...config,images:{chat:image}})+")");
        await frames();
        await assertFade(false);
        const wideLayout=await layout();
        const initial=await state();
        assert.equal(await page.locator("[data-dragon-day]").count(),0);
        assert(initial.framed && initial.chart.includes("data:image/svg+xml"));
        await editor.click();
        await page.keyboard.insertText(draft);
        await page.mouse.move(2,1);
        await frames();
        await assertFade(true);
        assert.deepEqual(await layout(),wideLayout);
        assert.deepEqual(await selection(),[draft,true,true,true,draft.length]);
        await page.screenshot({path:out+"/rain-focus.png",animations:"disabled",caret:"initial"});

        await set({decorIntensity:0});await assertFade(true);
        assert.equal(await page.locator("[data-dragon-tone]").count(),0);
        await page.locator('[aria-label="复制回答"]').focus();await assertFade(false);
        await editor.focus();await assertFade(true);
        for(const [decorIntensity,expected] of [[35,.35],[0,0],["invalid",1],[115,1],[100,1]]){
            await set({decorIntensity});await assertFade(true);
            const actual=await page.evaluate(()=>{
                const box=document.querySelector("[data-dragon-composer]");
                return box?Number(getComputedStyle(box).getPropertyValue("--dragon-alpha")):0;
            });
            assert.equal(actual,expected);
            assert.deepEqual(await layout(),wideLayout);
        }
        await set({});
        console.log("PASS zero intensity retains focus behavior, bounds and reset");

        // Moving focus within the form to actions, tools or popovers must
        // restore the art. A plain-text composer should still opt in.
        await editor.press("Tab");
        await assertFade(false);
        await page.evaluate(()=>{
            const probe=document.createElement("div");
            probe.id="probe";probe.style.cssText="position:fixed;bottom:0;right:0";
            probe.innerHTML='<textarea></textarea><div role="dialog"><textarea></textarea></div>';
            document.querySelector("form").append(probe);
        });
        await page.locator("#probe > textarea").focus();
        await assertFade(true);
        await page.locator("#probe [role=dialog] textarea").focus();
        await assertFade(false);
        await page.locator("#probe").evaluate(el=>el.remove());
        await editor.focus();await page.keyboard.press("End");
        for(let i=0;i<4;i++){
            await set({focusFade:false});await assertFade(false,false);
            await set({});await assertFade(true);
            await page.locator('[aria-label="复制回答"]').focus();await assertFade(false);
            await editor.focus();await assertFade(true);
        }
        await page.keyboard.press("End");
        const caret=await selection();
        assert.deepEqual(caret,[draft,true,true,true,draft.length]);
        for(const flags of [{composer:false},{mode:"off"},{focusFade:undefined},{focusFade:"false"}]){
            await set(flags);await assertFade(false,false);
            await set({mode:"quiet"},50);await assertFade(true,true,50);
            assert.deepEqual(await selection(),caret);
        }
        await set();
        assert.deepEqual(await layout(),wideLayout);
        console.log("PASS focused draft, controls, dialog exclusion, repeated toggles, strength and listener counts");

        // A moderately wide canvas lets all three scales fit before the
        // compositor's safety caps. The right anchor and aspect stay fixed.
        await page.setViewportSize({width:1570,height:1000});await frames();
        const fixed=await layout();
        const scale=async portraitScale=>{
            await set({portraitScale});
            const s=await state();
            assert(s.framed && s.size.every(px=>Number.isFinite(px)&&px>0));
            assert(Math.abs(s.left+s.size[0]-s.host)<.1,"right anchor moved");
            assert.deepEqual(await layout(),fixed);
            assert.deepEqual(await selection(),caret);
            return s.size;
        };
        const normal=await scale(100),small=await scale(75),large=await scale(125);
        for(let i=0;i<2;i++){
            assert(Math.abs(small[i]-normal[i]*.75)<.1);
            assert(Math.abs(large[i]-normal[i]*1.25)<.1);
        }
        assert.deepEqual(await scale(20),small);
        assert.deepEqual(await scale(999),large);
        assert.deepEqual(await scale(-20),normal);
        assert.deepEqual(await scale(undefined),normal);
        await scale(75);
        assert.deepEqual(await scale("future"),normal,"invalid scale must restore 100% instead of keeping stale CSS");
        await set({motif:"classic"});
        const classic=(await state()).chart;
        assert(classic.includes("data:image/svg+xml"));
        for(const motif of ["unknown","__proto__",null]){
            await set({motif});
            assert.equal((await state()).chart,classic);
            assert.equal(await page.locator("[data-dragon-motif]").count(),0);
        }
        await set({framing:false});
        const unframed=await state();
        assert(!unframed.framed);assert.equal(unframed.chart,"none");
        await set();
        await page.setViewportSize({width:750,height:680});await frames();
        const narrow=await state();
        assert(!narrow.framed);assert.equal(narrow.chart,"none");assert(narrow.focused);
        await page.setViewportSize(wide);await frames();
        const restored=await state();
        assert.deepEqual(restored.size,initial.size);assert.equal(restored.chart,initial.chart);
        assert.deepEqual(await selection(),caret);
        console.log("PASS portrait scale 75/100/125, clamp, defaults, unknown motifs, narrow and restored framing");

        // Exercise the real transition as well. Wait on the final rendered
        // value, so these checks don't depend on fixed timers or frame rate.
        const art=page.locator("#dragon-chat-wallpaper > div:first-child");
        const duration=()=>art.evaluate(el=>parseFloat(getComputedStyle(el).transitionDuration));
        const settled=opacity=>page.waitForFunction(value=>{
            const el=document.querySelector("#dragon-chat-wallpaper > div:first-child");
            return Math.abs(Number(getComputedStyle(el).opacity)-value)<1e-5;
        },opacity,{timeout:5000});
        assert.equal(await duration(),0);
        await page.emulateMedia({reducedMotion:"no-preference"});await frames();
        assert(await duration()>0);
        const add=page.locator('[aria-label="添加"]');
        await add.focus();await settled(.76);await assertFade(false);
        await editor.focus();await frames();await add.focus();await frames();
        await editor.focus();await settled(.266);await assertFade(true);
        await page.keyboard.press("End");
        assert.deepEqual(await selection(),caret);
        await page.emulateMedia({reducedMotion:"reduce"});await frames();
        console.log("PASS reduced motion and rapid animated focus reversals");

        const clean=async()=>{
            assert.equal(await page.locator(".dragon-wallpaper-layer,[data-dragon-tone],[data-dragon-motif],[data-dragon-focused],[data-dragon-composer]").count(),0);
            assert.deepEqual(await listeners(),baseline);
            assert.deepEqual(await selection(),caret);
        };
        await page.emulateMedia({forcedColors:"active"});await frames();await clean();
        await page.emulateMedia({forcedColors:"none"});await frames();await assertFade(true);
        await page.evaluate(()=>globalThis.__codexDragonWallpaper.set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}}));
        await frames();await clean();
        await editor.press("Tab");await editor.focus();await frames();
        assert.deepEqual(await listeners(),baseline);
        assert.equal(await editor.textContent(),draft);
        assert.deepEqual(errors,[]);
        console.log("PASS forced colors, live restoration, shutdown and draft preservation");
    }finally{await browser.close()}
})().catch(error=>{console.error(error.message.slice(0,360),error.stack?.split("\n").slice(-4).join("\n").slice(-500));process.exitCode=1});
