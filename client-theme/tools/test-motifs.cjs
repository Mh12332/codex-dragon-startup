// node tools/test-motifs.cjs <chrome> [--bundle]
const run=require("./motif-scenes.cjs");
run("bin/motifs30",[
    ["bloom","sakura","petal",true,70,72,68,34,"aurora"],
    ["rain","ripple","lagoon",false,76,67,72,40,"lunar"],
    ["maple","leaf","ember",true,71,73,62,36,"line"],
    ["snow","crystal","frost",false,74,70,66,38,"lunar"]
]).catch(run.failed);
