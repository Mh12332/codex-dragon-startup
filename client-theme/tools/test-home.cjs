// Synthetic new-chat screen. No attached browser, accounts or conversation data.
const { chromium }=require("playwright"),fs=require("node:fs"),assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
const out="bin/home30",read=name=>fs.readFileSync(name,"utf8");
fs.mkdirSync(out,{recursive:true});
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");

(async()=>{
    const browser=await chromium.launch({executablePath:process.argv[2],headless:true,args:["--disable-background-networking"]});
    try{
        const page=await browser.newPage({viewport:{width:1440,height:960},reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",route=>{errors.push("unexpected request");return route.abort();});
        await page.setContent(read("tools/workspace-fixture.html"));
        await page.addStyleTag({content:`
          #home{position:relative;display:grid;align-items:center;min-height:100%;padding:40px 16px}
          #inner{width:min(760px,100%);margin:auto;min-width:0}
          .heading-xl{text-align:center;line-height:1.4;margin-bottom:26px}
          h1{font-size:clamp(23px,3vw,29px);font-weight:600;margin:0}.inline{display:inline}
          [data-home-ambient-suggestions]{display:flex;flex-wrap:wrap;justify-content:center;gap:10px;margin-top:25px}
          [data-home-suggestion-group]{display:contents}
          [data-home-ambient-suggestions] button{border-radius:14px;background:var(--line);padding:10px 16px;gap:9px}
          [data-home-ambient-suggestions] button:focus-visible{outline:2px solid var(--token)}
          [data-highlighted]{background:var(--token)!important}
          button[disabled]{opacity:.4}
          #fixtures{position:absolute;left:0;bottom:0;opacity:0;pointer-events:none}
        `});
        await page.evaluate(()=>{
            const q=s=>document.querySelector(s),form=q("form");
            q("header strong").textContent="新对话";
            q("header .right").innerHTML='<button id="temp">临时聊天</button>';
            form.dataset.composerPlacement="home";
            form.removeAttribute("data-thread-find-composer");
            q("[data-thread-scroll-footer]").remove();
            q(".thread-scroll-container").outerHTML=`
              <section id="home" class="group/work-home-content">
                <div id="inner" class="group/home-composer-layout">
                  <div style="view-transition-name:var(--vt-splash-screen-headline)">
                    <div class="heading-xl"><div>
                      <h1 class="inline" id="hero">今天想做些什么？</h1>
                      <h1 id="measure" class="inline" aria-hidden="true" style="visibility:hidden;position:absolute">今天想做些什么？</h1>
                    </div></div>
                  </div>
                  <div data-home-below-composer>
                    <div data-home-ambient-suggestions>
                      <div data-home-suggestion-group>
                        <button id="first" data-home-suggestion-id="one">梳理项目结构</button>
                        <button id="second" data-home-suggestion-id="two">检查最近改动</button>
                        <button id="third" data-home-suggestion-id="three">补充单元测试</button>
                      </div>
                      <div id="fixtures">
                        <div data-home-suggestion-group>
                          <button disabled data-home-suggestion-id="four">不可用</button>
                          <button data-highlighted data-home-suggestion-id="five">高亮</button>
                          <button aria-disabled="true" data-home-suggestion-id="six">只读</button>
                          <button id="dismiss" aria-label="关闭">×</button>
                        </div>
                        <div data-home-suggestion-group inert><button data-home-suggestion-id="seven">停用</button></div>
                        <div role="dialog"><div data-home-suggestion-group><button data-home-suggestion-id="eight">对话框</button></div></div>
                      </div>
                    </div>
                  </div>
                </div>
              </section>`;
            q("[data-home-below-composer]").before(form);
            for(const [i,id] of ["first","second","third"].entries()){
                q("#"+id).prepend(document.querySelectorAll("nav button svg")[i].cloneNode(true));
                q("#"+id).onclick=()=>document.body.dataset.action=id;
            }
        });
        const frames=()=>page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve(true)))));
        const paint=(selector,prop="backgroundImage",pseudo=null)=>page.locator(selector).evaluate((e,[prop,pseudo])=>getComputedStyle(e,pseudo)[prop],[prop,pseudo]);
        const snapshot=()=>page.evaluate(()=>Array.from(document.querySelectorAll("#home button,#home h1,form,.ProseMirror"),node=>{
            const {x,y,width,height}=node.getBoundingClientRect();
            return [node.textContent,x,y,width,height];
        }));
        const guarded=()=>page.evaluate(()=>Array.from(document.querySelectorAll("#fixtures button,#temp,#measure"),el=>{
            const s=getComputedStyle(el);
            return [s.color,s.backgroundImage,s.boxShadow,s.position,s.textShadow,getComputedStyle(el,"::after").content];
        }));
        const shot=name=>page.screenshot({path:out+"/"+name+".png",animations:"disabled"});
        const active=()=>page.locator("[data-dragon-home]").count();
        const set=async cfg=>{
            if(!await page.evaluate(()=>!!globalThis.__codexDragonWallpaper))await page.evaluate("("+source+")("+JSON.stringify(cfg)+")");
            else await page.evaluate(v=>globalThis.__codexDragonWallpaper.set(v),cfg);
            await frames();
        };
        const config={mode:"shared",chat:{enabled:true,hash:"desk",strength:66,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
            sidebar:{enabled:false},reading:71,readWidth:52,edge:115,frost:90,crown:{design:"aurora",hue:"violet",level:62},
            workspace:{mode:"full",framing:true,messages:true,composer:true,sidebar:true}};
        const off={mode:"off",chat:{enabled:false},sidebar:{enabled:false}};
        const art=name=>"data:image/png;base64,"+fs.readFileSync("assets/astra-"+name+".png").toString("base64");
        const before=await snapshot();
        for(const day of [false,true]){
            await page.evaluate(day=>document.body.classList.toggle("light",day),day);
            const safe=await guarded(),ink=await paint("#hero","color");
            const key=day?"white":"desk";
            await set({...config,chat:{...config.chat,hash:key},images:{chat:art(key)}});
            assert.equal(await active(),1);
            assert.equal(await page.locator("#home[data-dragon-day]").count(),Number(day));
            assert.notEqual(await paint("#hero","color"),ink);
            assert.match(await paint("#hero","maskImage","::after"),/svg/);
            assert.equal(await paint("#hero","pointerEvents","::after"),"none");
            assert.match(await paint("#first"),/gradient/);
            assert.deepEqual(await guarded(),safe,"protected controls");
            assert.deepEqual(await snapshot(),before,"native geometry");
            await shot(day?"light":"dark");
            await set(off);
            assert.equal(await active(),0);
            assert.equal(await paint("#hero","color"),ink);
            assert.equal(await paint("#first"),"none");
            console.log("PASS "+(day?"light":"dark")+" home, layout, exclusions and cleanup");
        }
        await page.evaluate(()=>document.body.classList.remove("light"));
        await set({...config,images:{chat:art("desk")}});
        const normal=await paint("#first");
        await page.locator("#first").hover();
        assert.notEqual(await paint("#first"),normal);
        await page.locator("#first").click();
        assert.equal(await page.locator("body").getAttribute("data-action"),"first");
        await page.keyboard.press("Tab");
        assert.equal(await page.evaluate(()=>document.activeElement.id),"second");
        assert.equal(await paint("#second"),"none");
        assert.equal(await paint("#second","outlineStyle"),"solid");
        await page.keyboard.press("Enter");
        assert.equal(await page.locator("body").getAttribute("data-action"),"second");
        await page.locator(".ProseMirror").click();
        await page.keyboard.insertText("从启动入口开始。");
        await page.mouse.move(1,1);
        await set({...config,workspace:{...config.workspace,mode:"quiet"},crown:{...config.crown,hue:"glacier"}});
        assert(Number(await paint("#hero","opacity","::after"))<.5);
        assert.equal(await page.locator("#home").getAttribute("data-dragon-tone"),"glacier");
        await shot("quiet");
        await page.setViewportSize({width:480,height:535});await frames();
        assert.equal(await paint("#hero","content","::after"),"none");
        assert.equal(await page.evaluate(()=>document.querySelector("#home").scrollWidth<=document.querySelector("#home").clientWidth),true);
        await shot("compact");
        await page.setViewportSize({width:1440,height:960});
        await set({...config,workspace:{...config.workspace,composer:false}});
        assert.equal(await active(),0);
        await set({...config,workspace:{...config.workspace,mode:"off"}});
        assert.equal(await active(),0);
        await page.locator("#home").evaluate(n=>n.removeAttribute("class"));
        await set(config);
        assert.equal(await page.locator("#inner[data-dragon-home]").count(),1,"fallback home");
        await page.locator("#inner").evaluate(n=>n.dataset.temporaryChat="true");
        await set(config);
        assert.equal(await active(),0,"temporary chat");
        await page.locator("#inner").evaluate(n=>{
            delete n.dataset.temporaryChat;
            n.insertAdjacentHTML("beforeend",'<section class="thread-scroll-container" style="height:8px"></section>');
        });
        await set(config);assert.equal(await active(),0,"existing thread");
        await page.locator(".thread-scroll-container").evaluate(n=>n.remove());
        await set(config);assert.equal(await active(),1);
        await page.emulateMedia({forcedColors:"active"});await frames();
        assert.equal(await active(),0,"forced colors");
        assert.equal(await paint("#hero","content","::after"),"none");
        await page.emulateMedia({forcedColors:"none"});await frames();
        assert.equal(await active(),1,"forced colors recovery");
        await set(off);
        assert.equal(await page.locator(".ProseMirror").innerText(),"从启动入口开始。");
        assert.equal(await page.locator("[data-dragon-tone], [data-dragon-home], .dragon-wallpaper-layer").count(),0);
        assert.deepEqual(errors,[]);
        console.log("PASS keyboard, pointer, draft, quiet, compact, preferences, fallback, temporary chat, thread, forced colors");
    }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
