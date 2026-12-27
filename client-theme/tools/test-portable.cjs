// node tools/test-portable.cjs <chrome>
// Read only the four exported quiet themes. Never substitute files from assets/.
const fs=require("node:fs"),path=require("node:path"),assert=require("node:assert/strict");
const {createHash}=require("node:crypto"),{chromium}=require("playwright");
const bin=path.resolve(__dirname,"../bin"),out=path.join(bin,"portable30");
const source=fs.readFileSync(path.join(bin,"chat-wallpaper.js"),"utf8");
const fixture=fs.readFileSync(path.join(__dirname,"workspace-fixture.html"),"utf8");
const themes=[
    ["manga","雾樱手帐",true,"sakura","petal","line",88,51,44],
    ["tide","潮声终端",false,"ripple","lagoon","aurora",94,58,49],
    ["pencil","琥珀小鸭",true,"leaf","ember","line",91,54,52],
    ["pixel","雪夜像素",false,"crystal","frost","lunar",86,60,41]
];
const seen=new Set();
function readTheme(name,expected){
    const t=JSON.parse(fs.readFileSync(path.join(bin,"themes31",name+".dragon"),"utf8"));
    assert.deepEqual([t.Motif,t.CrownHue,t.Crown,t.PortraitScale,t.Strength,t.Light],expected,name);
    assert.deepEqual([t.AppearanceVersion,t.LibraryId,t.NativeLaunch,t.SidebarMode,t.Sidebar.Image,t.WorkspaceStyle],
        [2,null,false,"shared",null,"quiet"],name);
    assert([t.Enabled,t.TopLight,t.FocusFade,t.PortraitFrame,t.StyleComposer,t.StyleMessages,t.StyleNavigation].every(v=>v===true));
    assert.deepEqual([t.Reading,t.ReadWidth,t.Frost,t.Blur,t.Glint],[83,54,97,0,false]);
    const bytes=Buffer.from(t.Image,"base64");
    assert(bytes.length<=12*1024*1024 && bytes.toString("base64")===t.Image);
    assert.equal(bytes.toString("hex",0,8),"89504e470d0a1a0a");
    const aspect=bytes.readUInt32BE(16)/bytes.readUInt32BE(20);
    const hash=createHash("sha256").update(bytes).digest("base64");
    assert(!seen.has(hash),"Repeated portable artwork");seen.add(hash);
    // Mirror WallpaperSession.Prepare for a shared, still-image wallpaper.
    const config={
        mode:t.SidebarMode,images:{chat:"data:image/png;base64,"+t.Image},sidebar:{enabled:false},
        chat:{enabled:t.Enabled,hash,strength:t.Strength,blur:t.Blur,fit:t.Contain?"contain":"cover",
            x:t.CropX,y:t.CropY,zoom:t.Zoom,fadeMode:t.FadeMode,fadeColor:t.FadeColor},
        workspace:{mode:t.WorkspaceStyle,framing:t.PortraitFrame,portraitScale:t.PortraitScale,motif:t.Motif,
            focusFade:t.FocusFade,messages:t.StyleMessages,composer:t.StyleComposer,sidebar:t.StyleNavigation},
        reading:t.Reading,readWidth:t.ReadWidth,edge:t.Edge,frost:t.Frost,
        crown:{design:t.Crown,hue:t.CrownHue,level:t.TopLight?t.Light:0}
    };
    return {config,aspect};
}

