// node tools/test-stream.cjs <chrome> [--bundle] — isolated offline renderer only.
const fs = require("node:fs"), path = require("node:path"), assert = require("node:assert/strict");
const file = name => path.resolve(__dirname, "..", name);
const read = name => fs.readFileSync(file(name), "utf8");
const temp = file("bin/workperf30");
fs.mkdirSync(temp, {recursive:true});
process.env.TEMP = process.env.TMP = process.env.TMPDIR = temp;
const {chromium} = require("playwright");
const bundle = process.argv[3] === "--bundle";
const source = require("./renderer-source.cjs")(bundle);
const config = {
    mode:"shared", chat:{enabled:true,hash:"desk",strength:64,zoom:100,x:82,y:36,blur:0,fit:"cover",fadeMode:"native"},
    sidebar:{enabled:false}, reading:70, readWidth:48, edge:115, frost:90,
    crown:{design:"aurora",hue:"violet",level:62},
    workspace:{mode:"full",messages:true,composer:true,sidebar:true}
};
const image = "data:image/png;base64," + fs.readFileSync(file("assets/astra-desk.png")).toString("base64");

(async () => {
    const browser = await chromium.launch({headless:true,executablePath:process.argv[2],
        args:["--disable-background-networking","--host-resolver-rules=MAP * ~NOTFOUND","--disable-component-update","--disable-sync"]});
    try {
        const page = await browser.newPage({offline:true,serviceWorkers:"block",viewport:{width:1440,height:960},reducedMotion:"reduce"});
        const errors = [];
        page.on("pageerror", e => errors.push(e.message));
        await page.route("**/*", r => {errors.push("unexpected request");return r.abort();});
        await page.setContent(read("tools/workspace-fixture.html"));
        const turns = 128;
        await page.evaluate(async turns => {
            const thread = document.querySelector(".thread-scroll-container");
            const first = thread.firstElementChild;
            const canvas = document.createElement("canvas");
            canvas.width = 80; canvas.height = 60;
            const pic = new Image();
            pic.src = canvas.toDataURL();
            first.querySelector(".markdown").append(pic);
            for (let i = 2; i <= turns; ++i) {
                const copy = first.cloneNode(true);
                copy.dataset.turnKey = i;
                thread.append(copy);
            }
            await Promise.all([...thread.querySelectorAll("img")].map(img => img.decode()));
            await document.fonts.ready;
            thread.scrollTop = thread.scrollHeight;
            window.settle = async (n=3) => {
                while (n--) await new Promise(resolve => requestAnimationFrame(resolve));
            };
            window.check = (ok,msg) => {if (!ok) throw Error(msg);};
            window.tail = thread.lastElementChild.querySelector(".markdown");
            // Observe the real injected script without instrumenting its source.
            window.counts = {queries:0,rects:0};
            for (const method of ["querySelector","querySelectorAll"]) {
                const query = Document.prototype[method];
                Document.prototype[method] = function(...args) {
                    counts.queries++;
                    return query.apply(this,args);
                };
            }
            const rect = HTMLImageElement.prototype.getBoundingClientRect;
            HTMLImageElement.prototype.getBoundingClientRect = function() {
                counts.rects++;
                return rect.call(this);
            };
        }, turns);
        const initial = await page.evaluate("(" + source + ")(" + JSON.stringify({...config,images:{chat:image}}) + ")");
        assert(initial.applied && initial.sidebar);
        await page.evaluate(async turns => {
            await settle();
            check(counts.queries > 0 && counts.rects >= turns,"inactive measurement probes");
            check(document.querySelectorAll("[data-dragon-chat-image]").length === turns,"initial images");
        },turns);
        const results = {};
        for (const mode of ["off","full"]) {
            await page.evaluate(c => globalThis.__codexDragonWallpaper.set(c),
                {...config,workspace:{...config.workspace,mode}});
            const measured = await page.evaluate(async mode => {
                await settle();
                check(document.querySelectorAll("[data-dragon-tone]").length === (mode === "full" ? 3 : 0),"wrong mode");
                check(document.querySelectorAll("[data-dragon-wallpaper-owner]").length === 2,"missing wallpaper");
                const cases = [
                    "<p>段落 <strong>重点</strong> 和 <code>代码</code></p>",
                    '<div class="line"><p>第二行 <em>正文</em></p></div>',
                    '<pre><code><span class="keyword">let</span> x = 1;</code></pre>',
                    '<span class="token"><span style="color:inherit">token</span></span>'
                ];
                const template = document.createElement("template");
                const before = tail.childElementCount;
                counts.queries = counts.rects = 0;
                for (let i = 0; i < 24; i++) {
                    template.innerHTML = cases[i % cases.length];
                    const node = template.content.firstElementChild;
                    tail.append(node);
                    await settle(2);
                    node.remove();
                    await settle(2);
                }
                check(tail.childElementCount === before,"unexpected stream children");
                const blocks = {...counts};
                const code = tail.querySelector("[data-code-block]").cloneNode(true);
                counts.queries = counts.rects = 0;
                tail.append(code); await settle();
                code.remove(); await settle();
                return {blocks,code:{...counts}};
            },mode);
            console.log(bundle ? "bundle" : "source",mode,turns,"turns + images, 24 block pairs + 1 code block pair",measured);
            results[mode] = measured;
        }
        await page.evaluate(async () => {
            const active = () => document.querySelectorAll("[data-dragon-tone]").length === 3 &&
                document.querySelectorAll("[data-dragon-wallpaper-owner]").length === 2;
            const cleared = () => !document.querySelector("[data-dragon-tone],[data-dragon-wallpaper-owner]");
            const thread = tail.closest(".thread-scroll-container");
            const wrap = document.createElement("div");
            // No src or load event to mask a missed childList mutation.
            wrap.innerHTML = '<p><span><img style="display:block;width:80px;height:60px"></span></p>';
            const img = wrap.querySelector("img");
            tail.append(document.createElement("p"), wrap);
            await settle();
            check(img.hasAttribute("data-dragon-chat-image"),"nested image missed");
            img.setAttribute("aria-hidden","true"); await settle();
            check(!img.hasAttribute("data-dragon-chat-image"),"hidden image");
            img.removeAttribute("aria-hidden"); await settle();
            check(img.hasAttribute("data-dragon-chat-image"),"restored image");
            img.style.width = "20px";
            img.src = thread.querySelector("img").src;
            await img.decode(); await settle();
            check(!img.hasAttribute("data-dragon-chat-image"),"small replacement image");
            img.style.width = "80px";
            img.removeAttribute("src"); await settle();
            check(img.hasAttribute("data-dragon-chat-image"),"image src removal");
            wrap.remove(); await settle();
            check(!img.hasAttribute("data-dragon-chat-image"),"detached image still marked");

            check(thread.hasAttribute("data-dragon-under-header"),"initial header");
            for (const marker of ["data-page-toolbar","data-app-shell-fade"]) {
                wrap.innerHTML = "<span><div " + marker + "></div></span>";
                tail.append(wrap); await settle();
                check(!thread.hasAttribute("data-dragon-under-header"),"nested " + marker);
                wrap.remove(); await settle();
                check(thread.hasAttribute("data-dragon-under-header"),"removed " + marker);
            }
            wrap.innerHTML = '<div data-composer-surface-variant="default"><div contenteditable="true">input</div></div>';
            tail.append(wrap); await settle();
            check(wrap.hasAttribute("data-dragon-composer"),"nested composer");
            wrap.firstChild.firstChild.contentEditable = "false"; await settle();
            check(!wrap.hasAttribute("data-dragon-composer"),"read-only editor");
            wrap.firstChild.append(document.createElement("textarea")); await settle();
            check(wrap.hasAttribute("data-dragon-composer"),"new editor");
            wrap.remove(); await settle();
            check(!wrap.hasAttribute("data-dragon-composer") && active(),"composer removal");

            wrap.innerHTML = '<p><span data-orbit-message-parts>Dot</span></p>';
            tail.append(wrap); await settle();
            check(cleared(),"nested Dot marker");
            wrap.remove(); await settle();
            check(active(),"leave Dot");
            tail.setAttribute("data-orbit-thread-only","true"); await settle();
            check(cleared(),"reused Dot page");
            tail.removeAttribute("data-orbit-thread-only"); await settle();
            check(active(),"restore reused thread");
            const main = thread.closest("main");
            const clone = main.cloneNode(true);
            document.body.append(clone); await settle();
            check(cleared(),"split clone still decorated");
            clone.remove(); await settle();
            check(active(),"split recovery");
            const replacement = main.cloneNode(true);
            const layer = document.querySelector("#dragon-chat-wallpaper");
            main.replaceWith(replacement); await settle();
            check(active() && replacement.contains(layer),"replacement page did not regain original layer");
        });
        await page.emulateMedia({forcedColors:"active"});
        await page.evaluate(async () => {
            await settle();
            document.querySelector(".markdown").append(document.createElement("pre"));
            await settle();
            check(!document.querySelector("[data-dragon-tone],[data-dragon-wallpaper-owner]"),"forced colors");
        });
        await page.emulateMedia({forcedColors:"none"});
        await page.evaluate(async turns => {
            await settle();
            check(document.querySelectorAll("[data-dragon-tone]").length === 3 &&
                document.querySelectorAll("[data-dragon-chat-image]").length === turns,"forced colors recovery");
        }, turns);
        assert.deepEqual(errors,[]);
        console.log("PASS images, toolbar, fade, editors, Dot, split, replacement page and forced colors");
        for (const [mode,metrics] of Object.entries(results)) {
            assert.deepEqual(metrics.blocks,{queries:0,rects:0},mode + " blocks");
            assert.deepEqual(metrics.code,{queries:0,rects:0},mode + " code");
        }
    } finally {await browser.close();}
})().catch(e => {console.error(e.stack);process.exitCode=1;});
