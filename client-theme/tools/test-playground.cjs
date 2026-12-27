"use strict";
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("node:url");
const {chromium}=require("playwright");
const demo=path.resolve(__dirname,"../bin/聊天体验-4.2.html");
const out=path.resolve(__dirname,"../bin/playground42");
fs.mkdirSync(out,{recursive:true});
process.env.TEMP=process.env.TMP=process.env.TMPDIR=out;
(async()=>{
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1740,height:980},serviceWorkers:"block",reducedMotion:"no-preference"});
        const errors=[];
        page.on("pageerror",e=>{errors.push(e.message.slice(0,130));console.error(errors.at(-1));});
        page.on("console",m=>{if(m.type()==="error"){errors.push(m.text().slice(0,140));console.error(errors.at(-1));}});
        page.on("request",r=>{if(r.url()!==pathToFileURL(demo).href&&!r.url().startsWith("data:"))errors.push("request "+r.url().slice(0,80));});
        page.setDefaultTimeout(4500);
        await page.goto(pathToFileURL(demo).href,{timeout:20000});
        await page.waitForSelector("#stage[data-applied]");
        const shot=name=>page.screenshot({path:path.join(out,name+".png")});
        const change=key=>page.waitForFunction(n=>document.querySelector("#stage").dataset.applied===n,key);
        const clean=async()=>assert.equal(await page.locator("#dragon-task-monitor,.dragon-activity-pin,[data-dragon-activity]").count(),0);
        await clean();
        await shot("desktop");
        await page.click(".ProseMirror");
        await page.keyboard.insertText("unexpected");
        assert(!(await page.locator(".ProseMirror").textContent()).includes("unexpected"));
        for(const style of ["quiet","off","full"]){
            await page.click('[data-style="'+style+'"]');
            await page.waitForSelector('#stage[data-mode="'+style+'"]');
            assert.equal(await page.locator("#desk button[aria-pressed=true]").count(),1);
            assert.equal(!!await page.locator("[data-dragon-tone]").count(),style!=="off");
            await clean();
        }
        await page.click("#light");
        await page.click("#openart");await page.click("#artNext");await change("whale");
        await page.locator("#picture").evaluate(img=>img.decode());await shot("art");
        await page.keyboard.press("Escape");
        for(const [i,key] of Object.entries(["pudding","whale","friday","bug","soda","cat","office","enter","quest","roof"])){
            await page.selectOption("#select",i);await change(key);
        }
        await shot("light");
        const viewports=[[1491,845],[1391,840],[1280,720],[1120,720],[1051,720],[1010,761],[841,745],[825,760],
            [748,790],[681,745],[590,745],[481,730],[390,815],[360,710]];
        for(const [width,height] of viewports){
            await page.setViewportSize({width,height});
            await page.waitForTimeout(100);
            await clean();
            const bounds=await page.evaluate(()=>{
                const r=s=>document.querySelector(s).getBoundingClientRect();
                return [Math.max(document.body.scrollWidth,document.getElementById("desk").scrollWidth),
                    Math.round(r("#collapse").right),Math.round(r("main").height),Math.round(r("form").bottom),
                    [...document.querySelectorAll("#desk button,#desk select")].every(n=>{
                        const box=n.getBoundingClientRect();
                        return box.x>=0&&box.right<=innerWidth+1&&box.height>0;
                    })];
            });
            console.log(width,bounds);
            assert(bounds[0]<=width&&bounds[1]<=width&&bounds[2]>=280&&bounds[3]<=height&&bounds[4]);
            if(width===748||width===390){
                await shot("narrow-"+width);
                await page.click("#collapse");await clean();await page.click("#collapse");
                await page.click("#openart");await page.click("#artPrev");await page.click("#closeart");
            }
        }
        assert.deepEqual(errors,[]);
        console.log("PASS 10 themes, art, read-only input, quiet/full/wallpaper, no task overlay, offline file,",viewports.length+1,"widths");
    }finally{await browser.close();}
})().catch(e=>{console.error(e.message.slice(0,500),e.stack?.split("\n").slice(-3).join("\n").slice(-420));process.exitCode=1;});
