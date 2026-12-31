    // The plates are drawn in a common 330 x 540 margin. All paths and
    // paint stops are part of the renderer. The theme supplies only an enum.
    // Reuse the URL during resize; the browser scales it with the wallpaper.
    let lastPlate, lastPlateURL;
    function motifChart(motif,iris,glow,gilt,strength){
        const opacity=strength.toFixed(3);
        const stamp=[motif,iris,glow,gilt,opacity].join("/");
        if(lastPlate===stamp)return lastPlateURL;
        const repeat=(count,body)=>Array.from({length:count},(_,i)=>
            '<g transform="rotate('+(i*360/count)+')">'+body+'</g>').join("");
        const at=(name,x,y,size=1,angle=0,a=1)=>
            '<use href="#'+name+'" transform="translate('+x+' '+y+') rotate('+angle+') scale('+size+')" opacity="'+a+'"/>';
        const sky='<linearGradient id="ink" x1="0" x2="1" y1="0" y2=".5">'+
            '<stop stop-color="'+iris+'"/><stop offset=".62" stop-color="'+glow+'"/><stop offset="1" stop-color="'+gilt+'"/></linearGradient>';
        const gleam='<path id="gleam" d="M0-9Q1-1 7 0Q1 1 0 9Q-1 1-7 0Q-1-1 0-9" fill="'+gilt+'"/>';
        let defs,plate;
        switch(motif){
        case "duet": {
            // Match the print also when this motif is used with a separate
            // right-aligned illustration. A single cached plate, no timer.
            defs='<pattern id="screen" width="14" height="14" patternUnits="userSpaceOnUse">'+
                '<circle cx="3" cy="3" r="1.8" fill="'+glow+'"/><circle cx="10" cy="10" r="2.3" fill="'+glow+'"/></pattern>';
            const ruler=Array.from({length:25},(_,i)=>'<path d="M60 0H'+(i%3?68:82)+
                '" stroke="'+(i%3?gilt:glow)+'" stroke-width="2" transform="rotate('+((i-12)*10)+')"/>').join("");
            plate='<g fill="none" stroke="'+iris+'" stroke-width="1.8">'+
                '<path opacity=".72" d="M-24 357C89 406 238 375 279 231C298 165 291 112 265 55M-17 388Q103 445 208 371"/>'+
                '<path stroke-dasharray="2 8" d="M-42 169C92 22 250 94 246 222M1 365C152 420 255 273 278 228"/>'+
                '<circle cx="76" cy="235" r="75"/><circle cx="76" cy="235" r="83" stroke-dasharray="2 9"/>'+
                '<path fill="'+iris+'" d="M86 171C-18 176-10 305 88 299C34 270 35 206 86 171Z"/>'+
                '<path stroke="'+gilt+'" d="M61 182Q-10 235 64 291M5 184Q19 164 40 156M27 309Q56 327 83 324"/>'+
                '<g transform="translate(177 216)">'+ruler+
                '<circle r="56" fill="'+glow+'" fill-opacity=".30" stroke="'+glow+'"/>'+
                '<circle r="51" stroke="'+gilt+'"/><circle r="45" stroke="none" fill="url(#screen)"/>'+
                '<path stroke="'+gilt+'" stroke-width="3" d="M-42-2A42 42 0 0 1-2-42"/></g>'+
                '<path stroke="url(#ink)" d="M-22 301Q-8 321 52 315M68 313C154 303 269 255 313 195M19 323C121 338 249 277 291 235"/></g>'+
                at("gleam",78,232,1.4)+at("gleam",96,198,.45)+at("gleam",97,265,.35)+
                at("gleam",112,122,.7)+at("gleam",83,367,.9)+at("gleam",272,269,.5)+at("gleam",221,414,.67);
            break;
        }
        case "sakura":
            // Delicate notches in the petals, a second ring of stamens and
            // dry-brush taper on the branches of a flowering cherry tree.
            defs='<path id="petal" d="M0 0C-14-7-20-25-5-33L0-28 5-33C21-23 13-7 0 0Z"/>'+
                '<g id="blossom" fill="url(#ink)" stroke="'+glow+'" fill-opacity=".41" stroke-width="1.2">'+
                repeat(5,'<use href="#petal"/><path d="M0 0L-3-14M0 0L4-10" fill="none"/><circle cx="-3" cy="-14" r="1.5"/><circle cx="4" cy="-10" r="1.2"/>')+
                '<circle r="4" fill="'+gilt+'" fill-opacity="1" stroke="none"/></g>';
            plate='<g fill="url(#ink)" opacity=".76">'+
                '<path d="M-8 307Q48 264 63 225L98 201Q102 186 121 167Q107 188 104 205L70 230Q55 270-8 322Z"/>'+
                '<path d="M33 274Q72 279 122 248L158 247Q178 242 199 213Q179 246 159 250L121 252Q86 277 25 282Z"/>'+
                '<path d="M-6 183Q43 195 69 231Q36 199-6 189M96 204Q148 193 192 157Q151 198 99 208M151 250Q175 252 202 265Q164 253 145 253Z"/>'+
                '<path d="M51 213Q41 191 57 170Q62 195 51 213M160 176Q166 154 186 147Q176 168 160 176M194 217Q207 200 227 202Q211 216 194 217"/></g>'+
                '<g stroke="url(#ink)" stroke-width=".9" fill="none" opacity=".52">'+
                '<path d="M-12 387Q44 462 177 352T308 271M-16 411Q103 466 232 299M-5 112C77 65 182 92 199 167"/>'+
                '<circle cx="57" cy="244" r="151" stroke-dasharray="91 16 2 6 78 124 21 14"/></g>'+
                at("blossom",119,163,.88,-14)+at("blossom",71,220,1.14,9)+at("blossom",29,183,.63,40)+
                at("blossom",110,247,.53,31)+at("blossom",194,218,.71,19)+at("blossom",155,248,.48,-17)+
                at("blossom",49,284,.65,-10)+at("blossom",18,318,.79,0,.74)+
                '<g fill="'+glow+'">'+at("petal",203,136,.49,36)+at("petal",199,262,.47,108)+
                at("petal",155,338,.58,117)+at("petal",248,297,.46,35)+at("petal",56,400,.51,100)+
                at("petal",115,443,.32,-57)+at("petal",135,288,.33,-41)+at("petal",9,118,.37,80)+'</g>'+
                at("gleam",84,103,.59)+at("gleam",227,189,.45)+at("gleam",87,375,.56);
            break;
        case "ripple":
            // Paper boat and its broken reflection. Offset ellipses share
            // one perspective plane; each drop lands on its own disturbance.
            defs='<g id="rings" fill="none" stroke="url(#ink)">'+
                '<ellipse rx="28" ry="5" stroke-width="1.8"/><ellipse rx="49" ry="9.5" stroke-width="1.2" opacity=".83"/>'+
                '<ellipse rx="75" ry="15" opacity=".57" stroke-dasharray="108 19 45 17"/></g>'+
                '<path id="drop" fill="'+glow+'" stroke="'+gilt+'" fill-opacity=".45" d="M0-19Q14 2 0 3Q-13 2 0-19ZM-3-6Q-4-1 0 0"/>';
            plate='<g stroke="url(#ink)" stroke-linecap="round" fill="none" stroke-width="1.1">'+
                '<path d="M-12 396Q146 352 317 352M-8 406Q128 365 290 368M-23 273Q108 261 254 278" opacity=".31"/>'+
                '<path d="M17 142l-27 56M52 88l-20 41M23 169l-8 15M104 65L72 129M63 154l-25 50M142 80l-28 55M120 165l-12 23M179 87l-14 29M208 75l-54 108M219 111l-35 70M252 151l-23 47M278 169l-54 108" opacity=".47"/>'+
                '<circle cx="82" cy="190" r="92" stroke-dasharray="127 9 1 5 16 180 241" opacity=".6"/>'+
                '<path d="M26 164Q111 100 165 177M31 153Q109 97 154 159" opacity=".31"/></g>'+
                at("rings",86,304,1.68)+at("rings",193,248,.76)+at("rings",191,403,.94)+at("rings",35,444,.75)+
                '<g stroke="url(#ink)" stroke-width="1.8" stroke-linejoin="round" fill="'+iris+'" fill-opacity=".4">'+
                '<path d="M16 273L54 304H124L162 266L89 282Z"/><path d="M48 277L89 231L127 274L89 282Z"/>'+
                '<path d="M89 231V282L54 304M89 282L124 304" fill="none"/><path fill="'+gilt+'" d="M89 231V282L127 274Z"/></g>'+
                '<path d="M60 310H119M53 315H122M69 321H110M72 327H100M85 332H96" stroke="'+glow+'" stroke-width="2" opacity=".56"/>'+
                at("drop",193,220,1.23)+at("drop",191,391,.96)+at("drop",35,422,.72)+at("drop",106,170,.68)+
                at("gleam",134,195,.7)+at("gleam",246,287,.53)+at("gleam",54,392,.48);
            break;
        case "leaf":
            // A folded letter with an autumn seal and two fine postmarks.
            defs='<g id="maple" stroke="url(#ink)" stroke-linejoin="round">'+
                '<path fill="'+iris+'" fill-opacity=".48" stroke-width="1.2" d="M0 4L-21 12L-16 4L-37-4L-29-7L-36-20L-22-15L-19-21L-10-8L-16-34L-7-28L0-50L7-28L16-34L10-8L19-21L22-15L36-20L29-7L37-4L16 4L21 12Z"/>'+
                '<path d="M0 24V-40M0 2L-26-14M0 2L26-14M0-4L-10-24M0-4L10-24" fill="none" stroke="'+gilt+'" stroke-width="1.5"/></g>';
            plate='<g fill="none" stroke="url(#ink)">'+
                '<path d="M-8 65Q252 82 160 196T-7 393M-18 81Q192 83 185 164C174 244-6 271 52 401Q93 484 282 345" stroke-width=".9" opacity=".57"/>'+
                '<path d="M-20 85C182 65 200 186 124 220S-63 371 78 403Q174 421 257 360" stroke-dasharray="3 6" opacity=".72"/>'+
                '<g transform="translate(93 297) rotate(-13)" stroke-width="1.5" stroke-linecap="round">'+
                '<rect x="-64" y="-42" width="128" height="82" rx="4" fill="'+iris+'" fill-opacity=".14"/>'+
                '<path d="M-62-39L0 7L62-39M-61 38L-16-5M16-5L61 38M-58-35L0-78L58-35"/>'+
                '<path d="M-53-33L-53-58H53V-33L0 7Z" fill="'+glow+'" fill-opacity=".32"/>'+
                '<path d="M-42-45H8M-42-37H27M-33-29H1" opacity=".77"/>'+
                '<circle r="11" cy="6" fill="'+glow+'" fill-opacity=".78"/><circle r="8" cy="6" stroke="'+gilt+'"/></g>'+
                '<g transform="translate(174 176) rotate(11)" opacity=".72">'+
                '<circle r="31"/><circle r="25" stroke-dasharray="7 3"/><path d="M24-9C47-21 73 0 92-14M26-2C51-14 75 7 96-8M24 6C48-6 77 15 95 0"/></g></g>'+
                at("maple",173,181,.44,19)+at("maple",68,181,.97,-32)+at("maple",212,288,.62,55)+
                at("maple",158,399,.85,105)+at("maple",35,430,.56,-40)+at("maple",117,98,.35,137)+
                at("gleam",110,204,.64)+at("gleam",224,365,.54)+at("gleam",89,447,.55);
            break;
        case "crystal":
            defs='<g id="ice" stroke="url(#ink)" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" fill="none">'+
                repeat(6,'<path d="M0 0V-77M-12-63L0-49L12-63M-8-72L0-63L8-72M-19-44L0-35L19-44M0-53L-7-42L0-33L7-42Z"/>'+
                    '<path d="M0-11L-13-22L0-31L13-22Z" fill="'+glow+'" fill-opacity=".27"/><circle cy="-80" r="2.6" fill="'+gilt+'"/>')+
                '<path d="M0-11L10-6V6L0 11L-10 6V-6Z" fill="'+gilt+'" stroke="none"/></g>';
            plate='<g fill="none" stroke="url(#ink)" opacity=".65">'+
                '<path d="M-27 331L90 399L231 317V154L90 73L-26 139M22 122L90 84L222 160V314L145 359"/>'+
                '<path d="M-13 320L90 381L215 310V166L90 93L-27 161" stroke-dasharray="2 5"/>'+
                '<path d="M-19 439L44 375L105 445L153 410L180 431L242 384L300 429M-21 465L56 413L136 469L219 404L304 450"/>'+
                '<path d="M-26 451Q94 400 223 466M0 490Q128 414 276 474M-23 470Q58 428 160 449" opacity=".66"/>'+
                '<circle cx="90" cy="236" r="94" stroke-dasharray="52 12 9 4 161 1"/><circle cx="90" cy="236" r="101" stroke-dasharray="2 7"/></g>'+
                at("ice",90,236,1.09)+at("ice",226,131,.3,15)+at("ice",178,358,.39,-11)+at("ice",48,105,.22,-18)+
                at("gleam",126,121,.82)+at("gleam",249,275,.61)+at("gleam",37,352,.78)+at("gleam",104,411,.42)+
                '<g fill="'+gilt+'"><circle cx="189" cy="78" r="2"/><circle cx="256" cy="205" r="2.2"/>'+
                '<circle cx="262" cy="352" r="1.7"/><circle cx="156" cy="386" r="1.6"/><circle cx="58" cy="72" r="1.7"/></g>';
            break;
        case "voyage":
            // A lateen cutter, tapered swells and three gulls. Leave the
            // right third open so the margin fades towards the text column.
            defs='<path id="gull" fill="url(#ink)" d="M-25-6Q-9-8 0 1Q8-8 22-7Q7-4 0 6Q-7-3-25-6Z"/>'+
                '<path id="wave" d="M-20 1Q43-18 115 0T272-4Q196 20 110 3T-20 1" fill="url(#ink)"/>';
            plate='<g stroke="url(#ink)" fill="none" stroke-width="1.2">'+
                '<path d="M-16 215Q34 187 65 207L126 208L201 199L269 209M167 232H291M187 241H260M4 243H24" opacity=".47"/>'+
                '<path d="M111 188A66 66 0 1 1 203 218" stroke-dasharray="195 9 2 7" opacity=".78"/>'+
                '<path d="M106 170A75 75 0 1 1 226 208" stroke-dasharray="15 5 1 5" opacity=".52"/>'+
                '<path d="M136 170H219M139 177H204M147 184H183" opacity=".45"/>'+
                '<path d="M-30 120Q62 74 122 95T280 83M-10 132Q39 100 97 106" opacity=".48"/></g>'+
                '<g fill="url(#ink)" stroke="url(#ink)" stroke-linejoin="round">'+
                '<path d="M23 279Q100 292 193 269L165 295Q108 308 48 299Z" fill-opacity=".52" stroke-width="2"/>'+
                '<path d="M36 266Q75 247 107 155V273Q73 260 36 266Z" fill-opacity=".38" stroke-width="1.8"/>'+
                '<path d="M116 174Q162 219 179 257Q150 250 116 273Z" fill-opacity=".22" stroke-width="1.8"/>'+
                '<path d="M110 134L74 145L110 151Z" fill="'+gilt+'" stroke="none"/></g>'+
                '<path d="M112 133V282M191 270L113 161M52 291Q98 300 172 284M49 260Q79 239 102 188" fill="none" stroke="'+glow+'" stroke-width="1.4"/>'+
                '<path d="M79 260H107V209Q102 238 79 260M116 174V194Q151 217 179 257Q161 215 116 174" fill="'+glow+'" opacity=".58"/>'+
                at("wave",0,306,1,-2,.88)+at("wave",-30,319,.8,2,.56)+at("wave",73,336,.8,-2,.63)+
                at("wave",-16,379,1,1,.42)+at("wave",62,417,.63,-4,.48)+
                '<path d="M56 348H108M25 354H76M177 390H214M167 397H191" stroke="'+iris+'" stroke-width="1.6"/>'+
                at("gull",62,119,.84,-12)+at("gull",29,160,.52,14)+at("gull",193,120,.65,-16)+
                at("gleam",42,222,.6)+at("gleam",207,278,.8)+at("gleam",115,394,.86)+at("gleam",57,425,.5);
            break;
        case "radio":
            // Circumaural headphones, vernier scale, waveform and coiled lead.
            defs='<g id="cup" stroke="url(#ink)" stroke-width="1.8" stroke-linejoin="round">'+
                '<path d="M-12-21Q-42-9-38 12Q-35 32-12 32Z" fill="'+iris+'" fill-opacity=".36"/>'+
                '<rect x="-18" y="-34" width="25" height="72" rx="11" fill="'+glow+'" fill-opacity=".23"/>'+
                '<path d="M-10-30V34M1-23V24M-34-2H-22M-33 5H-22M-32 12H-22" fill="none"/>'+
                '<path d="M-28-19V-47H-20V-24" fill="'+glow+'" fill-opacity=".5"/></g>'+
                '<path id="pulse" d="M-36 0H-21L-15-9L-10 12L-1-28L6 28L13-11L20 6L24 0H36" fill="none" stroke="'+gilt+'" stroke-width="2.2" stroke-linejoin="round"/>';
            plate='<g transform="translate(111 235)" stroke="url(#ink)" fill="none">'+
                '<circle r="134" stroke-dasharray="141 13 2 12 83 52 228 64 89 32 29 97" opacity=".5"/>'+
                '<circle r="125" stroke-dasharray="2 6" opacity=".53" stroke-width="1.8"/>'+
                '<g opacity=".54">'+repeat(24,'<path d="M0-115V-123" stroke-width="1.4"/>')+'</g>'+
                '<g transform="rotate(-13)">'+
                '<path d="M-82-10V-21A82 82 0 0 1 82-21V-10L74-11V-21A74 74 0 0 0-74-21V-11Z" stroke-width="1.8" fill="'+glow+'" fill-opacity=".37"/>'+
                '<path d="M-56-75Q0-118 56-75L53-66Q0-104-53-66Z" stroke-width="1.7" fill="'+iris+'" fill-opacity=".7"/>'+
                '<path d="M-90-19Q-93-6-87 18M90-19Q93-6 87 18M-38-90Q-6-106 24-95" opacity=".87"/>'+
                '<use href="#cup" transform="translate(-55 26) rotate(-12)"/>'+
                '<use href="#cup" transform="translate(55 26) scale(-1 1) rotate(-12)"/>'+
                '<path d="M65 60C69 121-51 67-31 141C-19 182 85 148 53 122C20 96-7 185 128 218" stroke-width="2"/>'+
                '<path d="M113 211L140 222L137 230L110 219ZM139 226L157 233" stroke-width="2" fill="'+glow+'" fill-opacity=".6"/>'+
                '</g></g>'+at("pulse",112,240,1.15)+
                '<g stroke="url(#ink)" stroke-linecap="round" fill="none">'+
                '<path d="M-18 410H49L54 403L60 419L67 396L73 426L80 400L85 415L91 410H129M193 410H279" opacity=".8" stroke-width="1.8"/>'+
                '<path d="M14 430H52M61 430H93M206 430H239M248 430H268M-6 79H87M96 79H148" stroke-dasharray="1 5" stroke-width="2"/>'+
                '<path d="M181 139Q222 164 224 207M193 133Q233 158 237 200" stroke-width="1.5"/></g>'+
                at("gleam",184,86,.7)+at("gleam",25,336,.84)+at("gleam",244,284,.9)+at("gleam",92,441,.6);
            break;
        case "luna":
            // A tiny shuttle arcs around a ringed world. The front and rear
            // rings have separate paths to keep the sphere legible.
            defs='<g id="shuttle" stroke="url(#ink)" stroke-width="2.1" stroke-linejoin="round">'+
                '<path d="M-13 4L-28 18V32L-9 23M13 4L28 18V32L9 23" fill="'+iris+'" fill-opacity=".61"/>'+
                '<path d="M0-43Q-24-18-11 24H11Q24-18 0-43Z" fill="'+glow+'" fill-opacity=".32"/>'+
                '<path d="M-10-28H10M-12 16H12M-6 29Q-7 36 0 48Q7 36 6 29Z" fill="'+gilt+'" fill-opacity=".7"/>'+
                '<circle r="6.5" cy="-9" fill="'+gilt+'" fill-opacity=".72"/></g>';
            plate='<g fill="none" stroke="url(#ink)" stroke-width="1.25">'+
                '<path d="M-34 408C204 485 323 217 146 126Q70 89-17 140" stroke-dasharray="4 7" opacity=".76"/>'+
                '<path d="M-11 393C138 452 250 306 229 207M39 459C155 456 239 389 263 315" opacity=".63"/>'+
                '<g transform="translate(103 253) rotate(-22)">'+
                '<path d="M-73-25C-165-20-165 19-73 27M73-25C165-20 165 20 73 27" opacity=".85"/>'+
                '<circle r="77" fill="'+iris+'" fill-opacity=".16" stroke-width="1.9"/>'+
                '<path d="M-43-64Q-16-38 40-65M-55-53Q-1-25 53-55M-72-27Q-15 9 71-26M-74-20Q-15 14 73-17M-63 43Q0 67 63 43" opacity=".87"/>'+
                '<path d="M-72-27Q-15 9 71-26L61-46Q-12-10-62-46ZM-63 43Q0 67 63 43Q0 99-63 43Z" fill="url(#ink)" fill-opacity=".33" stroke="none"/>'+
                '<path d="M-126 10Q0 50 126 10Q8 67-126 10Z" stroke-width="1.9" fill="'+gilt+'" fill-opacity=".47"/>'+
                '<path d="M-66-42A78 78 0 0 1 25-74" stroke="'+gilt+'" stroke-width="2.2"/></g>'+
                '<path d="M39 82A24 24 0 1 0 74 104A26 26 0 0 1 39 82Z" fill="'+glow+'" fill-opacity=".4"/>'+
                '<path d="M200 181L178 202M214 173L205 182M230 103L245 88M181 408L196 393M200 418L209 409"/>'+
                '<circle cx="246" cy="317" r="10" fill="'+glow+'" fill-opacity=".5"/>'+
                '<circle cx="59" cy="416" r="5" fill="'+gilt+'" fill-opacity=".61"/></g>'+
                at("shuttle",218,145,.86,35)+at("gleam",127,97,.87)+at("gleam",145,378,1.1)+
                at("gleam",249,245,.9)+at("gleam",69,361,.68)+at("gleam",17,192,.69)+at("gleam",213,441,.6);
            break;
        case "soda":
            // Float glass with an elliptical rim and a cherry on the scoop.
            defs='<g id="mint" stroke="url(#ink)" stroke-linejoin="round" stroke-width="1.6">'+
                '<path d="M0 0Q-33-17-2-52Q30-24 0 0" fill="'+iris+'" fill-opacity=".38"/>'+
                '<path d="M0 0L-2-46M-1-14L-11-23M-1-21L9-31M-1-30L-8-36" fill="none"/></g>'+
                '<g id="bubble" stroke="url(#ink)" fill="'+glow+'" fill-opacity=".11">'+
                '<circle r="14" stroke-width="1.4"/><path d="M-9-4Q-8-7-4-8" stroke="'+gilt+'" stroke-linecap="round" stroke-width="3"/></g>';
            plate='<g stroke="url(#ink)" fill="none" stroke-width="1.5" stroke-linejoin="round">'+
                '<path d="M-16 430Q111 390 313 436M-12 441Q125 406 264 433" opacity=".43"/>'+
                '<ellipse cx="110" cy="393" rx="100" ry="14" opacity=".57"/>'+
                '<ellipse cx="110" cy="393" rx="83" ry="10" stroke-dasharray="2 6"/>'+
                '<path d="M146 234L167 125L209 98L214 106L176 131L155 238Z" fill="'+glow+'" fill-opacity=".45"/>'+
                '<path d="M167 135L173 142M165 149L171 156M162 164L169 171M160 178L166 185" stroke-width="3"/>'+
                '<path d="M43 205Q110 190 177 205M43 205L61 316Q68 343 102 347L101 376Q100 383 71 389Q60 399 110 399Q160 399 149 389Q120 383 119 376L118 347Q152 343 159 316L177 205" fill="'+iris+'" fill-opacity=".13" stroke-width="2"/>'+
                '<path d="M49 229Q79 221 104 230T172 227L159 316Q153 343 109 346Q67 343 61 316Z" fill="url(#ink)" fill-opacity=".29"/>'+
                '<path d="M58 241L74 319Q77 327 88 330M146 306L155 247M109 361V380M58 214Q111 223 159 215" stroke="'+gilt+'" stroke-width="2.5"/>'+
                '<path d="M62 205Q58 158 99 154Q147 147 156 204Q152 215 138 205Q128 215 117 208Q111 238 99 225L96 209Q86 217 80 207Q68 215 62 205" fill="'+glow+'" fill-opacity=".43"/>'+
                '<path d="M73 186Q76 172 95 168M88 253L104 242L118 263L99 274ZM115 281L139 288L130 308L108 299Z"/>'+
                '<circle cx="111" cy="141" r="15" fill="'+gilt+'" fill-opacity=".66"/>'+
                '<path d="M109 135Q103 112 126 92M46 204Q110 219 175 205" stroke-width="2"/></g>'+
                at("mint",72,164,1.17,-44)+at("mint",73,163,.85,4)+
                at("bubble",186,273,.92)+at("bubble",212,219,.48)+at("bubble",244,134,1.2)+at("bubble",26,310,.64)+
                at("bubble",42,97,.42)+at("bubble",135,248,.47)+at("bubble",86,289,.35)+at("bubble",106,325,.29)+
                at("gleam",212,169,1.1)+at("gleam",24,252,.92)+at("gleam",191,365,.81)+at("gleam",169,81,.63);
            break;
        case "koi":
            // A curved carp with overlapping scales and a divided tail,
            // swimming under a halftone sun and through two sets of ripples.
            defs='<g id="wake" fill="none" stroke="url(#ink)">'+
                '<ellipse rx="62" ry="11" stroke-dasharray="68 6 19 16" stroke-width="1.75"/>'+
                '<ellipse rx="86" ry="16" opacity=".72"/><ellipse rx="100" ry="20" stroke-dasharray="3 5" opacity=".51"/></g>'+
                '<g id="scale" fill="none" stroke="'+glow+'" stroke-width="1.55" stroke-linecap="round">'+
                '<path d="M0 0Q-8 13 7 14M15-3Q7 10 22 11M30-6Q22 7 37 8"/></g>';
            plate='<g stroke="url(#ink)" fill="none">'+
                '<circle cx="126" cy="169" r="94" stroke-width="1.4" fill="url(#ink)" fill-opacity=".18"/>'+
                '<circle cx="126" cy="169" r="105" stroke-dasharray="79 10 1 8" opacity=".72"/>'+
                '<path d="M48 117H204M40 129H189M35 142H177M32 156H156M-5 172H103M-10 182H76" opacity=".5" stroke-width="1.6"/>'+
                '<path d="M-6 354Q67 331 169 341T286 332M-6 365Q52 342 163 352M120 427Q194 393 288 414" opacity=".62"/></g>'+
                at("wake",169,337,.9)+at("wake",29,416,.76)+
                '<g stroke="url(#ink)" fill="url(#ink)" stroke-width="1.8" stroke-linejoin="round">'+
                '<path d="M78 323C74 258 123 268 162 232Q198 201 193 153Q187 130 171 140C123 168 47 213 69 325Z" fill-opacity=".31"/>'+
                '<path d="M118 177Q78 178 48 218Q75 203 69 246M130 190Q114 139 80 145Q100 161 98 204M155 240Q163 280 120 290Q132 269 126 250" fill-opacity=".48"/>'+
                '<path d="M70 307Q76 333 37 343Q6 353 14 391Q32 365 64 366Q101 393 145 366Q106 364 93 333L77 306Z" fill-opacity=".43"/>'+
                '<path d="M69 329Q67 350 25 366M78 325Q84 360 121 369M74 333L66 359M151 246L136 274M110 186L97 159M79 209L65 212" fill="none"/>'+
                '<path d="M150 154Q137 212 189 195M135 164Q127 218 183 209M79 286Q71 197 169 144" fill="none"/>'+
                '<circle cx="168" cy="157" r="5.4" fill="'+gilt+'"/><circle cx="168" cy="157" r="2.2" fill="'+iris+'"/>'+
                '<path d="M193 154Q231 177 240 150M185 140Q210 109 232 120" fill="none"/></g>'+
                at("scale",134,184,1.02,49)+at("scale",124,195,1.09,49)+at("scale",114,210,1.16,49)+
                at("scale",101,224,1,49)+at("scale",96,241,.78,49)+at("scale",87,255,.62,49)+
                at("gleam",43,288,.82)+at("gleam",222,265,.92)+at("gleam",76,97,.75)+at("gleam",191,422,1.03);
            break;
        case "kite":
            // A swallow kite. The eyelets, paper ribs, forked tails and
            // trailing knots follow the same tilt as the supporting spar.
            defs='<g id="bow" stroke="url(#ink)" fill="'+glow+'" fill-opacity=".5" stroke-linejoin="round" stroke-width="1.4">'+
                '<path d="M-17-10L0 0L-16 10Q-10-1-17-10ZM18-9L0 0L16 11Q11 3 18-9Z"/><circle r="3.7" fill="'+gilt+'"/></g>'+
                '<path id="cloud" d="M-51 8Q-42-7-26 0Q-7-40 19-7Q36-12 42 8H-51ZM-32 15H56" stroke="url(#ink)" stroke-width="1.45" fill="none"/>';
            plate='<g stroke="url(#ink)" stroke-width="1.5" fill="none">'+
                '<path d="M-19 262C23 347 208 282 264 178M-31 287Q105 407 289 184M-14 396Q97 431 256 321" opacity=".57"/>'+
                '<path d="M-24 425Q101 450 248 349M184 114L247 80M246 109L276 88" stroke-dasharray="5 7"/>'+
                '<g transform="translate(125 192) rotate(17)" stroke-linejoin="round">'+
                '<path d="M0-89Q9-75 18-49Q59-57 106-37Q77 18 26 30L45 105Q15 84 0 60Q-15 84-45 105L-26 30Q-77 18-106-37Q-59-57-18-49Q-9-75 0-89Z" fill="url(#ink)" fill-opacity=".28" stroke-width="2"/>'+
                '<path d="M-99-34Q-32-27-10 4Q-54-21-80-12ZM99-34Q32-27 10 4Q54-21 80-12ZM-27 30L0 6L27 30L0 60Z" fill="'+glow+'" fill-opacity=".52"/>'+
                '<path d="M-106-37Q0-53 106-37M-106-37L0 6L106-37M0-89V60M-21-48Q-36 4-22 37M21-48Q36 4 22 37M-39 96L0 6L39 96"/>'+
                '<path d="M-13-43Q0-20 13-43Q0-6-13-43" fill="'+gilt+'"/>'+
                '<circle cx="-48" cy="-3" r="9"/><circle cx="48" cy="-3" r="9"/>'+
                '<circle cx="-48" cy="-3" r="3" fill="'+gilt+'"/><circle cx="48" cy="-3" r="3" fill="'+gilt+'"/></g>'+
                '<path d="M51 279C114 329 179 253 190 355Q201 440 68 439M137 305C170 349 27 359 51 407Q67 438 7 463" stroke-width="2.1"/></g>'+
                at("bow",83,296,.78,23)+at("bow",184,329,.8,-21)+at("bow",180,397,1.04,37)+at("bow",94,437,.72,75)+
                at("bow",120,340,.85,26)+at("bow",52,407,.72,-12)+
                at("cloud",56,84,.8)+at("cloud",254,295,.61)+at("gleam",134,81,.86)+at("gleam",235,344,.71)+at("gleam",28,344,.88);
            break;
        case "paper":
            defs='<g id="plane" stroke="url(#ink)" stroke-width="2" stroke-linejoin="round">'+
                '<path d="M-112-17L98-93L51 58L-21 23L-62 60L-55 9Z" fill="'+iris+'" fill-opacity=".15"/>'+
                '<path d="M-55 9L98-93L-35 17L-62 60Z" fill="'+glow+'" fill-opacity=".54"/>'+
                '<path d="M-35 17L51 58L98-93Z" fill="url(#ink)" fill-opacity=".32"/>'+
                '<path d="M-62 60L-36 17L-21 23Z" fill="'+gilt+'" fill-opacity=".61"/>'+
                '<path d="M-83-16L3-47M43 39L59-12" stroke="'+gilt+'" fill="none"/></g>';
            plate='<g stroke="url(#ink)" fill="none" stroke-width="1.5">'+
                '<path d="M-19 228L51 191M238 124L291 88M242 142L277 118M31 289L55 270M15 291L39 272M20 209L45 196"/>'+
                '<path d="M-20 358C56 471 202 474 232 377C262 274 147 285 139 341C126 439 299 393 264 225" opacity=".58"/>'+
                '<path d="M66 260C-63 339 146 487 205 365C238 297 128 297 147 366C156 411 239 420 289 362" stroke-dasharray="8 7" stroke-width="2"/>'+
                '<circle cx="254" cy="230" r="15"/><circle cx="254" cy="230" r="7" fill="'+glow+'" fill-opacity=".74"/>'+
                '<path d="M-11 149C21 185 49 100 71 95C96 90 59 157 37 108Q25 75 49 51" stroke-dasharray="5 5"/></g>'+
                at("plane",122,203,.95,3)+at("plane",33,363,.3,-19)+at("plane",131,92,.28,39)+
                at("gleam",84,135,.89)+at("gleam",105,306,.98)+at("gleam",243,314,.7)+at("gleam",86,440,.76);
            break;
        default:return skyChart(iris,glow,gilt,strength);
        }
        const svg='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 330 540"><defs>'+sky+gleam+defs+
            '</defs><g opacity="'+opacity+'">'+plate+'</g></svg>';
        lastPlate=stamp;
        return lastPlateURL='url("data:image/svg+xml,'+encodeURIComponent(svg)+'")';
    }
