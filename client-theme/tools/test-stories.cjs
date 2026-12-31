// node tools/test-stories.cjs <chrome> [--bundle] [--soak]
// Only the synthetic fixture and local release artwork are read. The same
// renderer as the app is used, including the live preset arrays for 4.0.
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=name=>path.resolve(__dirname,"..",name);
const read=name=>fs.readFileSync(file(name),"utf8");
const renderer=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const soaking=process.argv.includes("--soak");
const out=file("bin/stories42");
const temp=path.join(out,soaking?"profile-soak":"profile-render");
fs.mkdirSync(temp,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=temp;
const gallery=read("source/StudioGallery.cs");
const stories=read("source/StudioGalleryStories.cs");
const presets=read("source/DragonStudio.cs");
const list=(source,name)=>JSON.parse("["+source.match(new RegExp("\\b"+name+"\\s*=\\s*\\{([^}]+)\\}"))[1]
    .replace(/(^|,)\s*\.(\d)/g,"$10.$2")+"]");
const start=Number(gallery.match(/\bStoriesStart\s*=\s*(\d+)/)[1]);
const character=Number(gallery.match(/\bCharacterStart\s*=\s*(\d+)/)[1]);
const allStories=list(gallery,"galleryKeys").slice(start);
// Keep the 4.0 portrait-specific checks intact. Later presets use
// independent cropping and overrides, tested with their exported payloads
// in test-all-appearances.cjs instead of a reconstructed configuration.
const keys=allStories.slice(0,10);
assert.deepEqual(keys,["pudding","whale","friday","bug","soda","cat","office","enter","quest","roof"]);
assert.deepEqual(allStories.slice(10),[
    "bell","sumi","pop","wick","relay","seal","echo","volt",
    "prism","folio","orrery","rosette","arcade","karst","loom","orbit"
]);
const editionFocalX=list(stories,"EditionFocalX");
assert.equal(editionFocalX.length,allStories.length-10);
assert(editionFocalX.every(x=>Number.isInteger(x) && x>=0 && x<=100));
const y=list(gallery,"focalY").slice(start-character);
const pixels=new Set([...presets.match(/\bo\.PixelTrim=([^;]+)/)[1].matchAll(/"(\w+)"/g)].map(m=>m[1]));
const values=["Motifs","Hues","Crowns","Strength","Reading","Light","Scales"].map(k=>list(stories,"Story"+k));
for(const array of [...values,y,...["Styles","Tops","Heights"].map(k=>list(stories,"Story"+k))]){
    assert.equal(array.length,allStories.length,"story metadata out of sync");
}
function configuration(i,overrides={}){
    const key=keys[i], [motif,hue,design,strength,reading,level,portraitScale]=values.map(a=>a[i]);
    return {
        mode:"shared",chat:{enabled:true,hash:key,strength,zoom:100,x:82,y:Math.round(y[i]*100),blur:0,fit:"cover",fadeMode:"native"},
        sidebar:{enabled:false},reading,readWidth:48,edge:115,frost:94,crown:{design,hue,level},
        workspace:{mode:"full",framing:true,messages:true,composer:true,sidebar:true,energyMetrics:true,
            pixel:pixels.has(key),motif,portraitScale,...overrides}
    };
}
const image=key=>"data:image/png;base64,"+fs.readFileSync(file("assets/astra-"+key+".png")).toString("base64");
const wide={width:1800,height:960}, narrow={width:748,height:760};
const frames=page=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
async function apply(page,i,options={},picture=true){
    const cfg=configuration(i,options);
    if(picture)cfg.images={chat:image(keys[i])};
    const result=await page.evaluate(c=>globalThis.mountStory(c),cfg);
    assert(result.applied && (result.sidebar || page.viewportSize().width<802));
    await frames(page);
    return cfg;
}
async function soak(page){
    await page.evaluate(()=>{
        const thread=document.querySelector(".thread-scroll-container");
        const first=thread.firstElementChild;
        for(let i=1;i<128;i++){
            const copy=first.cloneNode(true);
            copy.dataset.turnKey=String(i+1);
            thread.append(copy);
        }
        thread.scrollTop=thread.scrollHeight;
        document.querySelector(".ProseMirror").focus();
        document.querySelector('[aria-label="发送"]').setAttribute("aria-label","停止生成");
    });
    await apply(page,3);
    await frames(page);
    const result=await page.evaluate(async()=>{
        const root=document.querySelector(".thread-scroll-container");
        const end=root.lastElementChild.querySelector(".markdown");
        const editor=document.querySelector(".ProseMirror");
        const ctl=globalThis.__codexDragonWallpaper;
        const before=ctl.layout();
        const block=document.createElement("p");
        const input=document.createTextNode("");
        editor.append(input);
        let bursts=0, samples=0, worstPause=0;
        const start=performance.now();
        let now=start;
        while(now-start<120000){
            const row=document.createElement("span");
            row.className="token";
            row.append("const answer = 42;");
            block.append(row);
            if(!block.isConnected)end.append(block);
            if(block.childElementCount>32)block.firstElementChild.remove();
            input.data="本地压力测试 "+bursts;
            editor.dispatchEvent(new InputEvent("input",{bubbles:true,inputType:"insertText"}));
            if(++bursts%16===0){
                if(document.querySelector("#dragon-task-monitor,.dragon-activity-pin") ||
                    document.activeElement!==editor || !ctl.layout().ChatPainted)throw Error("lost input, unexpected task UI or missing decoration");
                samples++;
            }
            await new Promise(r=>setTimeout(r,50));
            const previous=now;
            now=performance.now();
            worstPause=Math.max(worstPause,now-previous);
        }
        const after=ctl.layout();
        const counts={turns:root.children.length,loops:bursts,checks:samples,
            durationSeconds:+((now-start)/1000).toFixed(2),maxIntervalMs:Math.round(worstPause),
            rendererSyncs:after.PaintCount-before.PaintCount,monitors:document.querySelectorAll("#dragon-task-monitor").length,
            layers:document.querySelectorAll("[data-dragon-wallpaper-owner]").length};
        return counts;
    });
    console.log(JSON.stringify(result));
    assert.equal(result.turns,128);
    assert(result.durationSeconds>=120 && result.loops>=200);
    assert.equal(result.rendererSyncs,0,"stream triggered extra rerender");
    assert.equal(result.monitors,0);
    assert.equal(result.layers,2);
    fs.writeFileSync(path.join(out,"soak.json"),JSON.stringify(result,null,2));
    console.log("PASS 120s concurrent synthetic input, streamed tokens and no task UI on 128 turns");
}

async function scenes(page){
    const metrics=[];
    const shot=name=>page.screenshot({path:path.join(out,name+".png"),animations:"disabled"});
    const measure=()=>page.evaluate(()=>Array.from(document.querySelectorAll(
        "form,button,.ProseMirror,.turn,.bubble,.markdown h2,.markdown p,.markdown pre,nav a,header,.context"),node=>{
        const {x,y,width,height}=node.getBoundingClientRect();
        return [x,y,width,height];
    }));
    // Sample the actual post-composition surface beneath text ranges. Do not
    // include glyph pixels in the luminance measurement, including on the rail.
    async function contrast(){
        const style=await page.addStyleTag({content:".turn,.turn *,nav,nav *{-webkit-text-fill-color:transparent!important;text-shadow:none!important}"});
        const capture=await page.screenshot({animations:"disabled"});
        await style.evaluate(el=>el.remove());
        return page.evaluate(async data=>{
            const img=new Image();
            img.src=data;
            await img.decode();
            const canvas=document.createElement("canvas");
            canvas.width=img.width;canvas.height=img.height;
            const ctx=canvas.getContext("2d",{willReadFrequently:true});
            ctx.drawImage(img,0,0);
            function Y(x,y) {
                const [r,g,b]=ctx.getImageData(Math.floor(x),Math.floor(y),1,1).data;
                return [r,g,b].reduce((sum,byte,i)=>{
                    const c=byte/255;
                    return sum+[.2126,.7152,.0722][i]*(c<=.04045?c/12.92:((c+.055)/1.055)**2.4);
                },.05);
            }
            const samples={};
            const clip=document.querySelector("[data-thread-scroll-footer]").getBoundingClientRect().top;
            const selectors=[".bubble",".markdown h2",".markdown li",".markdown p",".markdown a","blockquote",
                "pre code","pre code span","[data-code-block] .min-w-0","[data-code-block] button",
                "[data-markdown-copy=inline-code]","nav a","nav small"];
            for(const selector of selectors){
                const el=document.querySelector(selector);
                const range=document.createRange();
                const text=document.createTreeWalker(el,NodeFilter.SHOW_TEXT);
                let min=Infinity;
                // A button range also wraps the native copy icon. Its SVG
                // strokes are foreground pixels, not the surface under text.
                for(let node=text.nextNode();node;node=text.nextNode()){
                    if(!node.data.trim() || node.parentElement.closest("svg"))continue;
                    range.selectNodeContents(node);
                    ctx.fillStyle=getComputedStyle(node.parentElement).color;
                    ctx.fillRect(0,0,1,1);
                    const fg=Y(0,0);
                    for(const rect of range.getClientRects()) {
                        const y=rect.y+rect.height*.5;
                        if(rect.width<=2 || y<10 || y>=clip)continue;
                        for(const f of [.05,.25,.5,.75,.95]){
                            const x=rect.x+rect.width*f;
                            if(x<0 || x>=innerWidth)continue;
                            const ratio=fg/Y(x,y);
                            min=Math.min(min,Math.max(ratio,1/ratio));
                        }
                    }
                }
                if(Number.isFinite(min))samples[selector]=+min.toFixed(2);
            }
            return samples;
        },"data:image/png;base64,"+capture.toString("base64"));
    }
    const geometry=await measure();
    const naturalTime=await page.locator("nav small").first().evaluate(n=>getComputedStyle(n).color);
    // The pixel border and ordinary mask must opt out of the same native
    // states. Same width and no occupied pointer target in either variant.
    await apply(page,3);
    const inspectTrace=()=>page.evaluate(()=>{
        const shell=document.querySelector("[data-composer-surface-variant]");
        const body=shell.querySelector("[data-composer-body]");
        const trace=()=>{
            const style=getComputedStyle(shell,"::before");
            return {mask:style.maskImage,pixel:style.backgroundImage.includes("conic-gradient("),
                present:style.content!=="none",transparent:style.pointerEvents==="none"};
        };
        const initial=trace();
        for(const node of [shell,body])for(const [name,value] of [
            ["data-visible-attachments",""],["data-dictation-view","waveform"],["aria-invalid","true"]
        ]){
            node.setAttribute(name,value);
            const suppressed=trace();
            node.removeAttribute(name);
            if(suppressed.present || suppressed.pixel)throw Error("trace overlaps "+name);
        }
        for(const [name,value] of [["data-composer-drag-active",""],["aria-disabled","true"],["data-composer-appearance","discussion"]]){
            shell.setAttribute(name,value);
            const suppressed=trace();
            shell.removeAttribute(name);
            if(suppressed.present || suppressed.pixel)throw Error("trace overlaps "+name);
        }
        return initial;
    });
    assert.deepEqual(await inspectTrace(),{mask:"none",pixel:true,present:true,transparent:true});
    await apply(page,3,{pixel:false},false);
    const regular=await inspectTrace();
    assert(!regular.pixel && regular.mask!=="none" && regular.present && regular.transparent);
    const legacy=configuration(3);
    legacy.workspace={mode:"full",messages:true,composer:true,sidebar:true};
    await page.evaluate(c=>globalThis.mountStory(c),legacy);
    await frames(page);
    assert.equal(await page.locator("[data-dragon-motif],[data-dragon-companion]").count(),0);
    assert.notEqual(await page.locator("nav small").first().evaluate(n=>getComputedStyle(n).color),naturalTime);
    await apply(page,3,{mode:"off"},false);
    assert.equal(await page.locator("nav small").first().evaluate(n=>getComputedStyle(n).color),naturalTime);
    assert.deepEqual(await measure(),geometry);
    console.log("PASS legacy/disabled timestamp, pixel and vector composer borders, attachment, dictation, disabled and validation exclusions");
    await page.setViewportSize(narrow);
    await frames(page);
    const small=await measure();
    await page.setViewportSize(wide);
    await frames(page);
    for(const [i,key] of keys.entries()){
        for(const day of [false,true]){
            const name=key+(day?"-light":"-dark");
            await page.evaluate(day=>document.body.classList.toggle("light",day),day);
            const cfg=await apply(page,i,{},!day);
            const info=await page.evaluate(()=>{
                const el=s=>document.querySelector(s);
                const thread=el(".turn").getBoundingClientRect();
                const art=getComputedStyle(el("#dragon-chat-wallpaper > div:first-child"));
                const frame=el("#dragon-chat-wallpaper").getBoundingClientRect();
                const width=parseFloat(art.backgroundSize);
                const left=frame.left+parseFloat(art.backgroundPositionX);
                return {
                    clean:!el("#dragon-task-monitor,.dragon-activity-pin,[data-dragon-activity]"),
                    focusX:left+.8*width,threadRight:thread.right,
                    guarded:art.maskComposite.includes("intersect"),
                    motifs:[...document.querySelectorAll("[data-dragon-tone]")].map(n=>n.dataset.dragonMotif||"classic"),
                    hues:[...document.querySelectorAll("[data-dragon-tone]")].map(n=>n.dataset.dragonTone),
                    pixel:document.querySelectorAll("[data-dragon-pixel]").length,
                    daylight:document.querySelectorAll("[data-dragon-day]").length
                };
            });
            assert(info.clean && info.guarded && info.focusX>info.threadRight, name+" "+JSON.stringify(info));
            assert.deepEqual(info.motifs,Array(3).fill(cfg.workspace.motif));
            assert.deepEqual(info.hues,Array(3).fill(cfg.crown.hue));
            assert.equal(info.pixel,cfg.workspace.pixel?3:0);
            assert.equal(info.daylight,day?3:0);
            assert.deepEqual(await measure(),geometry,name+" geometry");
            await shot(name);
            const ratios=await contrast();
            assert(Object.keys(ratios).length>=10,name+" incomplete samples");
            await page.setViewportSize(narrow);
            await frames(page);
            assert.deepEqual(await measure(),small,name+" narrow geometry");
            assert(await page.evaluate(()=>{
                return !document.querySelector("#dragon-task-monitor,.dragon-activity-pin") &&
                    getComputedStyle(document.querySelector("#dragon-chat-wallpaper")).backgroundImage==="none";
            }),name+" narrow occlusion");
            if(i===0)await shot(name+"-narrow");
            const smallRatios=await contrast();
            assert(Object.keys(smallRatios).length>=5,name+" incomplete narrow samples");
            const low=Math.min(...Object.values(ratios),...Object.values(smallRatios));
            metrics.push({name,low,ratios,smallRatios});
            await page.setViewportSize(wide);
            await frames(page);
            console.log(name,"geometry, no task overlay, hue + motif, minimum contrast",low);
        }
    }
    await page.emulateMedia({reducedMotion:"no-preference"});
    const last=keys.length-1;
    const custom={headerMotif:"voyage",navigationMotif:"soda",messageMotif:"radio",composerMotif:"leaf"};
    await apply(page,last,custom,false);
    const header=()=>page.evaluate(()=>document.querySelector("#dragon-chat-wallpaper canvas").toDataURL());
    const mark=await header();
    const motif=selector=>page.locator("[data-dragon-"+selector+"]").getAttribute("data-dragon-motif");
    assert.equal(await motif("navigation"),"soda");
    assert.equal(await motif("messages"),"radio");
    assert.equal(await motif("composer"),"leaf");
    assert.equal(await page.locator("#dragon-task-monitor,.dragon-activity-pin").count(),0);
    assert.deepEqual(await measure(),geometry);
    await shot("mix");
    await apply(page,last,{...custom,headerMotif:"luna"},false);
    assert.notEqual(await header(),mark,"header override not redrawn");
    await apply(page,last,{mode:"off"},false);
    assert.equal(await page.locator("[data-dragon-activity],[data-dragon-companion],[data-dragon-motif],.dragon-activity-pin").count(),0);
    assert.deepEqual(await measure(),geometry);
    fs.writeFileSync(path.join(out,"contrast.json"),JSON.stringify(metrics,null,2));
    const low=metrics.filter(row=>row.low<4.5);
    assert.equal(low.length,0,JSON.stringify(low.map(m=>[m.name,m.low])));
    console.log("PASS 10 illustrations x 2 modes x 2 viewport sizes, 4 independent overrides, clean/off, narrow fallback, message + code contrast",Math.min(...metrics.map(m=>m.low)));
}
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try {
        const page=await browser.newPage({offline:true,serviceWorkers:"block",viewport:wide,reducedMotion:soaking?"no-preference":"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",r=>{errors.push("unexpected request");return r.abort();});
        await page.setContent(read("tools/workspace-fixture.html"));
        await page.evaluate("globalThis.mountStory=("+renderer+");void 0");
        await page.evaluate(()=>document.fonts.ready);
        if(soaking)await soak(page);
        else await scenes(page);
        assert.deepEqual(errors,[]);
    }finally{await browser.close();}
})().catch(error=>{console.error(error.message.slice(0,800),error.stack?.split("\n").slice(-6).join("\n").slice(-750));process.exitCode=1;});
