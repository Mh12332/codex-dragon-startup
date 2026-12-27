// Historical command name. The task centre now lives entirely in the tray.
// Exercise the read-only opt-in approval signal on an isolated synthetic page.
"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=name=>path.resolve(__dirname,"..",name);
const source=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const out=file("bin/tray42");
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
const id="01a2aaaa-1234-7788-abcd-0123456789ab";
const local="/local/"+id;
const off={enabled:false};
const art="data:image/png;base64,"+fs.readFileSync(file("assets/astra-rain.png")).toString("base64");
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1707,height:876},serviceWorkers:"block"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",r=>r.request().isNavigationRequest()
            ?r.fulfill({body:fs.readFileSync(file("tools/workspace-fixture.html")),contentType:"text/html; charset=utf-8"}):r.abort());
        await page.goto("https://offline.invalid"+local);
        await page.evaluate("window.mount=("+source+");void 0");
        const set=async(taskOverview,wallpaper=true)=>{
            const cfg={mode:wallpaper?"shared":"off",sidebar:off,chat:wallpaper?{enabled:true,hash:"rain",strength:62,zoom:100,
                x:82,y:40,blur:0,fit:"cover",fadeMode:"native"}:off,images:wallpaper?{chat:art}:{},reading:70,readWidth:48,edge:115,frost:90,
                crown:{design:"aurora",hue:"violet",level:62},workspace:{mode:"full",motif:"voyage",
                    taskOverview,companion:"animated",taskOnly:true,energyMetrics:true,messages:true,composer:true,sidebar:true}};
            await page.evaluate(c=>mount(c),cfg);
        };
        const navigate=p=>page.evaluate(p=>history.replaceState(null,"",p),p);
        const status=()=>page.evaluate(()=>{
            const m=globalThis.__codexDragonWallpaper.layout();
            if(m && JSON.stringify(m).includes("sensitive"))throw Error("content in geometry record");
            const fields=Object.keys(m||{}).filter(k=>k.startsWith("Task"));
            return Object.fromEntries(fields.map(k=>[k,m[k]]));
        });
        const absent=async()=>assert.deepEqual(await status(),{});
        const expect=async waiting=>assert.deepEqual(await status(),{TaskSession:id,TaskWaiting:waiting,TaskFocused:await page.evaluate(()=>document.hasFocus())});
        const clean=async()=>assert.equal(await page.locator("#dragon-task-monitor,.dragon-activity-pin,[data-dragon-activity],[data-dragon-companion]").count(),0);
        await page.evaluate(()=>{
            const card=document.createElement("div");
            card.id="simulated";
            card.setAttribute("data-composer-request-card","");
            card.innerHTML='<button type="button">sensitive approval</button>';
            card.firstChild.onclick=()=>window.unexpectedClick=true;
            document.querySelector("form").prepend(card);
            document.querySelector(".ProseMirror").focus();
            document.title="sensitive task title";
        });
        await set(false);await absent();await clean();
        await set("true");await absent();
        await set(true);await expect(false);
        await page.evaluate(()=>document.getElementById("simulated").dataset.codexApprovalSurface="true");
        await expect(true);await clean();
        await page.screenshot({path:path.join(out,"approval.png")});
        await page.evaluate(()=>document.querySelector(".thread-scroll-container").append(document.querySelector("[data-thread-scroll-footer]")));
        await expect(true);
        console.log("PASS ordinary and compact footer, opt-in only, messages private, no widget or status pin");
        const card=page.locator("#simulated"),button=card.locator("button");
        for(const [node,key,value] of [[card,"hidden",""],[card,"inert",""],[card,"aria-hidden","true"],[card,"data-state","closed"],
            [card,"data-app-shell-active-page","false"],[card,"role","dialog"],[card,"data-turn-key","turn"],[card,"style","opacity:0"],
            [card,"style","visibility:hidden"],[card,"style","position:fixed;top:-1000px"],[card,"style","display:none"],
            [button,"disabled",""],[button,"aria-disabled","true"],[button,"aria-haspopup","menu"]]){
            await node.evaluate((e,[k,v])=>e.setAttribute(k,v),[key,value]);await expect(false);
            await node.evaluate((e,k)=>e.removeAttribute(k),key);await expect(true);
        }
        await page.evaluate(()=>{
            const block=document.createElement("div");block.id="overlay";
            block.style.cssText="position:fixed;inset:0;z-index:99999";document.body.append(block);
        });
        await expect(false);
        await page.evaluate(()=>document.getElementById("overlay").remove());
        await expect(true);
        console.log("PASS hidden, closed, disabled, dialog, transcript, covered and offscreen cards");
        for(const url of ["/","/local/not-a-thread","/c/"+id,"/thread/"+id,local+"/details","/project/"+id,"/dots#"+local,"/?next="+local]){
            await navigate(url);await absent();
        }
        await navigate("/index.html#"+local+"?from=demo");await expect(true);
        await navigate("/index.html");await absent();
        await page.evaluate(id=>{
            const node=document.createElement("div");
            node.id="portal";
            node.dataset.aboveComposerPortal="true";
            node.dataset.aboveComposerConversationId=id;
            node.style.display="none"; // Empty containers in the native shell are normally collapsed.
            document.querySelector("[data-thread-scroll-footer]").prepend(node);
        },id);
        await absent();
        const portal=page.locator("#portal");
        await portal.evaluate(e=>e.dataset.aboveComposerFixedContentPortal="true");await expect(true);
        await portal.evaluate(e=>{
            delete e.dataset.aboveComposerFixedContentPortal;
            e.dataset.aboveComposerProgressContent="true";
        });await expect(true);
        await navigate("/c/"+id);await absent();
        await navigate("/index.html#/dots");await absent();
        await navigate("/index.html");await expect(true);
        await portal.evaluate(e=>e.dataset.aboveComposerConversationId="private");await absent();
        await portal.evaluate((e,id)=>{
            e.dataset.aboveComposerConversationId=id;
            const other=e.cloneNode(true);other.id="conflict";other.dataset.aboveComposerConversationId=id.replace(/.$/,"0");
            e.after(other);
        },id);
        await absent();await navigate(local);await absent();
        await page.locator("#conflict").evaluate(e=>e.remove());await expect(true);
        await navigate("/index.html");await set(false,false);
        await portal.evaluate(e=>{
            const read=e.getAttribute;
            e.getAttribute=function(k){
                if(k==="data-above-composer-conversation-id")throw Error("read identifier while opted out");
                return read.call(e,k);
            };
        });
        await absent();
        await portal.evaluate(e=>e.remove());await set(true);
        console.log("PASS memory-router portal, strict IDs, ambiguous transitions, no ID access after opt-out");
        await navigate(local+"?foo=sensitive");await expect(true);
        await page.evaluate(()=>Object.defineProperty(document,"hasFocus",{value:()=>false,configurable:true}));
        await expect(true);
        assert.equal((await status()).TaskFocused,false);
        await page.evaluate(()=>delete document.hasFocus);
        await page.evaluate(()=>Object.defineProperty(document,"hidden",{value:true,configurable:true}));
        await absent();
        await page.evaluate(()=>delete document.hidden);await expect(true);
        await set(true,false);await expect(true);await clean();
        assert.equal(await page.locator(".dragon-wallpaper-layer").count(),0);
        await set(false,false);await absent();await clean();
        assert(!await page.evaluate(()=>window.unexpectedClick));
        assert.deepEqual(errors,[]);
        console.log("PASS route allowlist, visibility, task-only observation and opt-out");
    }finally{await browser.close();}
})().catch(e=>{console.error(e.stack?.slice(-900));process.exitCode=1;});
