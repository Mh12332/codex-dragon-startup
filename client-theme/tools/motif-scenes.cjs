// All content and interactions here are local, on a synthetic chat thread.
const fs=require("node:fs"),assert=require("node:assert/strict"),{chromium}=require("playwright");
process.chdir(__dirname+"/..");
const source=require("./renderer-source.cjs")(process.argv[3]==="--bundle");
const image=key=>"data:image/png;base64,"+fs.readFileSync("assets/astra-"+key+".png").toString("base64");
const config={
    mode:"shared",chat:{enabled:true,hash:"desk",strength:70,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
    sidebar:{enabled:false},reading:70,readWidth:48,edge:115,frost:90,crown:{design:"aurora",hue:"violet",level:62},
    workspace:{mode:"full",framing:true,messages:true,composer:true,sidebar:true}
};
module.exports=async function motifScenes(out,scenes,extras){
    fs.mkdirSync(out,{recursive:true});
    const motifs=[...new Set(scenes.map(row=>row[1]))];
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1800,height:960},reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",route=>{errors.push("unexpected request");return route.abort()});
        await page.setContent(fs.readFileSync("tools/workspace-fixture.html","utf8"));
        const frames=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))));
        const measure=()=>page.evaluate(()=>Array.from(document.querySelectorAll("form,form button,.ProseMirror,.turn,.bubble,.markdown h2,.markdown pre,nav button,nav a,h1"),el=>{
            const {x,y,width,height}=el.getBoundingClientRect();
            return [el.textContent,x,y,width,height];
        }));
        const shot=name=>page.screenshot({path:out+"/"+name+".png",animations:"disabled"});
        const count=()=>page.locator("[data-dragon-motif]").count();
        const set=async cfg=>{
            if(await page.evaluate(()=>!!globalThis.__codexDragonWallpaper))await page.evaluate(c=>globalThis.__codexDragonWallpaper.set(c),cfg);
            else await page.evaluate("("+source+")("+JSON.stringify(cfg)+")");
            await frames();
        };
        const variant=(motif,flags={})=>set({...config,workspace:{...config.workspace,motif,...flags}});
        const render=async(key,motif,hue,day,strength,reading,level,y,design,portraitScale=100,frost=94)=>{
            await page.evaluate(day=>document.body.classList.toggle("light",day),day);
            await set({...config,reading,frost,images:{chat:image(key)},chat:{...config.chat,hash:key,strength,y},
                crown:{...config.crown,hue,level,design},workspace:{...config.workspace,motif,portraitScale}});
            assert.equal(await page.locator("[data-dragon-motif="+motif+"][data-dragon-tone="+hue+"]").count(),3);
            assert.equal(await page.locator("[data-dragon-day]").count(),day?3:0);
        };
        // Validate both XML and decoded pixels; a CSS url alone cannot prove
        // that an SVG mask loaded or that its internal fragment IDs resolve.
        const parts=async()=>page.evaluate(async()=>{
            const style=(sel,pseudo)=>getComputedStyle(document.querySelector(sel),pseudo);
            const list=[
                style("#dragon-chat-wallpaper").backgroundImage,
                style("#dragon-sidebar-wallpaper","::before").maskImage,
                style("[data-composer-surface-variant]","::before").maskImage
            ];
            if(document.querySelector("#hero"))list.push(style("#hero","::after").maskImage);
            const data=[];
            for(const src of list){
                const m=src.match(/url\("(data:image\/svg\+xml,[^"]+)"\)/);
                if(!m)throw Error("missing SVG "+src.slice(0,80));
                const xml=decodeURIComponent(m[1].slice(m[1].indexOf(",")+1));
                const doc=new DOMParser().parseFromString(xml,"image/svg+xml");
                if(doc.querySelector("parsererror"))throw Error("malformed SVG");
                const size=doc.documentElement.getAttribute("viewBox").split(" ").map(Number);
                const img=new Image();img.src=m[1];await img.decode();
                const canvas=document.createElement("canvas");canvas.width=size[2];canvas.height=size[3];
                const ctx=canvas.getContext("2d");ctx.drawImage(img,0,0,canvas.width,canvas.height);
                const pixels=ctx.getImageData(0,0,canvas.width,canvas.height).data;
                let visible=0;
                for(let i=3;i<pixels.length;i+=4)if(pixels[i])visible++;
                if(visible<70||visible>canvas.width*canvas.height*.45)throw Error("unexpected mask coverage "+size+" "+visible);
                data.push(m[1]);
            }
            if(document.querySelector(".markdown"))data.push(style(".markdown h2","::before").clipPath);
            return data;
        });
        // The project rows stay drawn. Mask only text ink to read actual
        // background pixels, while retaining the native foreground tokens.
        const sidebarContrast=async()=>{
            // Fill the bottom of the rail as well. A short list would skip
            // the rows in front of the vignette and the brighter lower edge.
            await page.evaluate(()=>{
                const list=document.querySelectorAll("[data-sidebar-nav-list]")[1];
                const row=list.lastElementChild;
                for(let i=0;i<10;i++){
                    const extra=row.cloneNode(true);
                    extra.dataset.denseSample="";
                    list.append(extra);
                }
            });
            const hide=await page.addStyleTag({content:"nav,nav *{-webkit-text-fill-color:transparent!important}"});
            const screenshot=await page.locator("aside").screenshot();
            await hide.evaluate(el=>el.remove());
            const ratios=await page.evaluate(async data=>{
                const pic=new Image();pic.src=data;await pic.decode();
                const canvas=document.createElement("canvas");
                canvas.width=pic.width;canvas.height=pic.height;
                const ctx=canvas.getContext("2d",{willReadFrequently:true});ctx.drawImage(pic,0,0);
                const luminance=(x,y)=>Array.from(ctx.getImageData(x,y,1,1).data).slice(0,3).reduce((s,c,i)=>{
                    const v=c/255;
                    return s+[.2126,.7152,.0722][i]*(v<=.04045?v/12.92:((v+.055)/1.055)**2.4);
                },.05);
                const contrast=(selector,small)=>Math.min(...Array.from(document.querySelectorAll(selector),el=>{
                    const box=el.getBoundingClientRect();
                    ctx.fillStyle=getComputedStyle(el).color;ctx.fillRect(0,0,1,1);
                    const fg=luminance(0,0),y=Math.floor(box.top+box.height/2);
                    return Math.min(...(small?[box.x+2,box.x+box.width*.5,box.right-2]:[56,79,110]).map(x=>{
                        const ratio=fg/luminance(x,y);
                        return Math.max(ratio,1/ratio);
                    }));
                }));
                return [contrast("nav .row, nav button",false),contrast("nav small",true)];
            },"data:image/png;base64,"+screenshot.toString("base64"));
            await page.evaluate(()=>document.querySelectorAll("[data-dense-sample]").forEach(el=>el.remove()));
            await frames();
            assert(ratios.every(v=>Number.isFinite(v)&&v>=4.5),"sidebar contrast "+JSON.stringify(ratios));
            return ratios.map(v=>v.toFixed(2)).join(", ");
        };
        const geometry=await measure();
        await set({...config,images:{chat:image("desk")}});
        const original=await parts();
        const designs=[new Set(),new Set(),new Set(),new Set()];
        for(const motif of motifs){
            // Keep hue, wallpaper and viewport fixed to catch missing cache keys.
            await variant(motif);assert.equal(await count(),3);
            const result=await parts();
            for(const [i,art] of result.entries()){
                assert(art!==original[i]&&art!=="none","unchanged stamp "+motif+" "+i);
                designs[i].add(art);
            }
            assert.deepEqual(await measure(),geometry);
        }
        assert(designs.every(d=>d.size===motifs.length),"duplicated motif artwork");
        await variant("classic");assert.equal(await count(),0);
        assert.deepEqual(await parts(),original,"return to original constellation");
        for(const [key,motif,hue,day,...settings] of scenes){
            await render(key,motif,hue,day,...settings);
            await parts();assert.deepEqual(await measure(),geometry);
            await shot(key);
            if(extras?.checkReading)await extras.checkReading({key,page,frames,shot});
            console.log("PASS",key,"chart, trim, sidebar, heading and geometry",await sidebarContrast());
        }
        await set({...config,images:{chat:image("desk")}});
        const last=motifs[motifs.length-1];
        if(extras?.checkIntensity)await extras.checkIntensity({page,frames,variant,motif:last,measure,geometry});
        for(const pane of ["messages","navigation","composer"]){
            await variant(motifs.at(-2),{[pane==="navigation"?"sidebar":pane]:false});
            assert.equal(await count(),2);
            assert.equal(await page.locator("[data-dragon-"+pane+"][data-dragon-motif]").count(),0);
        }
        await variant(last,{mode:"quiet"});
        assert.equal(await page.locator("[data-dragon-quiet][data-dragon-motif="+last+"]").count(),3);
        await page.evaluate(()=>{
            const input=document.querySelector("[data-composer-surface-variant]");
            const bar=document.createElement("div");bar.setAttribute("data-visible-attachments","");input.append(bar);
        });
        assert.equal(await page.locator("[data-composer-surface-variant]").evaluate(el=>getComputedStyle(el,"::before").content),"none");
        await page.evaluate(()=>document.querySelector("[data-visible-attachments]").remove());
        await page.setViewportSize({width:750,height:680});await frames();
        assert.equal(await page.locator("#dragon-chat-wallpaper").evaluate(el=>getComputedStyle(el).backgroundImage),"none");
        await page.setViewportSize({width:1800,height:960});await frames();
        await variant(motifs.at(-2),{mode:"off"});assert.equal(await count(),0);
        console.log("PASS independent controls, attachment guard, quiet, narrow and off");
        await page.evaluate(()=>{
            const form=document.querySelector("form");
            form.dataset.composerPlacement="home";
            document.querySelector("[data-thread-scroll-footer]").remove();
            document.querySelector("header strong").textContent="新对话";
            const html='<section id="home" class="group/work-home-content" style="height:100%;padding:40px 16px;display:grid;align-content:center">'+
                '<div style="view-transition-name:var(--vt-splash-screen-headline)"><div class="heading-xl" style="text-align:center;margin-bottom:28px"><div>'+
                '<h1 class="inline" id="hero" style="display:inline;font-size:29px">今天想做些什么？</h1></div></div></div></section>';
            document.querySelector(".thread-scroll-container").outerHTML=html;
            form.style.width="100%";
            document.querySelector("#home").append(form);
        });
        await frames();
        const home=await measure(),medals=new Set();
        for(const [key,motif,hue,day,...settings] of scenes){
            await render(key,motif,hue,!day,...settings);
            medals.add((await parts())[3]);
            assert.deepEqual(await measure(),home,"home layout "+motif);
            await shot(key+"-home");
            console.log(key,"alternate mode sidebar contrast",await sidebarContrast());
        }
        assert.equal(medals.size,motifs.length);
        await page.emulateMedia({forcedColors:"active"});await frames();assert.equal(await count(),0);
        await page.emulateMedia({forcedColors:"none"});await frames();assert.equal(await count(),3);
        await set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
        assert.equal(await count(),0);assert.deepEqual(errors,[]);
        console.log("PASS",motifs.length,"welcome emblems, home layout, forced colors and cleanup");
    }finally{await browser.close()}
};
module.exports.failed=error=>{console.error(error.message.slice(0,360),error.stack?.split("\n").slice(-4).join("\n").slice(-500));process.exitCode=1};
