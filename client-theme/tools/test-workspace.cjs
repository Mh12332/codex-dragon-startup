// Native selectors in an offline shell, no user messages or browser profile.
const { chromium }=require("playwright"),fs=require("node:fs"),assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
const out="bin/workspace30";
fs.mkdirSync(out,{recursive:true});
const read=path=>fs.readFileSync(path,"utf8");
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");
const artwork=key=>"assets/astra-"+key+".png";
const poster=key=>"data:image/png;base64,"+fs.readFileSync(artwork(key)).toString("base64");
(async()=>{
  const browser=await chromium.launch({executablePath:process.argv[2],headless:true,args:["--disable-background-networking"]});
  try{
    const page=await browser.newPage({viewport:{width:1440,height:960},reducedMotion:"reduce"});
    const errors=[];
    page.on("pageerror",e=>errors.push(e.message));
    await page.route("**/*",route=>{errors.push("unexpected request");return route.abort();});
    await page.setContent(read("tools/workspace-fixture.html"));
    const shot=name=>page.screenshot({path:out+"/"+name+".png",animations:"disabled"});
    const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
    const style=(selector,p="backgroundImage")=>page.locator(selector).first().evaluate((el,key)=>getComputedStyle(el)[key],p);
    const config={mode:"shared",chat:{enabled:true,hash:"desk",strength:64,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
      sidebar:{enabled:false},reading:70,readWidth:48,edge:115,frost:90,
      crown:{design:"aurora",hue:"violet",level:62},
      workspace:{mode:"full",messages:true,composer:true,sidebar:true}};
    const set=async cfg=>{
        if(!await page.evaluate(()=>!!globalThis.__codexDragonWallpaper)){
            await page.evaluate("("+source+")("+JSON.stringify(cfg)+")");
        } else await page.evaluate(v=>globalThis.__codexDragonWallpaper.set(v),cfg);
        await frames();
    };
    const geometry=()=>page.evaluate(()=>Array.from(document.querySelectorAll("nav button,nav .row, .bubble,h2,p,pre,blockquote,footer button, .ProseMirror"),el=>{
        const {x,y,width,height}=el.getBoundingClientRect();
        return [x,y,width,height];
    }));
    const measure=await geometry();
    const bubble=".bubble",selected="[aria-current=page]",composer="[data-composer-surface-variant]";
    const elements=[bubble,selected,composer,".markdown h2","[data-markdown-copy=inline-code]","blockquote"];
    const readUI=()=>Promise.all(elements.map(s=>style(s,s.includes("inline-code")?"boxShadow":"backgroundImage")));
    const base=await readUI();
    const code=await style("pre code span","color");
    // Render the same conversation using the actual bundled CSS. Finish on
    // the baseline image so the remaining checks exercise the image cache.
    const scenes=[
        {key:"white",light:true,hue:"glacier",design:"line",strength:72},
        {key:"codex",light:false,hue:"glacier",design:"lunar",strength:72},
        {key:"pair",light:false,hue:"rose",strength:68},
        {key:"manga",light:true,hue:"rose",design:"line",strength:60},
        {key:"pencil",light:true,hue:"dawn",design:"aurora",strength:72},
        {key:"pixel",light:false,hue:"violet",design:"line",strength:72},
        {key:"tide",light:false,hue:"glacier",design:"lunar",strength:68},
        {key:"desk",light:true}
    ];
    await page.setViewportSize({width:1800,height:960});
    const layout=await geometry(),transcript=await page.locator(".turn").textContent();
    for(const {key,light,hue=config.crown.hue,design=config.crown.design,strength=config.chat.strength} of scenes){
        assert(fs.existsSync(artwork(key)),"Missing wallpaper: "+artwork(key));
        await page.evaluate(day=>document.body.classList.toggle("light",day),light);
        const image=poster(key);
        await set({...config,workspace:{...config.workspace,framing:true},chat:{...config.chat,hash:key,strength},
            crown:{...config.crown,hue,design},images:{chat:image}});
        assert.equal(await page.locator("[data-dragon-tone="+hue+"]").count(),3,key+" scopes");
        assert.equal(await page.locator("[data-dragon-day]").count(),light?3:0,key+" palette");
        const art=await page.locator("#dragon-chat-wallpaper > div:first-child").evaluate(async el=>{
            const img=new Image();
            img.src=el.style.backgroundImage.slice(5,-2); // Strip url("...").
            await img.decode();
            return [img.src.length,Number(el.style.opacity)];
        });
        assert.deepEqual(art,[image.length,strength/100],key+" wallpaper and strength");
        assert.deepEqual(await geometry(),layout,key+" native layout");
        assert.equal(await page.locator(".turn").textContent(),transcript,key+" transcript");
        assert.match(await style("#dragon-chat-wallpaper > div:first-child","maskComposite"),/^intersect(, intersect)?$/,key+" automatic framing");
        assert.match(await style("#dragon-chat-wallpaper"),/svg\+xml/,key+" chart");
        await shot(key);
        console.log("PASS full workspace",key);
    }
    await page.setViewportSize({width:1030,height:870});await frames();
    assert.doesNotMatch(await style("#dragon-chat-wallpaper > div:first-child","maskComposite"),/intersect/,"narrow window restores panorama");
    assert.equal(await style("#dragon-chat-wallpaper"),"none");
    await page.setViewportSize({width:1800,height:960});await frames();
    assert.match(await style("#dragon-chat-wallpaper"),/svg\+xml/,"wide again");
    await set(config);
    assert.doesNotMatch(await style("#dragon-chat-wallpaper > div:first-child","maskComposite"),/intersect/,"restore panoramic image");
    assert.equal(await style("#dragon-chat-wallpaper"),"none");
    await page.setViewportSize({width:1440,height:960});
    await page.evaluate(()=>document.body.classList.remove("light"));
    await frames();
    await shot("dark");
    const decorated=await readUI();
    for(const [i,s] of elements.entries())assert.notEqual(base[i],decorated[i],"unchanged "+s);
    assert.deepEqual(await geometry(),measure,"native controls moved");
    assert.equal(await style("pre code span","color"),code);
    assert.equal(await page.locator("[data-dragon-composer] .thread-scroll-container").count(),0,"composer palette covers transcript");
    const border=await style(composer,"boxShadow");
    await page.locator("[contenteditable=true]").click();
    await page.keyboard.insertText("把乱序返回和清空搜索框的情况也写进测试。");
    assert.notEqual(await style(composer,"boxShadow"),border);
    await shot("focus");
    await page.keyboard.press("Shift+Enter");await page.keyboard.insertText("第二行，继续编辑。");
    await page.locator("button[aria-label=发送]").click();
    await page.locator("button[aria-label=添加]").click();
    await page.locator("button[aria-label=复制回答]").click();
    await page.locator("[data-interactive-row-link]").click();
    assert.match(await page.locator("[contenteditable=true]").innerText(),/第二行/);
    await page.locator("[contenteditable=true]").fill("");
    await page.locator("[contenteditable=true]").evaluate(n=>n.replaceChildren());
    await page.locator("body").click({position:{x:10,y:16}});
    const tune=async(hue,mode="full",parts={})=>set({...config,crown:{...config.crown,hue},workspace:{...config.workspace,mode,...parts}});
    await tune("glacier");await shot("glacier");
    await page.evaluate(()=>document.body.classList.add("light"));
    await frames();
    await shot("light");
    assert.equal(await page.locator("[data-dragon-day]").count(),3);
    await tune("rose");await shot("rose");
    await tune("violet","quiet");await shot("quiet");
    await page.setViewportSize({width:640,height:840});await frames();
    await shot("compact");
    await page.setViewportSize({width:1440,height:960});
    await page.evaluate(()=>document.body.classList.remove("light"));
    await frames();
    for(const [i,part] of ["messages","sidebar","composer"].entries()){
        await tune(config.crown.hue,"full",{[part]:false});
        const ui=await readUI();
        for(let j=0;j<3;j++)assert.equal(ui[j],i===j?base[j]:decorated[j],"isolation "+part);
    }
    await tune(config.crown.hue,"off");assert.deepEqual(await readUI(),base);
    assert.equal(await page.locator("[data-dragon-tone]").count(),0);
    await shot("original");
    await tune(config.crown.hue);
    await page.emulateMedia({forcedColors:"active"});await frames();
    assert.equal(await page.locator("[data-dragon-tone]").count(),0);
    await page.emulateMedia({forcedColors:"none"});await frames();
    assert.deepEqual(await readUI(),decorated);
    console.log("PASS 3 surfaces, focus and multiline edit, hit tests, layout, theme sync, isolated switches and forced colors");
    await page.evaluate(()=>{
        const captures=document.createElement("div");
        captures.id="protected";
        for(const attr of ["role=dialog","role=menu","class=monaco-editor","class=xterm","data-diff","data-diff-view","data-terminal","data-app-shell-trailing-sidebar","data-mcp-app-scroll-host"]){
            const block=document.createElement("div"), [k,v]=attr.split("=");
            block.setAttribute(k,v||"");
            block.innerHTML='<div data-user-message-bubble="true">sample</div><div data-markdown-text-style="assistant-message"><h2>Heading</h2></div>';
            captures.append(block);
        }
        document.querySelector(".turn").append(captures);
    });
    await frames();
    const untouched=await page.locator("#protected :is(h2,[data-user-message-bubble])").evaluateAll(nodes=>nodes.every(el=>getComputedStyle(el).backgroundImage==="none"));
    assert(untouched,"Protected region restyled");
    await page.evaluate(()=>{
        const thread=document.querySelector(".thread-scroll-container");
        const part=document.querySelector(".markdown");
        const group=document.createDocumentFragment();
        for(let i=0;i<400;i++){
            const turn=part.cloneNode(true);turn.textContent="正文段落 "+i;group.append(turn);
        }
        thread.append(group);
        thread.scrollTop=1530;
        const end=thread.lastElementChild;
        for(let i=0;i<500;i++)end.append(document.createTextNode("x"));
    });
    await frames();
    assert.equal(await page.locator(".thread-scroll-container").evaluate(el=>el.scrollTop),1530);
    assert.equal(await page.locator("[data-dragon-tone]").count(),3);

    // Reuse the active shell. Attribute-only changes need to work even when
    // the app does not rerender a child or change the window dimensions.
    const mutate=async fn=>{await page.evaluate(fn);await frames();};
    await mutate(()=>{
        document.querySelectorAll("[data-dragon-tone]").forEach(el=>el.removeAttribute("data-dragon-tone"));
        globalThis.__codexDragonWallpaper.layout();
    });
    assert.equal(await page.locator("[data-dragon-tone]").count(),3,"lost palette markers");
    await mutate(()=>document.querySelector(".ProseMirror").contentEditable="false");
    assert.equal(await style(composer),base[2],"read-only composer");
    await mutate(()=>document.querySelector(".ProseMirror").contentEditable="true");
    assert.equal(await style(composer),decorated[2],"restored composer");
    await mutate(()=>document.querySelector("aside").style.setProperty("--color-surface","#fafaff"));
    assert.equal(await page.locator("aside[data-dragon-day]").count(),1,"local dock theme");
    await mutate(()=>{
        const dock=document.querySelector("aside"),wrapper=document.createElement("div");
        dock.style.removeProperty("--color-surface");
        wrapper.style.display="contents";
        dock.before(wrapper);wrapper.append(dock);
    });
    assert.equal(await page.locator("aside[data-dragon-day]").count(),0,"dock inherited theme");
    await mutate(()=>document.querySelector("aside").parentElement.style.setProperty("--color-surface","#fafaff"));
    assert.equal(await page.locator("aside[data-dragon-day]").count(),1,"ancestor-only theme change");
    await mutate(()=>{const dock=document.querySelector("aside");dock.parentElement.replaceWith(dock);});
    await mutate(()=>document.querySelector("main").style.setProperty("--color-surface","#fafaff"));
    assert.equal(await page.locator("main[data-dragon-day],main [data-dragon-day]").count(),2,"local surface color");
    assert.equal(await page.locator("aside[data-dragon-day]").count(),0);
    await mutate(()=>{
        document.querySelector("main").style.removeProperty("--color-surface");
        document.querySelector("form").style.maxWidth="none";
        document.querySelector("[data-composer-surface-variant]").style.height="55vh";
        document.querySelector("[data-composer-body]").classList.add("composer-surface-chrome");
    });
    assert.equal(await style(composer),decorated[2],"expanded nested composer was cleared");
    await mutate(()=>document.body.append(document.querySelector("main").cloneNode(true)));
    assert.equal(await page.locator("[data-dragon-tone],[data-dragon-wallpaper-owner]").count(),0,"stale cloned workspace");
    await mutate(()=>document.querySelectorAll("main")[1].remove());
    assert.equal(await page.locator("[data-dragon-tone]").count(),3,"split view recovery");
    await set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
    assert.equal(await page.locator("[data-dragon-tone],.dragon-wallpaper-layer").count(),0);
    assert.deepEqual(await readUI(),base);

    await mutate(()=>{
        document.body.classList.add("light");
        const panel=document.querySelector("aside");
        panel.classList.remove("app-shell-left-panel");
        panel.setAttribute("data-app-shell-floating-left-panel","");
        panel.style.cssText="position:absolute;inset:0 auto 0 0";
    });
    await set({...config,mode:"orbit",chat:{enabled:false},sidebar:{enabled:true,strength:42}});
    assert.equal(await page.locator("aside[data-dragon-navigation][data-dragon-day]").count(),1,"floating-only light theme");
    await mutate(()=>document.querySelector("aside").style.setProperty("--color-surface","#151522"));
    assert.equal(await page.locator("aside[data-dragon-day]").count(),0,"local floating theme");
    await set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
    assert.equal(await page.locator("[data-dragon-tone],[data-dragon-floating-sidebar]").count(),0);
    console.log("PASS palette recovery, editor hydration, local theme, expanded composer, cloned panes and floating-only sidebar");

    // Keep the shell and CSS intact, hiding the transcript ink only while
    // sampling the actual composited wallpaper behind it.
    await mutate(()=>{
        document.querySelector("aside").remove();
        document.querySelector(".thread-scroll-container").style.opacity="0";
    });
    const sample=async()=>{
        const strip=await page.screenshot({clip:{x:0,y:310,width:page.viewportSize().width,height:1}});
        return page.evaluate(async png=>{
            const img=new Image();img.src=png;await img.decode();
            const ctx=document.createElement("canvas").getContext("2d",{willReadFrequently:true});
            const pixel=()=>Array.from(ctx.getImageData(0,0,1,1).data).slice(0,3);
            const bg=x=>{ctx.drawImage(img,-x,0);return pixel();};
            const lum=rgb=>rgb.reduce((l,v,i)=>{
                const c=v/255;
                return l+[.2126,.7152,.0722][i]*(c<=.04045?c/12.92:((c+.055)/1.055)**2.4);
            },.05);
            const contrast=selector=>{
                ctx.fillStyle=getComputedStyle(document.querySelector(selector)).color;
                ctx.fillRect(0,0,1,1);
                const fg=lum(pixel());
                return Math.min(...[14,img.width/2,img.width-15].map(x=>{const ratio=lum(bg(x))/fg;return Math.max(ratio,1/ratio);}));
            };
            return {body:contrast(".markdown p"),link:contrast(".markdown a"),edge:bg(img.width-1)[0],
                center:bg(img.width/2)[0],side:bg(Math.round(img.width*.82))[0]};
        },"data:image/png;base64,"+strip.toString("base64"));
    };
    await page.setViewportSize({width:640,height:840});
    for(const day of [false,true]){
        const solid=await page.evaluate(day=>{
            document.body.classList.toggle("light",day);
            const canvas=document.createElement("canvas");canvas.width=canvas.height=8;
            const ctx=canvas.getContext("2d");
            ctx.fillStyle=day?"#000":"#fff";ctx.fillRect(0,0,8,8);
            return canvas.toDataURL();
        },day);
        const profile={...config,mode:"off",reading:71,readWidth:51,crown:{...config.crown,hue:"glacier"},
            chat:{...config.chat,hash:"solid"+day,strength:78},images:{chat:solid}};
        await set(profile);
        const narrow=await sample();
        assert(narrow.body>=4.5&&narrow.link>=4.5,"compact contrast "+JSON.stringify(narrow));
        console.log("PASS compact contrast, "+(day?"light":"dark"),narrow.body.toFixed(2),narrow.link.toFixed(2));
        if(!day)continue;
        await set({...profile,reading:0});
        const off=await sample();
        assert(Math.abs(off.center-off.edge)<=2&&off.edge+70<narrow.edge,"protection off");
        await page.setViewportSize({width:1440,height:840});
        await set({...profile,readWidth:30});const slim=await sample();
        await set({...profile,readWidth:90});const wide=await sample();
        assert(Math.abs(slim.edge-off.edge)<=2&&Math.abs(wide.edge-off.edge)<=2,"wide artwork edges");
        assert(Math.abs(wide.center-narrow.center)<=2&&wide.side>slim.side+15,"desktop width slider");
    }
    await set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
    assert.deepEqual(errors,[]);
    console.log("PASS protected regions, 400-turn scroll, streaming, zero text changes and complete cleanup");
  }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
