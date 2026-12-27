// Interaction and native-state checks for the composer and sidebar finishes.
const {chromium}=require("playwright"),fs=require("node:fs"),assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
const out="bin/composer30";
fs.mkdirSync(out,{recursive:true});
const read=name=>fs.readFileSync(name,"utf8");
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking"]});
    try {
        const page=await browser.newPage({viewport:{width:1800,height:960},reducedMotion:"reduce"});
        const errors=[];
        await page.route("**/*",route=>{errors.push("unexpected request");return route.abort();});
        page.on("pageerror",e=>errors.push(e.message));
        await page.setContent(read("tools/workspace-fixture.html"));
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        const shot=name=>page.screenshot({path:out+"/"+name+".png",animations:"disabled"});
        const dimensions=()=>page.evaluate(()=>Array.from(document.querySelectorAll(
            "nav button,nav .row, [data-composer-body],.ProseMirror,footer button"),el=>{
                const {x,y,width,height}=el.getBoundingClientRect();return [x,y,width,height];
            }));
        const shell=page.locator("[data-composer-surface-variant]"),plus=page.locator("[data-composer-navigation-target='add-context']");
        const active=page.locator("[data-app-action-sidebar-thread-row]"),dock=page.locator("#dragon-sidebar-wallpaper");
        const value=(node,key="backgroundImage",pseudo=null)=>node.evaluate((n,[k,p])=>getComputedStyle(n,p)[k],[key,pseudo]);
        const attr=(node,key,v)=>node.evaluate((n,[k,v])=>v==null?n.removeAttribute(k):n.setAttribute(k,v),[key,v]);
        const native=await dimensions();
        const base={mode:"shared",chat:{enabled:true,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
            sidebar:{enabled:false},reading:70,readWidth:48,edge:115,frost:90,
            workspace:{mode:"full",messages:true,composer:true,sidebar:true,framing:true}};
        const set=async cfg=>{
            if(!await page.evaluate(()=>!!globalThis.__codexDragonWallpaper))await page.evaluate("("+source+")("+JSON.stringify(cfg)+")");
            else await page.evaluate(v=>globalThis.__codexDragonWallpaper.set(v),cfg);
            await frames();
        };
        let preset;
        for(const [hash,hue,design,strength,light] of [["desk","violet","aurora",64,true],["codex","glacier","lunar",72,false]]){
            await page.evaluate(light=>document.body.classList.toggle("light",light),light);
            preset={...base,chat:{...base.chat,hash,strength},crown:{hue,design,level:62}};
            await set({...preset,images:{chat:"data:image/png;base64,"+fs.readFileSync("assets/astra-"+hash+".png").toString("base64")}});
            assert.deepEqual(await dimensions(),native);
            for(const node of [shell,dock]){
                assert.notEqual(await value(node,"maskImage","::before"),"none");
                assert.equal(await value(node,"pointerEvents","::before"),"none");
            }
            assert.notEqual(await value(plus),"none");
            assert.notEqual(await value(active),"none");
            await shot(hash);
        }
        console.log("PASS day and night, native geometry, noninteractive ornaments");
        for(const [k,v] of [["disabled",""],["aria-expanded","true"],["data-state","open"],["aria-busy","true"],
            ["data-composer-navigation-highlight",""],["data-composer-navigation-selected",""],["data-composer-dropdown-foreground","warning"]]){
            await attr(plus,k,v);assert.equal(await value(plus),"none",k);await attr(plus,k,null);
        }
        await plus.focus();assert.equal(await value(plus),"none","focus-visible");
        await plus.click();await page.locator(".ProseMirror").click();
        await page.keyboard.insertText("按最后一次输入的文件名更新列表。");
        assert.equal(await value(shell,"opacity","::before"),"1");await shot("focus");
        await attr(shell,"data-composer-drag-active","");assert.equal(await value(shell),"none");
        await attr(shell,"data-composer-drag-active",null);
        const body=page.locator("[data-composer-body]");
        for(const [k,v] of [["data-visible-attachments",""],["data-dictation-view","waveform"]]){
            await attr(body,k,v);assert.equal(await value(shell,"content","::before"),"none",k);await attr(body,k,null);
        }
        const project=page.locator("[data-app-action-sidebar-project-row]");
        const heading=await value(project);await project.hover();assert.equal(await value(project),heading,"expanded project hover");
        await page.locator("form").evaluate(form=>form.insertAdjacentHTML("beforeend",
            '<div data-composer-utility-bar-scroll-area><button type="button" data-composer-navigation-target="workspace-project"><span data-clear-selector-icon><svg/></span></button></div>'));
        const utility=page.locator("[data-composer-utility-bar-scroll-area]"),icon=utility.locator("svg");
        assert.notEqual(await value(icon,"color"),await value(utility,"color"));
        await attr(utility.locator("span"),"data-composer-dropdown-foreground","warning");
        assert.equal(await value(icon,"color"),await value(utility,"color"));await utility.evaluate(el=>el.remove());
        await attr(active,"aria-current",null);assert.notEqual(await value(active),"none","active row fallback");
        await attr(active,"data-app-action-sidebar-thread-selected","true");assert.equal(await value(active),"none");
        await attr(active,"data-app-action-sidebar-thread-selected","false");
        const nav=page.locator("nav");
        await attr(nav,"data-sidebar-drag-cover","");assert.equal(await value(active),"none");
        await attr(nav,"data-sidebar-drag-cover",null);
        const selection=await value(active);
        await page.locator("[data-interactive-row-link]").click();
        assert.equal(await value(active),selection,"selected row hover");
        console.log("PASS menus, keyboard focus, dictation, attachments, project drag and multi-selection");
        await set({...preset,workspace:{...base.workspace,mode:"quiet"}});
        assert(Number(await value(shell,"opacity","::before")) < .5);await shot("quiet");
        await set(preset);
        await page.setViewportSize({width:640,height:840});
        await attr(shell,"data-composer-layout","single-line");await frames();
        assert.equal(await value(shell,"height","::before"),"7px");
        await page.emulateMedia({forcedColors:"active"});await frames();
        for(const node of [shell,plus,active])assert.equal(await value(node),"none");
        await page.emulateMedia({forcedColors:"none"});await frames();
        await set({...preset,workspace:{...base.workspace,mode:"off"}});
        for(const node of [shell,plus,active])assert.equal(await value(node),"none");
        assert.deepEqual(errors,[]);
        console.log("PASS quiet, narrow window, forced colors and off");
    }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
