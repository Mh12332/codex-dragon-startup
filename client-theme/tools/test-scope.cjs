// node tools/test-scope.cjs <chrome> [--bundle]. All pages and pixels are synthetic.
const {chromium}=require("playwright"),fs=require("node:fs"),assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
const read=name=>fs.readFileSync(name,"utf8");
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");

(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--disable-sync","--host-resolver-rules=MAP * ~NOTFOUND"]});
    try{
        const page=await browser.newPage({offline:true,serviceWorkers:"block",viewport:{width:1800,height:960},reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",route=>{errors.push("unexpected request");return route.abort();});
        await page.setContent(read("tools/workspace-fixture.html"));
        const image=await page.evaluate(()=>{
            window.settle=async()=>{for(let i=0;i<4;i++)await new Promise(resolve=>requestAnimationFrame(resolve));};
            const c=document.createElement("canvas");c.width=128;c.height=72;
            return c.toDataURL();
        });
        const config={mode:"shared",chat:{enabled:true,hash:"test",strength:72,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
            sidebar:{enabled:false},reading:70,readWidth:48,edge:115,frost:90,crown:{design:"aurora",hue:"violet",level:62},
            workspace:{mode:"full",messages:true,composer:true,sidebar:true,framing:true}};
        const set=async cfg=>{
            await page.evaluate(v=>globalThis.__codexDragonWallpaper.set(v),cfg);
            await page.evaluate(()=>settle());
        };
        await page.evaluate("("+source+")("+JSON.stringify({...config,images:{chat:image}})+")");
        await page.evaluate(()=>settle());

        // A protected ancestor outside the thread must also block scope creation.
        const dialog=await page.evaluate(async()=>{
            const thread=document.querySelector(".thread-scroll-container"),title=thread.querySelector("h2");
            const wrapped=document.createElement("div");wrapped.setAttribute("role","alertdialog");wrapped.style.height="100%";
            thread.before(wrapped);wrapped.append(thread);await settle();
            const result={marked:thread.hasAttribute("data-dragon-messages"),cleared:wrapped.hasAttribute("data-dragon-chat-clear"),
                mask:getComputedStyle(thread).maskImage,heading:getComputedStyle(title).backgroundImage};
            wrapped.replaceWith(thread);await settle();
            const tip=document.createElement("div");tip.setAttribute("role","tooltip");
            tip.innerHTML='<img width="128" height="100">';
            thread.querySelector(".markdown").append(tip);await settle();
            result.image=tip.firstChild.hasAttribute("data-dragon-chat-image");
            result.restored=thread.hasAttribute("data-dragon-messages")&&getComputedStyle(title).backgroundImage!=="none";
            tip.remove();await settle();
            return result;
        });

        // Exercise a real mode change with chat left on, and keep the same flyout.
        const flyout=await page.evaluate(async()=>{
            const panel=document.createElement("aside");panel.setAttribute("data-app-shell-floating-left-panel","");
            panel.style.cssText="position:absolute;inset:0 auto 0 0;background-color:rgb(123,45,67)";
            document.body.append(panel);await settle();
            return panel.hasAttribute("data-dragon-floating-sidebar");
        });
        assert(flyout,"shared flyout was never attached");
        const modes={};
        for(const mode of ["independent","off"]){
            await set({...config,mode,workspace:{...config.workspace,sidebar:false}});
            modes[mode]=await page.evaluate(()=>{
                const panel=document.querySelector("[data-app-shell-floating-left-panel]");
                return [panel.hasAttribute("data-dragon-floating-sidebar"),getComputedStyle(panel).backgroundColor,
                    !!document.querySelector("#dragon-chat-wallpaper")];
            });
        }
        await page.locator("[data-app-shell-floating-left-panel]").evaluate(n=>n.remove());
        await set(config);

        // A replacement pane cloned while decorated may not appear until after
        // the style was turned off. Neither it nor the old layer owns the UI.
        const suspend=selector=>page.evaluate(async selector=>{
            const copy=document.querySelector(selector).cloneNode(true);
            copy.style.display="none";copy.dataset.suspended="";document.body.append(copy);await settle();
        },selector);
        const resume=selector=>page.evaluate(async selector=>{
            const copy=document.querySelector("[data-suspended]");
            document.querySelector(selector).replaceWith(copy);
            delete copy.dataset.suspended;copy.style.removeProperty("display");await settle();
        },selector);
        await suspend("main");
        await set({...config,workspace:{...config.workspace,mode:"off"}});
        await resume("main");
        const counts=()=>page.evaluate(()=>[
            document.querySelectorAll("[data-dragon-tone],[data-dragon-composer],[data-dragon-messages]").length,
            document.querySelectorAll("[data-dragon-wallpaper-owner]").length,
            getComputedStyle(document.querySelector("h2")).backgroundImage!=="none"
        ]);
        const replaced=[await counts()];
        await set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
        replaced.push(await counts());
        await set({...config,images:{chat:image}});
        replaced.push(await counts());
        // The disabled pane still needs retired copies removed, even though
        // its live layer no longer mounts and the other pane remains enabled.
        await suspend("main");
        await set({...config,mode:"orbit",chat:{enabled:false},sidebar:{enabled:true,strength:42}});
        await resume("main");replaced.push(await counts());
        await set({...config,images:{chat:image}});
        await suspend("aside");
        await set({...config,mode:"off",sidebar:{enabled:false}});
        await resume("aside");replaced.push(await counts());
        await set(config);

        // When height limits the portrait, its left edge can be farther right
        // than the reading lane. A reversed stop makes a hard vertical seam.
        await page.setViewportSize({width:3200,height:458});
        const horizontal=await page.evaluate(async()=>{
            await settle();
            const art=document.querySelector("#dragon-chat-wallpaper > div:first-child").style;
            if(!art.maskComposite.includes("intersect"))return [];
            return Array.from(art.maskImage.matchAll(/(-?\d+(?:\.\d+)?)px/g),m=>Number(m[1])).slice(0,4);
        });
        await page.setViewportSize({width:1800,height:960});
        await page.evaluate(()=>settle());

        // Do not call set() between toggles. Only the observer can restore these.
        const changes=await page.evaluate(async()=>{
            const thread=document.querySelector(".thread-scroll-container"),marker=document.createElement("div");
            thread.querySelector(".markdown").append(marker);await settle();
            const under=()=>thread.hasAttribute("data-dragon-under-header");
            const fade=[under()];
            marker.setAttribute("data-app-shell-fade","");await settle();fade.push(under());
            marker.removeAttribute("data-app-shell-fade");await settle();fade.push(under());
            const home=document.createElement("section"),form=document.querySelector("form");
            home.className="group/home-composer-layout";home.style.cssText="height:100%;padding-top:82px";
            home.innerHTML='<div style="view-transition-name:var(--vt-splash-screen-headline)"><div class="heading-xl"><div><h1 class="inline">Hello</h1></div></div></div>';
            form.dataset.composerPlacement="home";home.append(form);thread.replaceWith(home);
            document.querySelector("[data-thread-scroll-footer]").remove();await settle();
            const decorated=()=>[home.hasAttribute("data-dragon-home"),getComputedStyle(home.querySelector("h1"),"::after").content!=="none"];
            const temporary=[decorated()];
            home.dataset.temporaryChat="true";await settle();temporary.push(decorated());
            delete home.dataset.temporaryChat;await settle();temporary.push(decorated());
            return {fade,temporary};
        });
        const orderedStops=horizontal.length===4&&horizontal[0]<horizontal[1]&&horizontal[1]<=horizontal[2]&&horizontal[2]<horizontal[3];
        assert.deepEqual({dialog,modes,replaced,orderedStops,changes,errors},{
            dialog:{marked:false,cleared:false,mask:"none",heading:"none",image:false,restored:true},
            modes:{independent:[false,"rgb(123, 45, 67)",true],off:[false,"rgb(123, 45, 67)",true]},
            replaced:[[0,2,false],[0,0,false],[3,2,true],[1,1,false],[2,1,true]],orderedStops:true,
            changes:{fade:[true,false,true],temporary:[[true,true],[false,false],[true,true]]},
            errors:[]
        });
        console.log("PASS protected roots and images, disabled flyout, hidden clone, wide portrait, attribute-only fade and temporary chat");
    }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
