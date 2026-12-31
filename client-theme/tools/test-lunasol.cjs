// node tools/test-lunasol.cjs <chrome.exe> [--bundle]
// Real local poster and video, synthetic conversation. No live browser session.
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {chromium}=require("playwright");
const file=p=>path.resolve(__dirname,"..",p);
const render=require("./renderer-source.cjs")(process.argv.includes("--bundle"));
const directory=file("bin/lunasol43");
const profile=path.join(directory,"profile");
fs.mkdirSync(profile,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=profile;
const data=fs.readFileSync(file("assets/LunaSol.mp4"));
const pos=data.indexOf("covr");
assert(pos>=4 && data.toString("ascii",pos+8,pos+12)==="data");
const poster="data:image/jpeg;base64,"+data.subarray(pos+20,pos+4+data.readUInt32BE(pos+4)).toString("base64");
const movie="data:video/mp4;base64,"+data.toString("base64");
function settings(still=true,chat={},workspace={}){
    return {mode:"shared",
        chat:{enabled:true,hash:still?"still":"video",duo:true,still,strength:68,zoom:100,x:50,y:32,
            blur:0,fit:"cover",fadeMode:"auto",...chat},
        sidebar:{enabled:false},reading:79,readWidth:48,edge:115,frost:94,
        crown:{design:"syzygy",hue:"duet",level:58},
        workspace:{mode:"full",framing:false,focusFade:true,messages:true,composer:true,sidebar:true,
            energyMetrics:true,decorIntensity:86,motif:"duet",...workspace}};
}
const viewports={wide:[1800,960],laptop:[1366,768],narrow:[720,900],phone:[400,800],short:[1680,540]};
const frames=page=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
async function readContrast(page) {
    // Probe the actual surface with text ink temporarily suppressed. Keep
    // the article and sticky footer in place while capturing the PNG.
    const style=await page.addStyleTag({content:
        ".turn,.turn *,nav,nav *,header,.context,.context * {-webkit-text-fill-color:transparent!important;text-shadow:none!important}"});
    const bytes=await page.screenshot({animations:"disabled"});
    await style.evaluate(node=>node.remove());
    return page.evaluate(async data=>{
        const image=new Image();image.src=data;await image.decode();
        const canvas=document.createElement("canvas");
        canvas.width=image.width;canvas.height=image.height;
        const ctx=canvas.getContext("2d",{willReadFrequently:true});
        ctx.drawImage(image,0,0);
        const luma=(x,y)=>ctx.getImageData(x,y,1,1).data.slice(0,3).reduce((v,n,i)=>{
            const c=n/255;
            return v+[.2126,.7152,.0722][i]*(c<.04045?c/12.92:((c+.055)/1.055)**2.4);
        },.05);
        const clip=document.querySelector("[data-thread-scroll-footer]").getBoundingClientRect().top;
        const range=document.createRange(),ratios={};
        for(const selector of [".bubble","h2","h3",".markdown p",".markdown li","blockquote",
                ".markdown a","[data-markdown-copy=inline-code]","[data-code-block] .min-w-0",
                "pre code","header strong","nav a","nav small","nav .folder",".context"]){
            let minimum=Infinity;
            for(const el of document.querySelectorAll(selector)){
                const nodes=document.createTreeWalker(el,NodeFilter.SHOW_TEXT);
                for(let text=nodes.nextNode();text;text=nodes.nextNode()){
                    if(!text.data.trim() || text.parentElement.closest("svg"))continue;
                    ctx.fillStyle=getComputedStyle(text.parentElement).color;ctx.fillRect(0,0,1,1);
                    const foreground=luma(0,0);
                    range.selectNodeContents(text);
                    for(const box of range.getClientRects()) {
                        const y=box.y+box.height*.5;
                        if(box.width<2 || y<1 || y>=innerHeight || (y>=clip&&el.closest(".turn"))) continue;
                        for(const f of [.04,.22,.42,.61,.78,.96]){
                            const x=box.x+box.width*f;
                            if(x<1 || x>=innerWidth)continue;
                            const ratio=foreground/luma(x,y);
                            minimum=Math.min(minimum,Math.max(ratio,1/ratio));
                        }
                    }
                }
            }
            if(Number.isFinite(minimum))ratios[selector]=+minimum.toFixed(2);
        }
        return ratios;
    },"data:image/png;base64,"+bytes.toString("base64"));
}

async function scenes(page) {
    async function apply(cfg,media) {
        if(media)cfg.images={chat:media};
        await page.evaluate(c=>globalThis.mountDuet(c),cfg);
        await frames(page);
    }
    async function resize([width,height]){
        await page.setViewportSize({width,height});
        await frames(page);
    }
    const shot=name=>page.screenshot({path:path.join(directory,name+".png"),animations:"disabled"});
    const geometry=()=>page.evaluate(()=>Array.from(document.querySelectorAll(
        "header,nav button,nav .row,.bubble,h2,blockquote,.markdown li,pre,.ProseMirror,footer button"),node=>{
        const {x,y,width,height}=node.getBoundingClientRect();return [x,y,width,height];
    }));
    const before=await geometry();
    async function checkFrame(){
        const r=await page.evaluate(()=>{
            const frame=document.getElementById("dragon-chat-wallpaper");
            const art=getComputedStyle(frame.firstElementChild);
            const {width,height}=frame.getBoundingClientRect();
            const [w,h]=art.backgroundSize.split(" ").map(parseFloat);
            const x=parseFloat(art.backgroundPositionX), y=parseFloat(art.backgroundPositionY);
            return {width,height,x,y,w,h,mask:art.maskImage};
        });
        const {w,h,width,height,x,y}=r;
        assert(Math.abs(w/h-16/9)<.001);
        assert(w<=width*1.5+.1,"over-zoomed portrait");
        assert(x+w*.20>=width*.035-.1 && x+w*.80<=width*.965+.1,"face clipped horizontally");
        assert(y+h*.14>=height*.08-.1 && y+h*.70<=height*.94+.1,"face clipped vertically");
        if(y>.25 && y+h<height-.25)assert(r.mask.match(/linear-gradient/g)?.length>=2 && r.mask.includes("px"),"no vignette");
        return [width,height,x,y,w,h];
    }
    const reports={};
    await apply(settings(),poster);
    assert.deepEqual(await geometry(),before,"changed native geometry");
    assert.equal(await page.locator("video").count(),0);
    for (const day of [false,true]) {
        await page.evaluate(day=>document.body.classList.toggle("light",day),day);
        for(const [name,size] of Object.entries(viewports)){
            await resize(size);
            const key=name+(day?"-light":"-dark");
            const framing=await checkFrame();
            assert.equal(await page.locator("[data-dragon-motif=duet][data-dragon-tone=duet]").count(),size[0]>802?3:2);
            assert.equal(await page.locator("[data-dragon-day]").count(),day?(size[0]>802?3:2):0);
            assert.equal(await page.locator("#dragon-chat-wallpaper canvas").count(),1);
            await shot(key);
            const contrast=await readContrast(page);
            assert(contrast["h2"] && contrast[".bubble"] && contrast[".context"]);
            reports[key]={framing,contrast};
        }
    }
    fs.writeFileSync(path.join(directory,"checks.json"),JSON.stringify(reports,null,2));
    const lows=Object.entries(reports).flatMap(([key,item])=>Object.entries(item.contrast)
        .filter(([,ratio])=>ratio<4.5).map(([label,ratio])=>[key,label,ratio]));
    assert.deepEqual(lows,[]);
    console.log("PASS paired crop, 5 viewport sizes and 2 color modes; minimum sampled contrast",
        Math.min(...Object.values(reports).flatMap(item=>Object.values(item.contrast))));
    await page.evaluate(()=>document.body.classList.remove("light"));
    await resize(viewports.wide);
    for(const [x,y] of [[0,0],[100,100]]) {
        await apply(settings(true,{x,y,zoom:250}));
        await checkFrame();
    }
    await apply(settings());
    const wideFrame=await checkFrame();
    const header=()=>page.locator("#dragon-chat-wallpaper canvas").evaluate(c=>{
        // Subpixel edges differ between GPU and software rasterization. Read
        // the visible dual-tone seal, not the encoding of the entire PNG.
        const rgba=c.getContext("2d").getImageData(Math.round(c.width*.62)-18,c.height-31,36,26).data;
        let moon=0,sun=0;
        for(let i=0;i<rgba.length;i+=4){
            if(rgba[i+3]<90)continue;
            if(rgba[i+2]>rgba[i]+10)moon++;
            if(rgba[i]>rgba[i+2]+40)sun++;
        }
        return {stamp:c.stamp,moon,sun};
    });
    const seal=await header();
    assert(seal.moon>15 && seal.sun>15,"missing two-tone seal");
    await apply(settings(true,{},{
        headerMotif:"crystal",messageMotif:"radio",navigationMotif:"voyage",composerMotif:"soda"
    }));
    assert.notEqual((await header()).stamp,seal.stamp,"wrong header override");
    for(const [part,motif] of [["messages","radio"],["navigation","voyage"],["composer","soda"]]){
        assert.equal(await page.locator("[data-dragon-"+part+"][data-dragon-motif="+motif+"]").count(),1);
    }
    await apply(settings());
    const restored=await header();
    assert.equal(restored.stamp,seal.stamp,"header did not reset");
    assert(restored.moon>15 && restored.sun>15);

    // Focus stays in the editor; no layer overlaps the shell's hit targets.
    const editor=page.locator(".ProseMirror");
    await editor.fill("将日月主题收进画册");
    await page.waitForFunction(()=>Math.abs(Number(getComputedStyle(
        document.querySelector("#dragon-chat-wallpaper > div")).opacity)-.238)<.001);
    await shot("typing-dark");
    await page.locator("header strong").click();
    await page.waitForFunction(()=>Math.abs(Number(getComputedStyle(
        document.querySelector("#dragon-chat-wallpaper > div")).opacity)-.68)<.001);
    assert.equal(await editor.innerText(),"将日月主题收进画册");
    assert(await page.evaluate(()=>Array.from(document.querySelectorAll(".dragon-wallpaper-layer *"))
        .every(node=>getComputedStyle(node).pointerEvents==="none")));
    await editor.evaluate(node=>{node.textContent="";});
    const guard=await page.locator("[data-composer-surface-variant]").evaluate(shell=>{
        const shown=()=>getComputedStyle(shell,"::before").content!=="none";
        if(!shown())return false;
        for(const [name,value] of [["data-visible-attachments",""],["data-dictation-view","waveform"],
                ["aria-invalid","true"],["data-composer-drag-active",""]]){
            shell.setAttribute(name,value);const overlaps=shown();shell.removeAttribute(name);
            if(overlaps)return false;
        }
        return true;
    });
    assert(guard,"trace interferes with an attachment, recording or drag state");
    console.log("PASS 4 independent overrides, original geometry, focus, hit testing and composer guards");

    const video=page.locator("video");
    const strip=page.locator("#dragon-sidebar-wallpaper canvas");
    const playing=()=>page.waitForFunction(()=>document.querySelector("video")?.currentTime>.1 &&
        !document.querySelector("video").paused && document.querySelector("#dragon-sidebar-wallpaper canvas"));
    await apply(settings(false),{poster,movie});
    await playing();
    assert.equal(await video.count(),1);
    assert.deepEqual(await checkFrame(),wideFrame);
    assert(await video.evaluate(v=>v.loop && v.muted && v.videoWidth===1664 && v.videoHeight===936 &&
        Math.abs(v.duration-8)<.01 && v.getBoundingClientRect().width>0));
    assert(await strip.evaluate(c=>c.width<=310 && c.width>0 && c.height>0));
    await shot("movie-dark");
    // The shared video advances by frame callbacks. Neither the callback
    // nor a stream of ordinary token spans should reposition the artwork.
    const paints=await page.evaluate(async()=>{
        const frame=()=>new Promise(r=>requestAnimationFrame(r));
        const root=document.querySelector(".markdown"),v=document.querySelector("video");
        const paragraph=document.createElement("p");
        root.append(paragraph);
        await frame();await frame();
        const start=globalThis.__codexDragonWallpaper.layout().PaintCount;
        for(let count=0;count<48;count++){
            for(let i=0;i<20;i++){
                const token=document.createElement("span");
                token.className="token";token.textContent=" const value = 43;";
                paragraph.append(token);
            }
            while(paragraph.childElementCount>40)paragraph.firstElementChild.remove();
            await frame();
        }
        const end=globalThis.__codexDragonWallpaper.layout().PaintCount;
        paragraph.remove();
        return [end-start,v===document.querySelector("video") && !v.paused];
    });
    assert.deepEqual(paints,[0,true],"stream forced a layout pass or replaced the decoder");
    const rail=page.locator("aside");
    await rail.evaluate(el=>el.style.width="810px");
    await frames(page);
    await checkFrame();
    await page.waitForFunction(()=>{
        const c=document.querySelector("#dragon-sidebar-wallpaper canvas");
        if(!c || c.width<700)return false;
        const ctx=c.getContext("2d");
        return !ctx.getImageData(0,Math.floor(c.height/2),1,1).data[3] &&
            ctx.getImageData(c.width-3,Math.floor(c.height/2),1,1).data[3]>240;
    });
    await rail.evaluate(el=>el.style.removeProperty("width"));
    await frames(page);
    assert.deepEqual(await checkFrame(),wideFrame);
    for(const [at,day] of [[1,false],[4,true],[6.5,true]]) {
        await page.evaluate(([sec,light])=>new Promise(resolve=>{
            document.body.classList.toggle("light",light);
            const v=document.querySelector("video");
            v.addEventListener("seeked",()=>resolve(true),{once:true});
            v.currentTime=sec;
        }),[at,day]);
        await frames(page);
        const contrast=await readContrast(page);
        assert(Math.min(...Object.values(contrast))>=4.5,JSON.stringify({at,day,contrast}));
    }
    await shot("movie-light");
    await page.evaluate(()=>document.body.classList.remove("light"));
    console.log("PASS 960 streamed spans, 0 additional layout paints, clear strip after dock resize and contrast at 3 playback samples");
    const visibility=hidden=>page.evaluate(hide=>{
        if(hide)Object.defineProperty(document,"hidden",{configurable:true,value:true});
        else delete document.hidden;
        document.dispatchEvent(new Event("visibilitychange"));
    },hidden);
    await visibility(true);
    const stopped=await video.evaluate(v=>v.paused && v.currentTime);
    assert(stopped>0);
    await page.waitForTimeout(160);
    assert.equal(await video.evaluate(v=>v.currentTime),stopped);
    await visibility(false);
    await page.waitForFunction(at=>Math.abs(document.querySelector("video")?.currentTime-at)>.02,stopped);
    await resize(viewports.phone);
    await checkFrame();
    assert.equal(await strip.count(),0);
    assert.equal(await video.count(),1);
    await resize(viewports.wide);
    await playing();
    await page.emulateMedia({reducedMotion:"reduce"});
    await page.waitForFunction(()=>!document.querySelector("video"));
    assert.equal(await strip.count(),0);
    assert.deepEqual(await checkFrame(),wideFrame);
    await page.emulateMedia({reducedMotion:"no-preference"});
    await playing();
    await apply(settings(false,{}, {economy:true}));
    assert.equal(await video.count(),0);
    assert.equal(await strip.count(),0);
    await apply(settings(false));
    await playing();
    await page.emulateMedia({forcedColors:"active"});
    await page.waitForFunction(()=>!document.querySelector(".dragon-wallpaper-layer"));
    await page.emulateMedia({forcedColors:"none"});
    await playing();
    // Previous builds omit the two new flags. With the same cached media,
    // the original full-bleed crop and the old palette must come back.
    const legacy=settings(false,{}, {motif:"classic"});
    delete legacy.chat.still;delete legacy.chat.duo;
    legacy.crown={design:"lunar",hue:"ember",level:58};
    await resize(viewports.phone);
    await apply(legacy);
    assert.equal(await page.locator("[data-dragon-motif=duet],[data-dragon-tone=duet]").count(),0);
    assert(await video.evaluate(v=>v.getBoundingClientRect().height>=innerHeight-.5));
    await apply(settings(false));
    await checkFrame();
    await resize(viewports.wide);
    await playing();
    await apply(settings(),poster);
    assert.equal(await video.count(),0);
    assert.equal(await strip.count(),0);
    assert.deepEqual(await checkFrame(),wideFrame);
    console.log("PASS single live decoder, identical still framing, hidden/resumed, reduced motion, economy and high contrast");

    // The duet ornament is portable to another still portrait. Its left
    // engraving and the three inline masks must decode as local vectors.
    const sample="data:image/png;base64,"+fs.readFileSync(file("assets/astra-snow.png")).toString("base64");
    await page.evaluate(()=>{
        const form=document.querySelector("form");
        form.dataset.composerPlacement="home";
        document.querySelector("[data-thread-scroll-footer]").remove();
        document.querySelector("header strong").textContent="新对话";
        document.querySelector(".thread-scroll-container").outerHTML=
            '<section id="home" class="group/work-home-content" style="height:100%;padding:40px 16px;display:grid;align-content:center">'+
            '<div style="view-transition-name:var(--vt-splash-screen-headline)"><div class="heading-xl" style="text-align:center;margin-bottom:28px"><div>'+
            '<h1 class="inline" id="hero" style="display:inline;font-size:29px">今天想做些什么？</h1></div></div></div></section>';
        form.style.width="100%";document.querySelector("#home").append(form);
    });
    await apply(settings());
    await shot("home-dark");
    await apply(settings(true,{hash:"snow",duo:false},{framing:true}),sample);
    await shot("alternate-art");
    const marks=await page.evaluate(async()=>{
        const css=(selector,pseudo)=>getComputedStyle(document.querySelector(selector),pseudo);
        const layers=[css("#dragon-chat-wallpaper").backgroundImage,css("#hero","::after").maskImage,
            css("#dragon-sidebar-wallpaper","::before").maskImage,css("[data-composer-surface-variant]","::before").maskImage];
        return Promise.all(layers.map(async rule=>{
            const url=rule.match(/url\("(data:image\/svg\+xml,[^"]+)"\)/)?.[1];
            if(!url)return false;
            const image=new Image();image.src=url;await image.decode();
            const canvas=document.createElement("canvas");
            const ctx=canvas.getContext("2d");
            ctx.drawImage(image,0,0,300,150);
            return ctx.getImageData(0,0,300,150).data.some((v,i)=>i%4===3 && v>25);
        }));
    });
    assert.deepEqual(marks,[true,true,true,true]);
    await apply({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
    assert.equal(await page.locator(".dragon-wallpaper-layer,[data-dragon-tone],[data-dragon-motif],video").count(),0);
    console.log("PASS valid motif, composer, welcome and sidebar masks, clean switch-off");
}
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,serviceWorkers:"block",viewport:{width:1800,height:960},reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",r=>{errors.push("unexpected request");return r.abort();});
        await page.setContent(fs.readFileSync(file("tools/workspace-fixture.html"),"utf8"));
        await page.evaluate("globalThis.mountDuet=("+render+");void 0");
        await page.evaluate(()=>document.fonts.ready);
        await scenes(page);
        assert.deepEqual(errors,[]);
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,800),e.stack?.split("\n").slice(-6).join("\n").slice(-750));process.exitCode=1;});
