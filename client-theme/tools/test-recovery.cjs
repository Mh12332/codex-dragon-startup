const {chromium}=require("playwright");
const fs=require("node:fs"), assert=require("node:assert/strict");
process.chdir(__dirname+"/..");
(async()=>{
    const browser=await chromium.launch({executablePath:process.argv[2],headless:true});
    try {
        const source=fs.readFileSync(process.argv[3]||"source/chat-wallpaper.js","utf8");
        const movie=fs.readFileSync("assets/Astra.mp4"), i=movie.indexOf("covr");
        const poster="data:image/jpeg;base64,"+movie.subarray(i+20,i+4+movie.readUInt32BE(i+4)).toString("base64");
        const settings={mode:"orbit",chat:{enabled:true,strength:44,zoom:125,blur:0,x:46,y:0,fit:"cover",fadeMode:"native",hash:"A"},
            sidebar:{enabled:true,strength:25},images:{chat:poster},reading:35,readWidth:45,edge:115};
        const failures=[];
        for(const test of ["zero width","decode once","lost style","lost video","delayed visibility"]){
            const page=await browser.newPage();
            try {
                await page.setContent('<style>body{display:flex;margin:0}aside{width:240px;height:100vh}main{width:800px;height:100vh}.thread-scroll-container{height:100%}</style><aside class="app-shell-left-panel"></aside><main><section class="thread-scroll-container"></section></main>');
                await page.evaluate(test=>{
                    if(test==="zero width")document.querySelector("main").style.width="0px";
                    if(test==="delayed visibility")document.querySelector("main").style.visibility="hidden";
                    const decode=HTMLImageElement.prototype.decode;
                    window.decodes=0;
                    HTMLImageElement.prototype.decode=function(){
                        if(++window.decodes===1 && test==="decode once")return Promise.reject(new Error("transient"));
                        return decode.call(this);
                    };
                },test);
                const opts=test==="lost video"?{...settings,images:{chat:{poster,movie:"data:video/mp4;base64,"+movie.toString("base64")}}}:settings;
                await page.evaluate("("+source+")("+JSON.stringify(opts)+")");
                await page.waitForTimeout(180);
                await page.evaluate(test=>{
                    if(test==="zero width")document.querySelector("main").style.width="800px";
                    if(test==="delayed visibility")document.querySelector("main").style.visibility="visible";
                    if(test==="lost style")document.querySelector("#dragon-chat-wallpaper-css").remove();
                    if(test==="lost video")document.querySelector("video").remove();
                },test);
                await page.waitForFunction(test=>{
                    const layout=globalThis.__codexDragonWallpaper.layout();
                    return layout?.SidebarPainted && document.querySelector("#dragon-chat-wallpaper-css") &&
                        document.querySelector("#dragon-chat-wallpaper") && (test!=="lost video" || document.querySelector("video")?.currentTime>0);
                },test,{timeout:2100,polling:test==="zero width"?500:200});
                const state=await page.evaluate(()=>[globalThis.__codexDragonWallpaper.layout().ChatPainted,window.decodes]);
                assert.deepEqual(state,[true,test==="decode once"?2:1]);
                console.log("PASS",test);
            }catch(e){failures.push(test);console.error(test,e.message.slice(0,130))}
            finally {await page.close()}
        }
        assert.deepEqual(failures,[]);
    } finally {await browser.close()}
})().catch(e=>{console.error(e.message);process.exitCode=1});
