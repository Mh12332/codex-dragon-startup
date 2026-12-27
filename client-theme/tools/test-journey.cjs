// node tools/test-journey.cjs <chrome> [--bundle]
// All imagery comes from local assets, with a synthetic workspace.
const assert=require("node:assert/strict");
const run=require("./motif-scenes.cjs");
const scenes=[
    ["coast","voyage","glacier",true,74,71,62,40,"aurora",80],
    ["radio","radio","violet",false,78,70,64,38,"line"],
    ["mint","soda","lagoon",true,73,74,59,42,"line"],
    ["shuttle","luna","frost",false,77,68,67,40,"lunar",83],
    ["press","koi","ember",true,68,74,60,38,"line"],
    ["kite","kite","rose",false,73,71,64,39,"aurora"],
    ["white","paper","glacier",true,72,70,62,36,"line",100,90]
];

// Sample backgrounds below actual lines of text, including the illustration,
// gradients and inline panels. The foreground comes from computed colors.
async function checkReading({key,page,shot,frames}){
    const hide=await page.addStyleTag({content:".turn,.turn *{-webkit-text-fill-color:transparent!important;text-shadow:none!important}"});
    const picture=await page.screenshot();
    await hide.evaluate(node=>node.remove());
    const contrasts=await page.evaluate(async data=>{
        const image=new Image();image.src=data;await image.decode();
        const canvas=document.createElement("canvas");
        canvas.width=image.width;canvas.height=image.height;
        const ctx=canvas.getContext("2d",{willReadFrequently:true});
        ctx.drawImage(image,0,0);
        const Y=(x,y)=>Array.from(ctx.getImageData(x,y,1,1).data).slice(0,3).reduce((sum,byte,i)=>{
            const c=byte/255;
            return sum+[.2126,.7152,.0722][i]*(c<=.04045?c/12.92:((c+.055)/1.055)**2.4);
        },.05);
        return [".bubble",".markdown h2",".markdown li",".markdown p",".markdown a","blockquote",
                "pre code","pre code span","[data-code-block] .min-w-0","[data-code-block] button",
                "[data-markdown-copy=inline-code]"].map(sel=>{
            const el=document.querySelector(sel),r=document.createRange();
            r.selectNodeContents(el);
            const rect=r.getBoundingClientRect();
            ctx.fillStyle=getComputedStyle(el).color;
            ctx.fillRect(0,0,1,1);
            const fg=Y(0,0),y=Math.round(rect.y+rect.height*.5);
            const worst=Math.min(...[.05,.25,.5,.75,.95].map(f=>{
                const v=fg/Y(Math.floor(rect.x+rect.width*f),y);
                return Math.max(v,1/v);
            }));
            return [sel,+worst.toFixed(2)];
        });
    },"data:image/png;base64,"+picture.toString("base64"));
    assert(contrasts.every(([,v])=>v>=4.5),key+" low contrast "+JSON.stringify(contrasts));
    console.log("PASS",key,"sampled message and code contrast",Math.min(...contrasts.map(x=>x[1])));
    if(!["coast","radio"].includes(key))return;
    const style=(sel,k)=>page.locator(sel).first().evaluate((el,key)=>getComputedStyle(el)[key],k);
    const line=page.locator(".markdown ol li").first();
    const code=page.locator("[data-code-block]");
    const token=await style("pre code span","color");
    const rect=await line.boundingBox();
    await line.hover();
    assert.notEqual(await style(".markdown li","backgroundImage"),"none");
    await page.mouse.move(0,0);
    await line.locator("a").focus();
    assert.notEqual(await style(".markdown li","backgroundImage"),"none");
    assert.deepEqual(await line.boundingBox(),rect);
    const old=await style("[data-code-block]","borderColor");
    await code.locator("button").focus();
    assert.notEqual(await style("[data-code-block]","borderColor"),old);
    assert.equal(await style("pre code span","color"),token);
    await page.evaluate(()=>{
        const block=document.querySelector("[data-code-block]");
        block.hidden=true;
        const table=document.createElement("table");
        table.dataset.markdownTable="";
        table.style.cssText="width:100%;text-align:left;border-spacing:0;font-size:14px;line-height:2.4";
        table.innerHTML="<thead><tr><th>操作</th><th>请求</th><th>结果</th></tr></thead>"+
            "<tbody><tr><td>输入关键词</td><td>api</td><td>暂缓响应</td></tr>"+
            "<tr><td>补全文件名</td><td>api.ts</td><td><a href='#latest'>显示最新结果</a></td></tr>"+
            "<tr><td>放行旧请求</td><td>api</td><td>保留当前结果</td></tr>"+
            "<tr aria-selected='true'><td>再次确认</td><td>api.ts</td><td>内容保持一致</td></tr></tbody>";
        block.before(table);
    });
    await frames();
    const table=page.locator(".markdown table");
    const area=await table.boundingBox();
    const active="tbody tr:nth-child(2) td:last-child";
    const last="tbody tr:last-child td:last-child";
    const normal=await style(active,"boxShadow");
    await page.locator(active).hover();
    assert.notEqual(await style(active,"boxShadow"),normal);
    await page.locator(last).hover();
    assert.equal(await style(last,"boxShadow"),normal,"native row selection");
    await page.mouse.move(0,0);
    await page.locator(active+" a").focus();
    assert.notEqual(await style(active,"boxShadow"),normal);
    assert.deepEqual(await table.boundingBox(),area);
    await shot(key+"-table");
    await page.evaluate(()=>{
        document.querySelector(".markdown table").remove();
        document.querySelector("[data-code-block]").hidden=false;
    });
    await frames();
    console.log("PASS",key,"list, code and table guides, syntax, native focus and row selection");
}

async function checkIntensity({page,variant,motif,measure,geometry}){
    const strength=()=>page.locator(".markdown h2").evaluate(el=>+getComputedStyle(el,"::before").opacity);
    await variant(motif,{decorIntensity:100});
    const high=await strength();
    assert.equal(high,1);
    await variant(motif,{decorIntensity:40});
    assert(Math.abs(await strength()-.4)<.001);
    assert.deepEqual(await measure(),geometry);
    await variant(motif,{mode:"quiet",decorIntensity:40});
    assert(Math.abs(await strength()-.18)<.001);
    assert.deepEqual(await measure(),geometry);
    await variant(motif,{decorIntensity:1});
    assert(Math.abs(await strength()-.01)<.001);
    assert.deepEqual(await measure(),geometry);
    await variant(motif,{decorIntensity:0});
    assert.equal(await page.locator("[data-dragon-motif]").count(),0);
    assert.deepEqual(await measure(),geometry);
    await variant(motif);
    assert.equal(await strength(),high);
    console.log("PASS decoration intensity, quiet, zero and restore");
}

run("bin/journey31",scenes,{checkReading,checkIntensity}).catch(run.failed);
