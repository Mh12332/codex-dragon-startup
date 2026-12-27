// Assemble the static renderer like build.ps1 without reading user data.
// Verification compares bytes before the test browser is launched.
const fs=require("node:fs"), path=require("node:path");
const read=name=>fs.readFileSync(path.resolve(__dirname,"..",name),"utf8");

module.exports=function renderer(bundle=false){
    let source=read("source/chat-wallpaper.js");
    function insert(name,file){
        const marker="/* dragon:"+name+" */";
        if(source.split(marker).length!==2)throw Error("Missing or duplicated renderer marker "+name);
        const part=read("source/"+file);
        if(!part.trim())throw Error("Empty renderer input "+file);
        source=source.replace(marker,()=>part);
    }
    for(const pane of ["messages","composer","home","sidebar","motifs","finishes"])
        insert("workspace-"+pane,"workspace-"+pane+".css");
    insert("motif-library","workspace-motifs.js");
    if(bundle && source!==read("bin/chat-wallpaper.js"))throw Error("Renderer bundle is stale");
    return source;
};