(async()=>{
    fs.mkdirSync(out,{recursive:true});
    const browser=await chromium.launch({headless:true,executablePath:process.argv[2],args:["--disable-background-networking"]});
    try{
        const page=await browser.newPage({offline:true,viewport:{width:1800,height:960},reducedMotion:"reduce"});
        const errors=[];
        page.on("pageerror",e=>errors.push(e.message));
        await page.route("**/*",route=>{errors.push("Unexpected network request");return route.abort()});
        await page.setContent(fixture);
        await page.evaluate("globalThis.renderPortable=("+source+");void 0");
        const frames=()=>page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve(true)))));
        const layout=()=>page.evaluate(()=>Array.from(document.querySelectorAll("form,form button,.ProseMirror,.turn,.bubble,.markdown h2,.markdown pre,nav button,nav a,h1"),el=>{
            const {x,y,width,height}=el.getBoundingClientRect();
            return [el.textContent,x,y,width,height];
        }));
        const focus=async(on,strength)=>{
            await frames();
            const state=await page.evaluate(()=>{
                const chat=document.querySelector("#dragon-chat-wallpaper"),side=document.querySelector("#dragon-sidebar-wallpaper");
                return [chat.hasAttribute("data-dragon-focused"),Number(getComputedStyle(chat.firstElementChild).opacity),
                    Number(getComputedStyle(side.firstElementChild).opacity)];
            });
            assert.equal(state[0],on);assert(Math.abs(state[1]-strength*(on?.0035:.01))<1e-5);
            assert.equal(state[2],strength/100,"Sidebar changed with editor focus");
        };
        await page.evaluate(()=>document.fonts.ready.then(()=>true));
        const initial=await layout();
        for(const [key,name,day,...expected] of themes){
            const {config,aspect}=readTheme(name,expected);
            const result=await page.evaluate(async({config,day})=>{
                document.body.classList.toggle("light",day);
                const image=config.images.chat;
                const mounted=await globalThis.renderPortable(config);
                const chat=document.querySelector("#dragon-chat-wallpaper"),side=document.querySelector("#dragon-sidebar-wallpaper");
                const actual=[chat,side].every(el=>getComputedStyle(el.firstElementChild).backgroundImage==='url("'+image+'")');
                return {mounted,actual};
            },{config,day});
            assert(result.mounted.applied && result.mounted.sidebar && result.actual,name+" embedded artwork");
            await focus(false,config.chat.strength);
            const selector="[data-dragon-quiet][data-dragon-motif="+config.workspace.motif+"][data-dragon-tone="+config.crown.hue+"]";
            assert.equal(await page.locator(selector).count(),3);
            assert.equal(await page.locator("[data-dragon-day]").count(),day?3:0);
            const frame=await page.locator("#dragon-chat-wallpaper").evaluate(el=>{
                const art=getComputedStyle(el.firstElementChild),title=el.querySelector("canvas");
                return {w:el.clientWidth,h:el.clientHeight,left:parseFloat(art.backgroundPositionX),
                    size:art.backgroundSize.split(" ").map(parseFloat),level:Number(getComputedStyle(title).opacity),
                    portrait:art.maskComposite.includes("intersect"),chart:getComputedStyle(el).backgroundImage.includes("data:image/svg+xml")};
            });
            const lane=Math.max(128,(frame.w-760)*.5);
            const width=Math.min(frame.h*.99*aspect,frame.w*.91,Math.max(512,lane*2.58)*config.workspace.portraitScale*.01);
            assert(frame.portrait && frame.chart && frame.level===config.crown.level/100,name+" framing and title");
            assert(Math.abs(frame.size[0]-width)<.1 && Math.abs(frame.size[1]-width/aspect)<.1 && Math.abs(frame.left+width-frame.w)<.1);
            assert.deepEqual(await layout(),initial);
            await page.screenshot({path:path.join(out,key+".png"),animations:"disabled"});
            await page.locator(".ProseMirror").focus();await focus(true,config.chat.strength);
            await page.locator(".ProseMirror").evaluate(el=>el.blur());await focus(false,config.chat.strength);
            assert.deepEqual(await layout(),initial);
            console.log("PASS",name,key,config.workspace.motif,config.workspace.portraitScale+"%",day?"light":"dark");
        }
        await page.evaluate(()=>globalThis.__codexDragonWallpaper.set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}}));
        await frames();
        assert.equal(await page.locator(".dragon-wallpaper-layer,[data-dragon-tone],[data-dragon-motif],[data-dragon-focused]").count(),0);
        assert.deepEqual(await layout(),initial);assert.deepEqual(errors,[]);
        console.log("PASS 4 portable themes, embedded PNGs, quiet marks, position, focus fade, layout and cleanup");
    }finally{await browser.close()}
})().catch(error=>{console.error(error.message.slice(0,360),error.stack?.split("\n").slice(-4).join("\n").slice(-500));process.exitCode=1});
