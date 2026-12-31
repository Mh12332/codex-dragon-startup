// node tools/test-all-appearances.cjs <chrome.exe> [--bundle]
// catalog.json is exported by the local WPF preset harness. Use the actual
// release payloads and artwork, never the current user's conversations.
"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const root=name=>path.resolve(__dirname,"..",name);
const out=root("bin/appearances44");
const file=name=>path.join(out,name);
const renderer=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const catalog=JSON.parse(fs.readFileSync(file("catalog.json"),"utf8").replace(/^\uFEFF/,""));
const untouched=new Map();
assert(catalog.length===51 && new Set(catalog.map(t=>t.key)).size===catalog.length);
assert.equal(new Set(catalog.map(t=>t.group)).size,9);
const recent=new Set();
for(const [group,keys,portrait] of [
    ["龙语来信",["bell","sumi","pop","wick","relay","seal","echo","volt"],true],
    ["无界艺境",["prism","folio","orrery","rosette","arcade","karst","loom","orbit"],false]
]){
    const items=catalog.filter(t=>t.group===group);
    assert.deepEqual(items.map(t=>t.key),keys,group);
    for(const t of items){
        recent.add(t.key);
        assert.equal(t.asset,"astra-"+t.key+".png");
        assert.equal(t.payload.workspace.framing,portrait,t.key+" framing");
        assert(!t.payload.chat.duo && t.payload.chat.enabled && t.payload.chat.strength>0,t.key+" wallpaper");
    }
}
process.env.TEMP=process.env.TMP=process.env.TMPDIR=file("profile");
fs.mkdirSync(process.env.TEMP,{recursive:true});
const wide={width:1600,height:960},narrow={width:760,height:820};
const results=[];
function asset(entry){
    const name=entry.asset;
    assert(/^[a-z0-9_.-]+\.(png|jpg|mp4)$/i.test(name) && /^[a-z0-9_-]+$/i.test(entry.key));
    const data=fs.readFileSync(root("assets/"+name));
    const uri=(type,bytes)=>"data:"+type+";base64,"+bytes.toString("base64");
    if(!/\.mp4$/i.test(name))return uri(/\.png$/i.test(name)?"image/png":"image/jpeg",data);
    const i=data.indexOf("covr");
    assert(i>=4 && data.toString("ascii",i+8,i+12)==="data");
    const poster=data.subarray(i+20,i+4+data.readUInt32BE(i+4));
    assert(poster.readUInt16BE(0)===0xffd8 && poster.readUInt16BE(poster.length-2)===0xffd9);
    return {movie:uri("video/mp4",data),poster:uri("image/jpeg",poster)};
}
function tonesOf(t){
    const tones=t.payload.workspace.tones || (t.light && t.dark && {light:t.light,dark:t.dark});
    for(const mode of ["light","dark"]){
        for(const key of ["surface","ink","accent","skill","diffAdded","diffRemoved"])
            assert(/^#[0-9a-f]{6}$/i.test(tones?.[mode]?.[key]),[t.key,mode,key,"missing tone"].join(" "));
        if(t[mode])assert.deepEqual(tones[mode],t[mode]);
    }
    return tones;
}

// Hide glyph ink without removing the native layout, widgets or backgrounds.
// The original foreground is read through computed styles. A range on each
// text run keeps neighboring inline tokens and code colors independent.
async function sample(url){
    const image=new Image();image.src=url;await image.decode();
    const canvas=document.createElement("canvas");
    canvas.width=image.width;canvas.height=image.height;
    const ctx=canvas.getContext("2d",{willReadFrequently:true});
    ctx.drawImage(image,0,0);
    const pixels=ctx.getImageData(0,0,image.width,image.height).data;
    const lut=Array.from({length:256},(_,i)=>{
        const f=i/255;return f<=.04045?f/12.92:((f+.055)/1.055)**2.4;
    });
    const luma=(data,i=0)=>.05+.2126*lut[data[i]]+.7152*lut[data[i+1]]+.0722*lut[data[i+2]];
    function foreground(color){
        ctx.fillStyle=color;ctx.fillRect(0,0,1,1);
        return luma(ctx.getImageData(0,0,1,1).data);
    }
    const footer=document.querySelector("[data-thread-scroll-footer]").getBoundingClientRect().top;
    const result={};
    function probe(key,fg,box){
        if(box.width<2 || box.height<4)return;
        const y=Math.floor(box.y+box.height*.5);
        if(y<1 || y>=innerHeight)return;
        for(const offset of [.04,.22,.43,.6,.8,.97]){
            const x=Math.floor(box.x+box.width*offset);
            if(x<0||x>=innerWidth)continue;
            const ratio=fg/luma(pixels,4*(y*canvas.width+x));
            result[key]=Math.min(result[key]??Infinity,+Math.max(ratio,1/ratio).toFixed(2));
        }
    }
    const range=document.createRange();
    for(const selector of ["header strong","header button","nav button","nav .label","nav .row","nav small",
            ".bubble","h2","h3",".markdown p",".markdown a",".markdown li","blockquote",
            "[data-markdown-copy=inline-code]","[data-code-block] .min-w-0","pre code","pre code span",
            ".context","footer button"]){
        for(const el of document.querySelectorAll(selector)){
            const nodes=document.createTreeWalker(el,NodeFilter.SHOW_TEXT);
            for(let t=nodes.nextNode();t;t=nodes.nextNode()){
                const parent=t.parentElement;
                if(!t.data.trim() || parent.closest("svg"))continue;
                const fg=foreground(getComputedStyle(parent).color);
                range.selectNodeContents(t);
                for(const box of range.getClientRects()){
                    if(el.closest(".turn") && box.bottom>footer)continue;
                    probe(selector,fg,box);
                }
            }
        }
    }
    const editor=document.querySelector(".ProseMirror"),box=editor.getBoundingClientRect();
    const placeholder=getComputedStyle(editor,"::before");
    const area={x:box.x+6,y:box.y,width:Math.min(box.width-12,140),height:parseFloat(getComputedStyle(editor).lineHeight)};
    probe("placeholder",foreground(placeholder.color),area);
    probe("typed text",foreground(getComputedStyle(editor).color),area);
    for(const icon of document.querySelectorAll(".tools button > svg")){
        const rect=icon.getBoundingClientRect();
        if(rect.bottom<=footer)probe("response icons",foreground(getComputedStyle(icon).color),rect);
    }
    return result;
}

const frames=page=>page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve(true)))));
const png=bytes=>"data:image/png;base64,"+bytes.toString("base64");
async function probePage(page){
    const style=await page.addStyleTag({content:
        "body,body *,body *::before{-webkit-text-fill-color:transparent!important;text-shadow:none!important;caret-color:transparent!important}.tools svg{visibility:hidden}"});
    const blank=await page.screenshot({animations:"disabled"});
    await style.evaluate(el=>el.remove());
    return page.evaluate(sample,png(blank));
}
async function capture(page,label,entry,mode,slot){
    await frames(page);
    if(slot!=null){
        const shot=await page.screenshot({path:file(label+".png"),animations:"disabled"});
        await page.evaluate(async({slot,src,name,mode})=>{
            const image=new Image();image.src=src;await image.decode();
            const ctx=globalThis.board.getContext("2d");
            const x=slot%10*326,y=Math.floor(slot/10)*224;
            ctx.fillStyle=mode==="light"?"#f5f5fa":"#191829";
            ctx.fillRect(x,y,326,224);ctx.drawImage(image,x+3,y+3,320,192);
            ctx.font='13px "Microsoft YaHei UI",sans-serif';
            ctx.fillStyle=mode==="light"?"#312b46":"#efeaf5";
            ctx.fillText(name,x+12,y+214);ctx.fillText(mode==="light"?"浅色":"深色",x+279,y+214);
        },{slot,src:png(shot),name:entry.name,mode});
    }
    const ratios=await probePage(page);
    assert(ratios["placeholder"] && ratios["typed text"] && ratios[".context"] && ratios[".markdown p"],label+" incomplete sample");
    if(slot!=null)assert(ratios["pre code span"] && ratios["nav small"] && ratios["header strong"] && ratios["response icons"],label+" missing text");
    // A disabled sidebar is native. Preserve and report those samples too,
    // comparing them with this same fixture before the renderer was attached.
    const nativeSidebar=untouched.get(label);
    if(nativeSidebar){
        for(const [selector,ratio] of Object.entries(nativeSidebar)){
            assert.equal(ratios[selector],ratio,label+" changed a native-only sidebar");
            delete ratios[selector];
        }
    }
    results.push({label,minimum:Math.min(...Object.values(ratios)),ratios,nativeSidebar});
}
async function matrix(page){
    await page.setContent(fs.readFileSync(root("tools/workspace-fixture.html"),"utf8"));
    await page.evaluate("globalThis.renderDragon=("+renderer+")");
    await page.evaluate(count=>{
        globalThis.board=document.createElement("canvas");
        board.width=3260;board.height=Math.ceil(2*count/10)*224;
        const css=document.createElement("style");
        css.textContent=".dragon-wallpaper-layer>div{transition:none!important}";
        document.head.append(css);
    },catalog.length);
    const native=()=>page.evaluate(()=>{
        const el=s=>document.querySelector(s);
        const geometry=Array.from(document.querySelectorAll("header,nav button,.row,.bubble,h2,blockquote,pre,.ProseMirror,footer button"),n=>{
            const {x,y,width,height}=n.getBoundingClientRect();return [x,y,width,height];
        });
        return {geometry,token:getComputedStyle(el("pre code span")).color};
    });
    async function appearance(mode,tones){
        await page.evaluate(({mode,palette})=>{
            const body=document.body;
            body.classList.toggle("light",mode==="light");
            for(const [css,key] of [["--color-surface","surface"],["--color-text-foreground","ink"]]){
                if(palette)body.style.setProperty(css,palette[key]);
                else body.style.removeProperty(css);
            }
        },{mode,palette:tones?.[mode]});
        await frames(page);
    }
    const templates={},compact={};
    await page.setViewportSize(narrow);
    for(const mode of ["light","dark"]){await appearance(mode);compact[mode]=await native();}
    await page.setViewportSize(wide);
    for(const mode of ["light","dark"]){await appearance(mode);templates[mode]=await native();}
    for(const t of catalog.filter(t=>t.payload.mode==="off")){
        for(const mode of ["light","dark"]){
            await appearance(mode,tonesOf(t));
            const nativeRatios=Object.entries(await probePage(page)).filter(([key])=>key.startsWith("nav "));
            untouched.set(t.key+"-"+mode,Object.fromEntries(nativeRatios));
        }
    }
    async function mount(t,media,still=false){
        const tones=tonesOf(t),cfg=structuredClone(t.payload);
        if(tones)cfg.workspace.tones=tones;
        if(still){cfg.chat.still=true;cfg.workspace.economy=true;cfg.chat.hash+=":still";}
        cfg.images={chat:still?media.poster:media};
        const result=await page.evaluate(c=>globalThis.renderDragon(c),cfg);
        assert(result.applied,t.key+" not applied");
        if(media.movie && !still){
            await page.waitForFunction(()=>{const v=document.querySelector("video");return v && !v.paused && v.currentTime>0 && v.videoWidth>0;});
            await page.evaluate(()=>globalThis.liveMovie=document.querySelector("video"));
        }else assert.equal(await page.locator("video").count(),0);
    }
    async function inspect(t,mode){
        const palette=tonesOf(t)?.[mode];
        const state=await page.evaluate(()=>{
            const regions=Array.from(document.querySelectorAll("[data-dragon-tone]"),node=>({
                day:node.hasAttribute("data-dragon-day"),hue:node.dataset.dragonTone,
                accent:getComputedStyle(node).getPropertyValue("--dragon-accent").trim(),
                skill:getComputedStyle(node).getPropertyValue("--dragon-skill").trim()
            }));
            const crown=document.querySelector("#dragon-chat-wallpaper canvas");
            const token=getComputedStyle(document.querySelector("pre code span")).color;
            const v=document.querySelector("video");
            const gradient=getComputedStyle(document.querySelector("[data-thread-scroll-footer]")).backgroundImage;
            return {regions,header:crown?.stamp,gradient,token,same:!v || v===globalThis.liveMovie};
        });
        const name=t.key+"-"+mode;
        assert(state.same,name+" restarted movie on palette change");
        assert.equal(state.gradient.includes("148px"),!t.payload.workspace.framing && !t.payload.chat.duo,name+" panorama fade");
        assert.equal(state.token,templates[mode].token,name+" changed syntax");
        assert.equal(state.regions.length,t.payload.mode==="off"?2:3,name+" affected regions");
        for(const r of state.regions){
            assert.equal(r.day,mode==="light",name+" day");
            assert.equal(r.hue,t.payload.crown.hue,name+" custom hue");
            if(palette){
                assert.equal(r.accent.toLowerCase(),palette.accent.toLowerCase(),name+" accent");
                assert.equal(r.skill.toLowerCase(),palette.skill.toLowerCase(),name+" skill");
            }
        }
        assert(state.header,name+" missing crown");
        return state.header;
    }

    async function verifyFrame(t,framed){
        const state=await page.locator("#dragon-chat-wallpaper > div:first-child").evaluate(layer=>{
            const art=getComputedStyle(layer);
            return {painted:art.backgroundImage!=="none" && parseFloat(art.opacity)>0,
                portrait:art.maskComposite.includes("intersect")};
        });
        assert.deepEqual(state,{painted:true,portrait:framed},t.key+" framing at "+page.viewportSize().width);
    }
    let slot=0;
    for(const t of catalog){
        const media=asset(t),tones=tonesOf(t);
        await appearance("dark",tones);await mount(t,media);
        let previous;
        // No second render call when changing color modes. Every region and
        // active player must follow the host's real surface on this page.
        for(const mode of ["dark","light"]){
            await appearance(mode,tones);
            const label=t.key+"-"+mode;
            const stamp=await inspect(t,mode);
            assert.notEqual(stamp,previous,label+" stale header");previous=stamp;
            assert.deepEqual((await native()).geometry,templates[mode].geometry,label+" layout shift");
            if(recent.has(t.key))await verifyFrame(t,t.payload.workspace.framing);
            await capture(page,label,t,mode,slot++);
        }
        console.log(t.key,results.slice(-2).map(r=>r.minimum).join(" / "));
        if(recent.has(t.key)){
            // Resize the mounted renderer in place, including the transition
            // from portrait framing to the original image in a narrow chat.
            await page.setViewportSize(narrow);
            for(const mode of ["light","dark"]){
                await appearance(mode,tones);
                const label=t.key+"-"+mode+"-narrow";
                await verifyFrame(t,false);
                assert.deepEqual(await native(),compact[mode],label+" geometry or code tokens");
                await capture(page,label,t,mode);
                await page.screenshot({path:file(label+".png"),animations:"disabled"});
            }
            await page.setViewportSize(wide);await frames(page);
            await verifyFrame(t,t.payload.workspace.framing);
        }
        if(t.payload.mode==="off"){
            const reader=structuredClone(t);
            Object.assign(reader.payload.workspace,{boostMuted:true,longRead:true,codeGuard:true});
            await mount(reader,media);
            for(const mode of ["dark","light"]){
                await appearance(mode,tones);
                const ratios=await probePage(page);
                const rail=Math.min(...Object.entries(ratios).filter(([key])=>key.startsWith("nav ")).map(([,ratio])=>ratio));
                assert(Number.isFinite(rail) && rail>=4.5,t.key+" opt-in rail contrast "+rail);
                assert.deepEqual(await native(),templates[mode],t.key+" reading geometry or syntax changed");
                console.log("Opt-in reading",t.key,mode,"sidebar minimum",rail,"utility",ratios[".context"]);
            }
        }
        if(media.movie){
            await mount(t,media,true);
            for(const mode of ["light","dark"]){
                await appearance(mode,tones);
                await inspect(t,mode);await capture(page,t.key+"-still-"+mode,t,mode);
            }
        }
    }
    // Imports have no built-in palette. Stress both ends of the luminance
    // range, treating a solid background as an ordinary flat image.
    const source=catalog.find(t=>t.payload.mode==="shared" && !t.payload.workspace.framing && /\.png$/i.test(t.asset));
    const payload=structuredClone(source.payload);
    Object.assign(payload.chat,{blur:0,strength:78,fadeMode:"auto",x:50,y:50});
    payload.reading=78;
    payload.frost=94;
    payload.crown.hue="lagoon";
    Object.assign(payload.workspace,{motif:"paper",messageMotif:"ripple",navigationMotif:"leaf",composerMotif:"radio"});
    delete payload.workspace.tones;
    async function imported(fill,cfg=payload){
        const result=await page.evaluate(async({fill,cfg})=>{
            const canvas=document.createElement("canvas");
            canvas.width=384;canvas.height=216;
            const brush=canvas.getContext("2d"),gradient=brush.createLinearGradient(0,0,384,216);
            for(const [index,ink] of fill.entries())gradient.addColorStop(index/(fill.length-1||1),ink);
            brush.fillStyle=fill.length>1?gradient:fill[0];brush.fillRect(0,0,384,216);
            cfg.images={chat:canvas.toDataURL()};cfg.chat.hash=fill.join("-");
            return renderDragon(cfg);
        },{fill,cfg});
        assert(result.applied);
        await frames(page);
    }
    for(const [name,fill] of [["white",["#ffffff"]],["black",["#000000"]],["print",["#ffea00","#ff0058","#1e134d"]]]){
        await imported(fill);
        for(const [width,size] of [["wide",wide],["narrow",narrow]]){
            await page.setViewportSize(size);
            for(const mode of ["dark","light"]){
                await appearance(mode);
                const label="import-"+name+"-"+width+"-"+mode;
                const scopes=await page.evaluate(()=>Array.from(document.querySelectorAll("[data-dragon-tone]"),node=>
                    [node.dataset.dragonMotif,node.dataset.dragonTone,node.hasAttribute("data-dragon-day"),node.style.getPropertyValue("--dragon-accent")]));
                const parts=width==="wide"?["leaf","radio","ripple"]:["radio","ripple"];
                assert.deepEqual(scopes.sort(),parts.map(m=>[m,"lagoon",mode==="light",""]),label+" custom motifs");
                await capture(page,label,null,mode);
            }
        }
        await page.setViewportSize(wide);
    }

    const custom=structuredClone(payload);
    custom.workspace.tones=tonesOf(source);
    await appearance("light",custom.workspace.tones);
    const iris=()=>page.locator("[data-dragon-composer]").evaluate(n=>getComputedStyle(n).getPropertyValue("--dragon-iris"));
    const original=await iris();
    await imported(["#f4c6a5"],custom);
    assert.equal(await iris(),original,"palette overrode manual hue");
    const action=page.locator(".tools button").first();
    const idle=await action.evaluate(button=>{
        const svg=button.querySelector("svg");
        const original=svg.outerHTML;
        const natural=()=>getComputedStyle(svg).color===getComputedStyle(button).color;
        const states=[natural()];
        for(const attribute of ["disabled","aria-disabled","aria-pressed","aria-expanded","aria-selected","data-tone","aria-busy"]){
            button.setAttribute(attribute,"true");states.push(natural());button.removeAttribute(attribute);
        }
        svg.setAttribute("color","#098765");
        states.push(getComputedStyle(svg).color==="rgb(9, 135, 101)");
        svg.removeAttribute("color");states.push(svg.outerHTML===original);
        return states;
    });
    assert(!idle[0] && idle.slice(1).every(Boolean),"native icon states "+idle.join(","));
    const nativeAction=()=>action.evaluate(btn=>getComputedStyle(btn.querySelector("svg")).color===getComputedStyle(btn).color);
    await action.hover();assert(await nativeAction());
    await page.mouse.move(0,0);
    await action.focus();assert(await nativeAction());
    await action.blur();assert(!await nativeAction());
    await page.locator(".ProseMirror").fill("保留原生文字与语法颜色");
    assert.equal(await page.evaluate(()=>getComputedStyle(document.querySelector(".ProseMirror")).color===getComputedStyle(document.body).color),true);
    await page.locator(".ProseMirror").fill("");
    await page.emulateMedia({forcedColors:"active"});await frames(page);
    assert.equal(await page.locator("[data-dragon-tone],[style*='--dragon-accent'],.dragon-wallpaper-layer").count(),0);
    await page.emulateMedia({forcedColors:"none"});await frames(page);
    assert.equal(await page.locator("[data-dragon-tone]").count(),3);
    custom.workspace.tones={light:{accent:"red",skill:"inherit"}};
    await imported(["#f4c6a5"],custom);
    assert.equal(await page.locator("[style*='--dragon-accent'],[style*='--dragon-skill']").count(),0);
    custom.workspace.mode="off";
    await imported(["#f4c6a5"],custom);
    assert.equal(await page.locator("[data-dragon-tone],[data-dragon-motif],[data-dragon-day],[data-dragon-panorama]").count(),0);
    const sheet=await page.evaluate(()=>board.toDataURL("image/jpeg",.93).split(",")[1]);
    fs.writeFileSync(file("overview.jpg"),Buffer.from(sheet,"base64"));
    fs.writeFileSync(file("contrast.json"),JSON.stringify(results,null,2));
    const lows=results.flatMap(({label,ratios})=>Object.entries(ratios).filter(([,r])=>r<4.5).map(([s,r])=>[label,s,r]));
    for(const [name,samples] of untouched)console.log("Native-only sidebar",name,Math.min(...Object.values(samples)),"unchanged");
    console.log("Minimum decorated text",Math.min(...results.map(r=>r.minimum)),"low samples",lows.length,JSON.stringify(lows.slice(0,8)));
    assert.equal(lows.length,0,"insufficient contrast, see contrast.json");
}
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:wide,serviceWorkers:"block",reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message.slice(0,120)));
        page.on("console",m=>{if(m.type()==="error")errors.push(m.text().slice(0,160));});
        page.on("request",r=>{if(!r.url().startsWith("data:"))errors.push("External request "+r.url().slice(0,100));});
        await matrix(page);
        assert.deepEqual(errors,[]);
        console.log("PASS",catalog.length,"native presets × 2 modes, hot swap, geometry, syntax and movie identity,",results.length,"samples");
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,500),e.stack?.split("\n").slice(-4).join("\n").slice(-570));process.exitCode=1;});
