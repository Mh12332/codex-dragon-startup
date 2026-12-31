async (settings) => {
    const key = "__codexDragonWallpaper";
    const revision=46;
    const previous=globalThis[key];
    if(previous){
        if(previous.revision>=revision)return previous.set(settings);
        // A restarted tray can attach to a still-open isolated world. Retire
        // the legacy layers before installing this version's scoped styles.
        await previous.set({mode:"off",chat:{enabled:false},sidebar:{enabled:false}});
        if(globalThis[key]!==previous)return globalThis[key].set(settings);
        for(const node of document.querySelectorAll("style#dragon-chat-wallpaper-css")){
            if(node.textContent.includes("[data-dragon-chat-host]") &&
               node.textContent.includes(".dragon-wallpaper-layer"))node.remove();
        }
    }

    const attributes = {
        host: "data-dragon-chat-host",
        positioned: "data-dragon-chat-positioned",
        clear: "data-dragon-chat-clear",
        scrolled: "data-dragon-under-header",
        nativeShade: "data-dragon-native-shade",
        image: "data-dragon-chat-image",
        sidebar: "data-dragon-sidebar-host",
        composer: "data-dragon-composer",
        home: "data-dragon-home",
        messages: "data-dragon-messages",
        navigation: "data-dragon-navigation",
        railInk: "data-dragon-rail-ink",
        utilityInk: "data-dragon-utility-ink",
        codeSheet: "data-dragon-code-sheet",
        sidebarClear: "data-dragon-sidebar-clear",
        floating: "data-dragon-floating-sidebar",
        shared: "data-dragon-wallpaper-shared"
    };
    const workspaceScopes = [attributes.home, attributes.composer, attributes.messages, attributes.navigation];
    const protectedArea = [
        '[role="dialog"]', 'dialog', '[role="menu"]', '[role="alert"]',
        '.monaco-editor', '.cm-editor', '.xterm', '[data-terminal]',
        '[data-diff-view]', '[data-diff]', '[data-app-shell-trailing-sidebar]',
        '[data-mcp-app-scroll-host]:not(.thread-scroll-container)'
    ].join(',');
    const transcript = '.thread-scroll-container[data-mcp-app-scroll-host], .thread-scroll-container';
    const composer = '[class*="ComposerLayoutRoot"], [data-composer-surface-variant], .composer-surface-chrome';
    const sidebarNavigation = '.sidebar-navigation, [data-sidebar-navigation-root]';
    const dockParts = `${sidebarNavigation}, [data-app-navigation-rail], [class~="group/sidebar-rail"]`;
    const explicitFlyout = "aside[data-app-shell-floating-left-panel]";
    const dotPage = /^\/(?:explore\/)?dots(?:[/?#]|$)/i;
    const dotContent = [
        '[data-orbit-profile-trigger]', '[data-orbit-profile]',
        '[data-orbit-message-parts]', '[data-orbit-thread-only="true"]'
    ].join(',');
    const nativeShade = [
        '[data-app-shell-fade][aria-hidden="true"]',
        'div[aria-hidden="true"][class*="bg-[image:var(--app-shell-content-fade"]',
        'div[aria-hidden="true"]:is([class*="background-"][class*="pointer-events-none"], [class*="from-surface"][class*="pointer-events-none"])',
        'div[aria-hidden="true"].background-uNUrfY'
    ].join(',');
    const style = document.createElement("style");
    // Scope the decoration to recognized panes. Never annotate individual
    // turns or walk their text as tokens arrive. The scope limits also fence
    // off embedded tools, editors, popovers and interactive rendering surfaces.
    const panelLimit = `${protectedArea}, [role="tooltip"], [role="listbox"], [role="menuitemcheckbox"],
        [role="alertdialog"], [popover], [data-radix-popper-content-wrapper], [data-testid="diff-view"],
        [data-diff-viewer], [data-orbit-message-parts], [data-mcp-app-root], [data-dragon-floating-sidebar] [role=menu]`;
    style.id = "dragon-chat-wallpaper-css";
    style.textContent = String.raw`
        [data-dragon-chat-host] { isolation: isolate !important; }
        [data-dragon-chat-positioned] { position: relative !important; }
        [data-dragon-wallpaper-shared] {
            background-color: var(--color-surface, Canvas) !important;
        }
        /* Keep native spacing and controls; suppress their separate presentation layers. */
        [data-dragon-chat-clear],
        [data-dragon-chat-host] [class*="footer-"]:has(> [data-thread-scroll-footer="true"]),
        [data-dragon-chat-host] [data-thread-scroll-footer="true"]::before,
        [data-dragon-chat-host] [data-thread-scroll-footer="true"]::after {
            background-color: transparent !important;
            background-image: none !important;
        }
        /* The scroll layout paints a second, inset background on the footer's outer wrapper. */
        [data-dragon-chat-host] [class*="footer-"]:has(> [data-thread-scroll-footer="true"] [data-thread-composer-backdrop] [data-composer-body])::before,
        [data-dragon-chat-host] [class*="footer-"]:has(> [data-thread-scroll-footer="true"] [data-thread-composer-backdrop] [data-composer-body])::after {
            content: none !important;
        }
        /* Fade only the scrolled messages beneath an overlapping title. */
        [data-dragon-under-header] {
            --dragon-cover-depth: calc(var(--dragon-title-height, var(--app-shell-header-height, var(--height-toolbar, 46px))) - var(--dragon-thread-offset, 0px));
            mask-image: linear-gradient(to bottom, transparent max(0px, var(--dragon-cover-depth)), black max(16px, calc(var(--dragon-cover-depth) + 16px))) !important;
        }
        [data-dragon-native-shade] {
            opacity: 0 !important;
            visibility: hidden !important;
            transition: none !important;
        }
        [data-dragon-sidebar-host] {
            --app-shell-sidebar-docked-background: transparent !important;
            isolation: isolate !important;
        }
        [data-dragon-floating-sidebar] {
            background-color: var(--color-surface, Canvas) !important;
            background-image: none !important;
            --app-shell-sidebar-docked-background: transparent !important;
        }
        @supports (backdrop-filter: blur(1px)) {
            @media (prefers-reduced-transparency: no-preference) {
                [data-dragon-floating-sidebar] {
                    background-color: color-mix(in srgb, var(--color-surface, Canvas) 91%, transparent) !important;
                    backdrop-filter: blur(26px) saturate(.86) !important;
                }
            }
        }
        [data-dragon-sidebar-clear],
        [data-dragon-floating-sidebar] :is(.sidebar-navigation, [data-sidebar-navigation-root]) {
            background-color: transparent !important;
            background-image: none !important;
        }
        .dragon-wallpaper-layer, .dragon-wallpaper-layer * { pointer-events: none !important; }
        .dragon-wallpaper-layer {
            position: absolute; inset: 0; z-index: -1;
            overflow: hidden; pointer-events: none;
            contain: strict; border-radius: inherit;
        }
        .dragon-wallpaper-top-join {
            inset: auto; z-index: 1; border-radius: 0;
        }
        .dragon-wallpaper-layer > div {
            position: absolute; inset: 0;
            background-position: center; background-repeat: no-repeat;
        }
        @media (prefers-reduced-motion: no-preference) {
            .dragon-wallpaper-layer:not([data-dragon-still]) > div:first-child { transition: opacity 160ms ease-out; }
        }
        [data-dragon-chat-image] { background-color: var(--color-surface, Canvas) !important; }
        @media (forced-colors: active), print { .dragon-wallpaper-layer { display: none !important; } }
        @media screen and (forced-colors: none) {
            .dragon-wallpaper-layer {color:var(--color-surface,Canvas);}
            [data-dragon-tone] {
                --dragon-base:var(--color-surface,Canvas);
                --dragon-ink:var(--color-text-foreground,currentColor);
                /* Keep the chosen motif and its three inks. A small amount of
                   the matching app accent is reserved for reflected light. */
                --dragon-reflection:color-mix(in srgb,var(--dragon-iris) 70%,var(--dragon-accent,var(--dragon-iris)));
                --dragon-sheen:color-mix(in srgb,var(--dragon-glow) 70%,var(--dragon-skill,var(--dragon-glow)));
                --dragon-paper:color-mix(in srgb,var(--dragon-base) 91%,var(--dragon-reflection));
                --dragon-alpha:1;
                --dragon-iris:#B7A2FF; --dragon-glow:#F7B998; --dragon-metal:#FFE3AC;
            }
            [data-dragon-tone=violet] {--dragon-iris:#B79AFF;--dragon-glow:#CEAAFF;--dragon-metal:#F2E4FF;}
            [data-dragon-tone=glacier] {--dragon-iris:#77C6FF;--dragon-glow:#4EDEDA;--dragon-metal:#B2FFF1;}
            [data-dragon-tone=rose] {--dragon-iris:#F39BCE;--dragon-glow:#FF96A4;--dragon-metal:#FFD49E;}
            [data-dragon-tone][data-dragon-day] {--dragon-iris:#7050BF;--dragon-glow:#B25483;--dragon-metal:#985921;}
            [data-dragon-tone=violet][data-dragon-day] {--dragon-iris:#7141C3;--dragon-glow:#8261C4;--dragon-metal:#603D92;}
            [data-dragon-tone=glacier][data-dragon-day] {--dragon-iris:#1E69AB;--dragon-glow:#0E8783;--dragon-metal:#046968;}
            [data-dragon-tone=rose][data-dragon-day] {--dragon-iris:#B03B7E;--dragon-glow:#BB5A4C;--dragon-metal:#90422D;}
            [data-dragon-tone=petal] {--dragon-iris:#FFAAC6;--dragon-glow:#FFA1AC;--dragon-metal:#FFE0B3;}
            [data-dragon-tone=petal][data-dragon-day] {--dragon-iris:#AD3967;--dragon-glow:#BF4B5E;--dragon-metal:#8B502B;}
            [data-dragon-tone=lagoon] {--dragon-iris:#7FE2CD;--dragon-glow:#64D7CD;--dragon-metal:#B2F8DC;}
            [data-dragon-tone=lagoon][data-dragon-day] {--dragon-iris:#146F6A;--dragon-glow:#187578;--dragon-metal:#27634C;}
            [data-dragon-tone=ember] {--dragon-iris:#FFB57F;--dragon-glow:#FFAB5F;--dragon-metal:#FFE89F;}
            [data-dragon-tone=ember][data-dragon-day] {--dragon-iris:#A9461C;--dragon-glow:#AE5731;--dragon-metal:#875511;}
            [data-dragon-tone=frost] {--dragon-iris:#AFBDFF;--dragon-glow:#99CAFF;--dragon-metal:#E0F5FF;}
            [data-dragon-tone=frost][data-dragon-day] {--dragon-iris:#4059A3;--dragon-glow:#38699F;--dragon-metal:#394F85;}
            [data-dragon-tone=duet] {--dragon-iris:#C4B1F4;--dragon-glow:#FF7054;--dragon-metal:#FFE081;}
            [data-dragon-tone=duet][data-dragon-day] {--dragon-iris:#5D419B;--dragon-glow:#B83124;--dragon-metal:#8D5014;}
            [data-dragon-tone][data-dragon-quiet] {--dragon-alpha:.45;}
            @scope ([data-dragon-messages]) to (:is(${panelLimit}, ${composer}, [contenteditable=true], [data-page-toolbar], [data-app-shell-header], [data-thread-scroll-footer])) {
                /* dragon:workspace-messages */
            }
            @scope ([data-dragon-composer]) to (:is(${panelLimit})) {
                /* dragon:workspace-composer */
            }
            /* dragon:workspace-home */
            @scope ([data-dragon-navigation]) to (:is(${panelLimit})) {
                /* dragon:workspace-sidebar */
            }
            /* dragon:workspace-motifs */
            /* dragon:workspace-finishes */
            /* The reading switches are independent of pane decoration. Even
               a plain sidebar can opt into stronger times and section labels.
               Scope down to neutral metadata, never task or error colors. */
            @scope ([data-dragon-rail-ink]) to (:is(${panelLimit}, [inert], [aria-disabled=true],
                [data-sidebar-drag-cover], [data-sidebar-thread-drag-overlay], [data-state=open], [data-tone],
                [aria-live], [aria-invalid=true], [data-error], [data-sidebar-sweep])) {
                [data-sidebar-sticky-heading]:not([role]),
                :is([data-app-action-sidebar-thread-row],[data-sidebar-cycle-item],[data-sidebar-archive-thread-id])
                  :is(small,time,[data-sidebar-timestamp]):not([role],button *,[role=status] *,[style*="color"]) {
                    color:color-mix(in srgb,var(--color-text-foreground,CanvasText) 89%,var(--color-surface,Canvas));
                    font-variant-numeric:tabular-nums;
                }
            }
            @scope ([data-dragon-utility-ink]) to (:is(${panelLimit}, [inert], [aria-disabled=true], [data-tone],
                [data-error], [aria-live], [aria-invalid=true], [data-dictation-view], [data-composer-drag-active])) {
                :scope {--dragon-prompt-ink:color-mix(in srgb,var(--color-text-foreground,CanvasText) 89%,var(--color-surface,Canvas));}
                :scope[data-composer-placement] > .context,
                [data-composer-utility-bar-scroll-area] [data-composer-navigation-target=workspace-project]:enabled:not(
                    [aria-expanded=true],[aria-pressed=true],[data-state=open],[data-composer-navigation-highlight],
                    [data-composer-dropdown-foreground=warning],:hover,:focus-visible),
                [data-composer-body] textarea::placeholder,
                [data-composer-body] [contenteditable=true][data-placeholder]:empty::before,
                [data-composer-body] [contenteditable=true] .is-editor-empty[data-placeholder]::before {
                    color:var(--dragon-prompt-ink);
                }
            }
            /* Protect the outer code mat only. Preserve native syntax, editor,
               preview, sticky header, selection and copy states. */
            @scope ([data-dragon-code-sheet]) to (:is(${panelLimit}, ${composer}, [contenteditable=true],
                [data-code-block-preview], [data-user-message-bubble], [data-oai-writing-block-surface])) {
                [data-markdown-text-style="assistant-message"] [data-code-block][data-markdown-copy="code-block"]:not(
                    [data-source-visible=false],[data-tone],[data-state],[data-error],[style*="background"],[class*="bg-"]) {
                    background-color:var(--color-surface,Canvas);
                    border-color:color-mix(in srgb,var(--color-text-foreground,CanvasText) 25%,var(--color-surface,Canvas));
                    &:not(:focus-within) {
                        box-shadow:inset 3px 0 color-mix(in srgb,var(--dragon-reflection,var(--color-text-foreground,CanvasText)) 64%,transparent),
                           0 3px 11px -7px color-mix(in srgb,var(--color-text-foreground,CanvasText) 20%,transparent);
                    }
                }
            }
            #dragon-chat-wallpaper[data-dragon-focused] > div:first-child {opacity:var(--dragon-focus-art) !important;}
        }
    `;
    // A shell that deep-clones a pane copies its decoration too. Mark only
    // this renderer's layers, so an unrelated element with the same ID survives.
    const layerOwner = Date.now().toString(36) + "-" + Math.random().toString(36).slice(2);
    function makeLayer(id) {
        const frame = document.createElement("div");
        const art = document.createElement("div");
        const wash = document.createElement("div");
        frame.id = id;
        frame.dataset.dragonWallpaperOwner = layerOwner;
        frame.className = "dragon-wallpaper-layer";
        frame.setAttribute("aria-hidden", "true");
        frame.append(art, wash);
        return { frame, art, wash };
    }
    const chat = makeLayer("dragon-chat-wallpaper");
    const sidebar = makeLayer("dragon-sidebar-wallpaper");
    const chatJoin = makeLayer("dragon-chat-wallpaper-top");
    const sideJoin = makeLayer("dragon-sidebar-wallpaper-top");
    // A shared dock samples only its visible strip from the chat decoder.
    // The independent dock owns a second decoder only while it is visible.
    let paintCount=0;
    const motion = matchMedia("(prefers-reduced-motion: reduce)");
    const forcedColors = matchMedia("(forced-colors: active)");
    const saving=()=>motion.matches || current?.workspace?.economy===true;
    const background=()=>current?.workspace?.motionPolicy==="foreground" && !document.hasFocus();
    const chatMovie={layer:chat,key:"chat"}, sideMovie={layer:sidebar,key:"sidebar"};
    const movies=[chatMovie,sideMovie];
    const coverOnly=(track=chatMovie)=>saving() || current?.workspace?.motionPolicy==="still" ||
        current?.[track.key]?.still===true || !!track.failed;
    const stillFrame=(track=chatMovie)=>coverOnly(track) || adaptive;
    const frozen=(track=chatMovie)=>stillFrame(track) || background();
    let strip,frameRequest;
    const moviePlaying=({started,video})=>!!(started && video?.isConnected && !video.paused &&
        !video.error && !video.ended && video.readyState>=2);
    // Observe task timing only while this surface can animate. There is no
    // periodic sampler. A single recovery timeout exists only while paused.
    let adaptive=false, pressureObserver, resumeTimer, paintedReduced, paintedBackground;
    const recentTasks=[];
    const supportsTiming=typeof PerformanceObserver!=="undefined" &&
        PerformanceObserver.supportedEntryTypes?.includes("longtask");
    function setAdaptive(paused) {
        if(adaptive===paused)return;
        adaptive=paused;
        if(paused)movies.forEach(releaseMovie);
        // A local UI hook for the offline demo. Desktop settings are JSON.
        if(typeof current?.onAdaptiveChange==="function")current.onAdaptiveChange(paused);
    }
    function stopPressure() {
        pressureObserver?.disconnect();
        pressureObserver=null;
        if(resumeTimer!=null)clearTimeout(resumeTimer);
        resumeTimer=null;
        recentTasks.length=0;
        setAdaptive(false);
    }
    function canAdapt(){
        return current?.workspace?.autoMotion===true && !document.hidden && !forcedColors.matches &&
            !background() && (movies.some(track=>track.layer.frame.isConnected && !coverOnly(track) &&
                !!current[track.key]?.data?.movie) || (sidebar.frame.isConnected && current.mode==="orbit" && !coverOnly()));
    }
    function observePressure(){
        if(!supportsTiming || !canAdapt()){stopPressure();return;}
        if(pressureObserver)return;
        try{
            const observer=new PerformanceObserver(batch=>{
                // A disconnected observer may still deliver a queued batch.
                if(observer!==pressureObserver || !canAdapt())return;
                const now=performance.now();
                // Never inspect attribution, origin, script names or content.
                // Clip a single stall so one expensive navigation cannot decide.
                let heavy=false;
                for(const {startTime,duration} of batch.getEntries()){
                    const end=startTime+duration;
                    if(!Number.isFinite(end) || duration<50 || end<now-4000 || end>now+1)continue;
                    heavy ||= duration>=100 || end-recentTasks.at(-1)?.end<1200;
                    recentTasks.push({end,ms:Math.min(duration,240)});
                }
                while(recentTasks.length && (recentTasks.length>80 || recentTasks[0].end<now-4000))
                    recentTasks.shift();
                if(!adaptive){
                    if(recentTasks.length<4 || recentTasks.at(-1).end-recentTasks[0].end<1200)return;
                    const budget=document.hasFocus()?640:480;
                    if(recentTasks.reduce((n,t)=>n+t.ms,0)<budget)return;
                    setAdaptive(true);
                    schedule();
                }else if(!heavy)return;
                if(resumeTimer!=null)clearTimeout(resumeTimer);
                resumeTimer=setTimeout(()=>{
                    if(observer!==pressureObserver)return;
                    resumeTimer=null;
                    recentTasks.length=0;
                    setAdaptive(false);
                    schedule();
                },8000);
            });
            observer.observe({type:"longtask"});
            pressureObserver=observer;
        }catch{
            // Some embedded hosts expose the API but prohibit observation.
            stopPressure();
        }
    }
    function motionReason(){
        if(!measured || forcedColors.matches)return "";
        if(document.hidden)return "hidden";
        const movie=measured.ChatPainted && (current.chat?.still || current.chat?.data?.movie);
        const side=measured.SidebarPainted && current.mode==="independent" &&
            (current.sidebar?.still || current.sidebar?.data?.movie);
        const animatedRail=orbit?.isConnected;
        if(!movie && !side && !animatedRail)return "static";
        if(motion.matches)return "reduced";
        if(current.workspace?.economy)return "economy";
        if((!(movie || animatedRail) || coverOnly()) && (!side || coverOnly(sideMovie))){
            if((movie && chatMovie.failed) || (side && sideMovie.failed))return "unavailable";
            return "still";
        }
        if(background())return "background";
        if(adaptive)return "adaptive";
        if(movies.some(moviePlaying))return "playing";
        if(movies.some(({video})=>video?.isConnected && !video.paused && !video.error && !video.ended))return "buffering";
        return !movie && animatedRail && orbitTimer?"playing":"";
    }
    function stopFrames() {
        if (frameRequest != null) chatMovie.video?.cancelVideoFrameCallback(frameRequest);
        frameRequest = null;
    }
    function clearStrip() {
        if (!strip) return;
        stopFrames();
        strip.canvas.remove();
        strip = null;
    }
    function drawStrip() {
        const player=chatMovie.video;
        if (!strip || !player || player.readyState < 2 || document.hidden) return;
        const { ctx, canvas, x, y, w, h } = strip;
        ctx.drawImage(player, x * player.videoWidth, y * player.videoHeight,
            w * player.videoWidth, h * player.videoHeight, 0, 0, canvas.width, canvas.height);
    }
    function nextFrame() {
        const player=chatMovie.video;
        frameRequest = null;
        if (!strip || !player || document.hidden || player.paused) return;
        drawStrip();
        frameRequest = player.requestVideoFrameCallback(nextFrame);
    }
    function updateStrip(rect, crop, units, bleed) {
        const player=chatMovie.video;
        if (!player?.requestVideoFrameCallback || !player.videoWidth || player.error) return;
        // A paired portrait can stop inside the conversation when the dock
        // is very wide. Do not schedule video frames for an empty strip.
        if (crop.duo && crop.x >= rect.right + bleed / units) { clearStrip(); return; }
        if (strip && !strip.canvas.isConnected) clearStrip();
        if (!strip) {
            const canvas = document.createElement("canvas");
            const ctx = canvas.getContext("2d");
            if (!ctx) return;
            canvas.style.cssText = "position:absolute;inset:0;width:100%;height:100%;pointer-events:none";
            sidebar.art.append(canvas);
            strip = { canvas, ctx };
        }
        const padding = bleed / units;
        const w = (rect.width + 2 * padding) / crop.width;
        const h = (rect.height + 2 * padding) / crop.height;
        const x = (rect.left - crop.x - padding) / crop.width;
        const y = (rect.top - crop.y - padding) / crop.height;
        const width = Math.ceil(Math.min(w * player.videoWidth, rect.width * devicePixelRatio + 2 * bleed));
        const height = Math.ceil(Math.min(h * player.videoHeight, rect.height * devicePixelRatio + 2 * bleed));
        if (frameRequest != null && strip.x === x && strip.y === y && strip.w === w && strip.h === h &&
            strip.canvas.width === width && strip.canvas.height === height) return;
        Object.assign(strip, { x, y, w, h });
        if (strip.canvas.width !== width) strip.canvas.width = width;
        if (strip.canvas.height !== height) strip.canvas.height = height;
        // drawImage clips source coordinates outside the video. Clear only
        // at geometry changes so a newly uncovered margin has no stale frame.
        if (x < 0 || y < 0 || x+w > 1 || y+h > 1) strip.ctx.clearRect(0,0,width,height);
        if (frameRequest == null) nextFrame();
        else drawStrip();
    }
    function releaseMovie(track) {
        const video=track.video;
        if(!video)return;
        if(track===chatMovie)clearStrip();
        track.video=track.pending=null;
        track.started=track.retried=false;
        video.onplaying=video.onwaiting=video.onerror=null;
        video.pause();
        video.removeAttribute("src");
        video.load();
        video.remove();
    }
    // Keep the poster on a rejected start. A broken independent film must
    // neither restart the thread nor turn off its animation.
    function movieFailed(track,video) {
        if(video!==track.video)return;
        track.failed=true;
        releaseMovie(track);
        schedule();
        if(track===chatMovie && typeof current.onMovieFailure==="function")current.onMovieFailure();
    }
    function playWhenVisible(track) {
        const video=track.video;
        if(!video)return;
        if(document.hidden || !track.layer.frame.isConnected || frozen(track) || forcedColors.matches){
            // Preserve the user's chat playback position, but give up the
            // auxiliary decoder as soon as it cannot contribute a frame.
            if(track===sideMovie){releaseMovie(track);return;}
            stopFrames();
            track.pending=null;
            track.started=track.retried=false;
            video.pause();
        }else if(video.paused && !video.error && !track.pending){
            // A delayed rejection must not affect a subsequent resume.
            const request=track.pending={};
            track.started=false;
            video.play().then(()=>{
                if(track.pending===request)track.pending=null;
            },error=>{
                if(track.pending!==request)return;
                track.pending=null;
                if(document.hidden || frozen(track) || forcedColors.matches || !track.layer.frame.isConnected)return;
                if(error?.name==="AbortError" && !track.retried && video.paused){
                    track.retried=true;
                    schedule();
                }else movieFailed(track,video);
            });
        }
    }
    function paintMovie(track,data,crop,rect,units,bleed) {
        if(!data.movie || stillFrame(track) || !rect.width || !rect.height){releaseMovie(track);return;}
        if(!track.video && (background() || document.hidden))return;
        if(!track.video){
            const video=track.video=document.createElement("video");
            video.muted=video.defaultMuted=video.loop=video.playsInline=true;
            video.disablePictureInPicture=video.disableRemotePlayback=true;
            video.tabIndex=-1;
            video.style.cssText="position:absolute;max-width:none;max-height:none;object-fit:fill;pointer-events:none;visibility:hidden";
            video.onplaying=()=>{
                if(track.video!==video || video.paused)return;
                track.pending=null;
                track.retried=false;
                track.started=true;
                video.style.visibility="visible";
                if(track===chatMovie && strip && frameRequest==null)nextFrame();
                schedule();
            };
            video.onwaiting=()=>{if(track.video===video)track.started=false;};
            video.onerror=()=>movieFailed(track,video);
            video.preload="none";
            video.src=data.movie;
        }
        const video=track.video;
        if(video.parentNode!==track.layer.art)track.layer.art.append(video);
        Object.assign(video.style,{
            width:crop.width*units+"px",height:crop.height*units+"px",
            left:(crop.x-rect.left)*units+bleed+"px",
            top:(crop.y-rect.top)*units+bleed+"px"
        });
        playWhenVisible(track);
    }
    document.addEventListener("visibilitychange",()=>{
        if(!document.hidden)chatMovie.failed=sideMovie.failed=false;
        else stopPressure();
        movies.forEach(playWhenVisible);
    });
    chatJoin.frame.classList.add("dragon-wallpaper-top-join");
    sideJoin.frame.classList.add("dragon-wallpaper-top-join");
    let host, current, requested, queued = 0, measured;
    const styled = new Map();
    const observedSize = new Set();
    function visible(element) {
        const rect = element?.getBoundingClientRect();
        return rect?.width > 0 && rect.height > 0 && getComputedStyle(element).visibility !== "hidden";
    }
    const findHost = element => element?.closest('[data-app-shell-main-surface="default"]') ??
        element?.closest('main, [role="main"]') ??
        element?.closest("[data-app-shell-main-content-layout]");

    // A palette is optional. Never turn its surface, text or diff swatches
    // into global CSS. The live pane always decides which pair to use.
    function appearance(day) {
        const pair=current.workspace?.tones?.[day?"light":"dark"];
        const hex=/^#[\da-f]{6}$/i;
        if(pair && hex.test(pair.accent) && hex.test(pair.skill))return pair;
    }
    function localTone(node,name,value) {
        if(node.style.getPropertyValue(name)===(value||""))return;
        if(value)node.style.setProperty(name,value);
        else node.style.removeProperty(name);
    }
    function unmark(node, attribute) {
        node.removeAttribute(attribute);
        if(workspaceScopes.includes(attribute)){
            node.style.removeProperty("--dragon-alpha");
            node.style.removeProperty("--dragon-accent");
            node.style.removeProperty("--dragon-skill");
            for(const key of ["data-dragon-tone","data-dragon-day","data-dragon-quiet","data-dragon-motif","data-dragon-pixel","data-dragon-budget","data-dragon-panorama","data-dragon-trace"])node.removeAttribute(key);
        }
        if(attribute === attributes.scrolled) {
            node.style.removeProperty("--dragon-thread-offset");
            node.style.removeProperty("--dragon-title-height");
        }
    }
    // A suspended page can be duplicated and later activated with the
    // copied attributes from an earlier configuration. Keep only attributes
    // that reconcile() still owns. Call only for a layer with our owner ID.
    function discardCopy(copy){
        const pane=copy.closest(".app-shell-left-panel") ||
            copy.closest("[data-dragon-chat-host], [data-dragon-sidebar-host]");
        copy.remove();
        if(!pane)return;
        const names=Object.values(attributes);
        const marked=names.map(name=>"["+name+"]").join(",");
        for(const node of [pane,...pane.querySelectorAll(marked)])
            for(const name of names)if(node.hasAttribute(name)&&!styled.get(name)?.has(node))unmark(node,name);
    }
    // Observe focus only while requested. No key events, draft content,
    // transcript traversal or per-character listeners are involved.
    // The setting is a percentage of the selected finish. At zero no paint
    // hooks are installed, but the user can still opt into wallpaper dimming.
    function decorFactor(studio){
        const amount=studio?.decorIntensity;
        const intensity=Number.isFinite(amount)?Math.min(100,Math.max(0,amount))*.01:1;
        return studio?.longRead===true?intensity*.65:intensity;
    }
    let focusWatch=false, focusBoxes=null;
    function syncFocus(){
        const node=document.activeElement;
        const inEditor=focusWatch && node?.matches?.('[contenteditable=true],textarea') &&
            (focusBoxes ? focusBoxes.has(node.closest(composer)) : node.closest("[data-dragon-composer]")) && !node.closest(panelLimit);
        chat.frame.toggleAttribute("data-dragon-focused",!!inEditor);
    }
    function watchFocus(enable,boxes=null){
        focusBoxes=enable&&boxes?new Set(boxes):null;
        if(focusWatch!==enable){
            focusWatch=enable;
            if(enable){
                document.addEventListener("focusin",syncFocus,true);
                document.addEventListener("focusout",syncFocus,true);
            }else{
                document.removeEventListener("focusin",syncFocus,true);
                document.removeEventListener("focusout",syncFocus,true);
                chat.frame.style.removeProperty("--dragon-focus-art");
            }
        }
        if(enable){
            const opacity=String(current.chat.strength*.0035);
            if(chat.frame.style.getPropertyValue("--dragon-focus-art")!==opacity)
                chat.frame.style.setProperty("--dragon-focus-art",opacity);
        }
        syncFocus();
    }
    function clearMarks(waitingFor = new Set()) {
        stopPressure();
        watchFocus(false);
        clearHeader();
        stopOrbit();
        for (const layer of [chat, sidebar, chatJoin, sideJoin]) mount(layer, null);
        for (const [attribute, nodes] of styled) for (const node of nodes) unmark(node,attribute);
        // At teardown also retire hidden copies that were never mounted.
        if(styled.size)for(const copy of document.querySelectorAll(`.dragon-wallpaper-layer[data-dragon-wallpaper-owner="${layerOwner}"]`))
            discardCopy(copy);
        styled.clear();
        style.remove();
        if(host)watchTheme();
        host = null;
        measured = null;
        observeSizes(waitingFor);
    }

    function reconcile(next) {
        for (const [attr, nodes] of styled) {
            for (const node of nodes) if (!next.get(attr)?.has(node)) unmark(node,attr);
        }
        styled.clear();
        for (const [attr, nodes] of next) {
            for (const node of nodes) if (!node.hasAttribute(attr)) node.setAttribute(attr, "");
            styled.set(attr, nodes);
        }
    }

    // The host preference may lag a page change or differ between windows.
    // This is DayNight.Values for this one theme, with no media or library IDs.
    let appliedScheme;
    function applyScheme(day) {
        if (typeof day !== "boolean" || !current.schemes || !current.workspace) return false;
        const values = day ? current.schemes.light : current.schemes.dark;
        if (values === appliedScheme || !Array.isArray(values) || values.length !== 9 ||
            !values.every(Number.isInteger)) return false;
        appliedScheme = values;
        const [strength,reading,readWidth,decorIntensity,zoom,x,y,portraitScale,blur]=values;
        Object.assign(current.chat,{strength,zoom,x,y,blur});
        Object.assign(current.workspace,{decorIntensity,portraitScale});
        Object.assign(current,{reading,readWidth});
        return true;
    }
    function sync(recheck,began=performance.now()) {
        if (queued) cancelAnimationFrame(queued);
        queued = 0;
        if (!current || (!current.chat?.enabled && !current.sidebar?.enabled) ||
            forcedColors.matches || isDotPage()) {
            clearMarks();
            return { applied: false };
        }
        const transcripts = [...document.querySelectorAll(transcript)];
        const composers = [...document.querySelectorAll(composer)];
        const threads = transcripts.filter(node =>
            visible(node) && !node.closest(panelLimit) && findHost(node));
        const boxes = composers.filter(node =>
            visible(node) && !node.closest(panelLimit) &&
            node.querySelector('[contenteditable=true], textarea') && findHost(node));
        const targets = [...new Set([...threads, ...boxes].map(findHost))];
        const candidate = targets.length === 1 ? targets[0] : null;
        if (!candidate || candidate.clientWidth < 240 || candidate.clientHeight < 280) {
            // A cold workspace can already contain the thread at zero width.
            // Keep watching its size even when there is nothing to paint yet.
            const pending = [...transcripts,...composers].filter(node => !node.closest(panelLimit));
            clearMarks(new Set([...pending,...pending.map(findHost)].filter(Boolean)));
            return { applied: false };
        }

        const next = new Map();
        function mark(attr, node) {
            if (!next.has(attr)) next.set(attr, new Set());
            next.get(attr).add(node);
        }
        function clearPath(node) {
            for (let parent = node; parent && parent !== candidate; parent = parent.parentElement) {
                if (parent.closest(panelLimit)) break;
                if (parent.matches(composer)) continue;
                if (parent.clientWidth >= candidate.clientWidth * .62 &&
                    parent.clientHeight >= candidate.clientHeight * .45) mark(attributes.clear, parent);
            }
        }

        const chatBounds = candidate.getBoundingClientRect();
        const sides = [...document.querySelectorAll(".app-shell-left-panel")].filter(node =>
            visible(node) && !node.closest(panelLimit) && !node.contains(candidate) && !candidate.contains(node) &&
            node.getBoundingClientRect().right <= chatBounds.left + 12);
        const side = sides.length === 1 ? sides[0] : null;
        const sideBounds = side?.getBoundingClientRect();
        const navs = [...document.querySelectorAll(`${explicitFlyout}, ${sidebarNavigation}`)];
        const flyout = findFlyout(navs, sideBounds, chatBounds);
        const shared = current.mode === "shared" && current.chat.enabled && !!(side || flyout);
        const sidePicture = shared ? current.chat : (current.mode === "independent" || current.mode === "orbit" || current.mode === "art") ? current.sidebar : null;
        const sideCandidate = sidePicture?.enabled && !(current.mode === "art" && flyout && sideBounds?.width < 148) ? side : null;
        const floatingCandidate = sidePicture?.enabled ? flyout : null;

        // Styling follows the existing artwork switches. A preference alone
        // must never start the wallpaper pipe, nor change a native-only pane.
        const studio = current.workspace;
        if(studio?.boostMuted===true){
            if(side)mark(attributes.railInk,side);
            if(flyout)mark(attributes.railInk,flyout);
            if(current.chat.enabled)for(const box of boxes){
                const form=box.closest('[data-composer-placement], [data-codex-composer-root], [data-thread-scroll-footer="true"], form');
                if(form && candidate.contains(form) && !form.querySelector(transcript))mark(attributes.utilityInk,form);
            }
        }
        if(studio?.codeGuard===true && current.chat.enabled)
            for(const thread of threads)mark(attributes.codeSheet,thread);
        const decor=decorFactor(studio);
        const decorating=studio && studio.mode!=="off" && decor>0;
        if (decorating) {
            if(current.chat.enabled){
                // Color variables belong on the input form, not the whole
                // workspace. Changing a tint must not restyle the history twice.
                if(studio.composer)for(const box of boxes){
                    if(!threads.length){
                        const home=box.closest('[class~="group/work-home-content"]') ||
                            box.closest('[class~="group/home-composer-layout"]');
                        if(home && candidate.contains(home) &&
                            !box.closest('[inert],[aria-hidden=true],[data-temporary-chat]:not([data-temporary-chat=false])'))
                            mark(attributes.home,home);
                    }
                    const form=box.closest('[data-composer-placement], [data-codex-composer-root], [data-thread-scroll-footer="true"], form');
                    const root=form && candidate.contains(form) ? form : box.parentElement;
                    mark(attributes.composer,root && !root.querySelector(transcript) ? root : box);
                }
                if(studio.messages)for(const thread of threads)mark(attributes.messages,thread);
            }
            if(studio.sidebar && sidePicture?.enabled){
                if(sideCandidate)mark(attributes.navigation,sideCandidate);
                if(floatingCandidate)mark(attributes.navigation,floatingCandidate);
            }
        }

        let title;
        if (current.chat.enabled) {
            mark(attributes.host, candidate);
            if (shared) mark(attributes.shared, candidate);
            const shell = candidate.closest("[data-app-shell-workspace]") ??
                candidate.closest("[data-app-shell-main-content-layout]") ?? candidate.parentElement;
            let overlapFade = false;
            for (const shade of shell.querySelectorAll(nativeShade)) {
                if (shade.closest(panelLimit) || shade.childNodes.length) continue;
                const rect = shade.getBoundingClientRect();
                const overlap = Math.min(rect.right, chatBounds.right) - Math.max(rect.left, chatBounds.left);
                if (!rect.height || overlap < chatBounds.width * .75) continue;
                if (shade.hasAttribute("data-app-shell-fade") || shade.className.includes("app-shell-content-fade")) {
                    if (Math.abs(rect.top - chatBounds.top) <= 110) {
                        mark(attributes.nativeShade, shade);
                        overlapFade = true;
                    }
                } else {
                    // The fade and solid footer are split in some layouts and can be portalled siblings.
                    const scale = chatBounds.height / candidate.clientHeight;
                    const nearBottom = chatBounds.bottom - rect.bottom >= -32 * scale &&
                        chatBounds.bottom - rect.bottom <= 192 * scale;
                    if (nearBottom && rect.height <= 224 * scale) mark(attributes.nativeShade, shade);
                }
            }
            if (candidate.hasAttribute(attributes.positioned) || getComputedStyle(candidate).position === "static") {
                mark(attributes.positioned, candidate);
            }
            title = headerTarget(candidate, chatBounds, overlapFade);
            for (const thread of threads) {
                if (findHost(thread) !== candidate) continue;
                clearPath(thread);
                const offset = (thread.getBoundingClientRect().top - chatBounds.top) * candidate.clientHeight / chatBounds.height;
                if (overlapFade && offset >= -1 && offset < (title?.node ? title.height-6 : 40) && !thread.querySelector("[data-page-toolbar], [data-app-shell-fade]")) {
                    mark(attributes.scrolled, thread);
                    const toolbar = title?.node ? title.height + "px" : "";
                    if(thread.style.getPropertyValue("--dragon-title-height")!==toolbar)
                        thread.style.setProperty("--dragon-title-height",toolbar);
                    const px = Math.max(0,offset) + "px";
                    if(thread.style.getPropertyValue("--dragon-thread-offset")!==px)
                        thread.style.setProperty("--dragon-thread-offset",px);
                }
                for (const img of thread.querySelectorAll('img:not([aria-hidden="true"])')) {
                    if(img.closest(panelLimit))continue;
                    const size = img.getBoundingClientRect();
                    if (size.width >= 56 && size.height >= 40) {
                        mark(attributes.image, img);
                    }
                }
            }
            for (const box of boxes) if (findHost(box) === candidate) clearPath(box.parentElement);
        }
        // Keep the native absolute resizer outside the wallpaper stacking context.
        // The first flex child clips the navigation; its sibling owns the drag zone.
        const surface = sideCandidate?.querySelector(":scope > .flex.flex-1.overflow-hidden") || sideCandidate;
        if (sideCandidate) {
            mark(attributes.sidebar, surface);
            if (shared) mark(attributes.shared, sideCandidate);
            if (surface.hasAttribute(attributes.positioned) || getComputedStyle(surface).position === "static") {
                mark(attributes.positioned, surface);
            }
            for (const node of sideCandidate.querySelectorAll(dockParts)) {
                if (node.closest(`${explicitFlyout}, ${panelLimit}`) ||
                    floatingCandidate?.contains(node) || (floatingCandidate && node.contains(floatingCandidate))) continue;
                const rect = node.getBoundingClientRect();
                if (rect.width && rect.left >= sideBounds.left - 4 && rect.right <= sideBounds.right + 4) {
                    mark(attributes.sidebarClear, node);
                }
            }
        }
        if (floatingCandidate) mark(attributes.floating, floatingCandidate);
        reconcile(next);
        if (!style.isConnected) document.head.append(style);
        // A disabled pane can become visible as a suspended deep copy while
        // its sibling is still active. Retire its artwork on adoption too.
        if(!current.chat.enabled && candidate.hasAttribute(attributes.host))
            discardReplacedLayer(chat,candidate);
        if(!surface && side){
            const inactive=side.querySelector(":scope > .flex.flex-1.overflow-hidden") || side;
            if(inactive.hasAttribute(attributes.sidebar))discardReplacedLayer(sidebar,inactive);
        }
        mount(chat, current.chat.enabled ? candidate : null);
        mount(sidebar, surface);
        // Side-by-side windows can regain the foreground without ever
        // becoming hidden. Re-arm a failed start once on that transition.
        if(paintedBackground && !background() && !document.hidden)chatMovie.failed=sideMovie.failed=false;
        observePressure();
        chat.frame.toggleAttribute("data-dragon-still",frozen());
        const railFrozen=current.mode==="independent"?frozen(sideMovie):frozen();
        sidebar.frame.toggleAttribute("data-dragon-still",railFrozen);
        // Read the actual chat surface once per sync, including wallpaper-only
        // mode. The launcher's polling path never reads layout or page text.
        const chatDay=chat.frame.isConnected ? lightSurface(chat.frame) : undefined;
        // Reconcile decorations (including a zero-intensity side) before
        // painting this frame. Keep requested/current, decoded art and video.
        if (recheck!==true && applyScheme(chatDay)) return sync(true,began);
        if(decorating){
            const alpha=decor===1?"":String(+(decor*(studio.mode==="quiet"?.45:1)).toFixed(4));
            const hue=Object.hasOwn(crowns,current.crown?.hue)?current.crown.hue:"dawn";
            // Resolve all surface colors before mutating any theme markers.
            const days=new Map();
            if(chatDay!==undefined)days.set(chat.frame,chatDay);
            if(next.has(attributes.navigation)){
                if(sideCandidate)days.set(sidebar.frame,lightSurface(sidebar.frame));
                if(floatingCandidate)days.set(floatingCandidate,lightSurface(floatingTone,floatingCandidate));
            }
            for(const attr of workspaceScopes){
                const nodes=next.get(attr);
                if(!nodes)continue;
                const frame=attr===attributes.navigation ? sidebar.frame : chat.frame;
                const motif=currentMotif(attr===attributes.navigation?studio.navigationMotif:
                    attr===attributes.messages?studio.messageMotif:studio.composerMotif);
                for(const node of nodes){
                    // A flyout can inherit a different surface than the dock.
                    const day=days.get(node===floatingCandidate ? node : frame);
                    if(node.getAttribute("data-dragon-tone")!==hue)node.setAttribute("data-dragon-tone",hue);
                    if(motif){
                        if(node.getAttribute("data-dragon-motif")!==motif)node.setAttribute("data-dragon-motif",motif);
                    }else if(node.hasAttribute("data-dragon-motif"))node.removeAttribute("data-dragon-motif");
                    node.toggleAttribute("data-dragon-pixel",studio.pixel===true);
                    // Explicit editor artwork wins over a theme's pixel band.
                    // The corners, other panes and native edit states stay intact.
                    node.toggleAttribute("data-dragon-trace",attr===attributes.composer && !!studio.composerMotif);
                    node.toggleAttribute("data-dragon-budget",attr===attributes.navigation?railFrozen:frozen());
                    node.toggleAttribute("data-dragon-day",!!day);
                    node.toggleAttribute("data-dragon-quiet",studio.mode==="quiet");
                    node.toggleAttribute("data-dragon-panorama",attr===attributes.composer && !studio.framing && !current.chat.duo);
                    const colors=appearance(day);
                    localTone(node,"--dragon-accent",colors?.accent);
                    localTone(node,"--dragon-skill",colors?.skill);
                    localTone(node,"--dragon-alpha",alpha);
                }
            }
        }
        const dimOnly=decor===0 && studio?.mode!=="off" && studio?.composer && current.chat.enabled && boxes.length>0;
        watchFocus(!!(studio?.focusFade===true && (dimOnly || next.has(attributes.composer))),dimOnly?boxes:null);
        if (!surface || current.mode !== "orbit") stopOrbit();
        if (!shared || !sideCandidate) clearStrip();
        watchTheme(candidate, surface, floatingCandidate);
        host = candidate;
        observeSizes(new Set([candidate, side, title?.node, ...navs].filter(Boolean)));
        paintHeader(title);
        const chatRect = chat.frame.isConnected ? chat.frame.getBoundingClientRect() : candidate.getBoundingClientRect();
        const sideRect = sidebar.frame.isConnected ? sidebar.frame.getBoundingClientRect() : side?.getBoundingClientRect();
        const floatingRect = floatingCandidate?.getBoundingClientRect();
        const left = Math.min(chatRect.left, sideRect?.left ?? chatRect.left);
        const top = Math.min(chatRect.top, sideRect?.top ?? chatRect.top);
        const width = Math.max(chatRect.right, sideRect?.right ?? chatRect.right) - left;
        const height = Math.max(chatRect.bottom, sideRect?.bottom ?? chatRect.bottom) - top;
        const menuEdge = findMenuEdge(candidate, chatRect, sideRect);
        const chatJoinRect = mountTopJoin(chatJoin, chat.frame.isConnected ? chatRect : null, menuEdge, sideCandidate && chat.frame);
        const sideJoinRect = mountTopJoin(sideJoin, current.mode !== "art" && current.mode !== "orbit" && sidebar.frame.isConnected ? sideRect : null, menuEdge);
        measured = {
            ChatPainted: chat.frame.isConnected && !!style.sheet && !!chatRect.width,
            SidebarPainted: sidebar.frame.isConnected && !!style.sheet && !!sideRect?.width,
            ChatWidth: Math.round(chatRect.width), ChatHeight: Math.round(chatRect.height),
            SideWidth: Math.round(sideRect?.width ?? 0), SideHeight: Math.round(sideRect?.height ?? 0),
            SharedWidth: Math.round(width), SharedHeight: Math.round(height),
            FadeTop: Math.round(menuEdge.top - top),
            ChatTop: Math.round(chatRect.top - top),
            SideTop: Math.round((sideRect?.top ?? top) - top),
            ChatTopJoin: chatJoinRect ? Math.round(chatRect.top - menuEdge.top) : 0,
            SideTopJoin: Math.round(sideJoinRect?.height ?? 0),
            FloatingWidth: Math.round(floatingRect?.width ?? 0),
            FloatingHeight: Math.round(floatingRect?.height ?? 0)
        };
        if (shared && chat.frame.isConnected) {
            const bounds = { left, top, width, height, right: left + width, bottom: top + height };
            const crop = compose(current.chat, bounds, true, chatRect);
            const fade = edgeFades(current.chat, crop, bounds, menuEdge, Math.max(chatRect.top, sideRect?.top ?? chatRect.top));
            paint(chat, current.chat, chatRect, crop, fade);
            if (sidebar.frame.isConnected) paint(sidebar, sidePicture, sideRect, crop, fade);
            if (chatJoinRect) paint(chatJoin, current.chat, chatJoinRect, crop, fade);
            if (sideJoinRect) paint(sideJoin, sidePicture, sideJoinRect, crop, fade);
        } else {
            if (chat.frame.isConnected) {
                const crop = compose(current.chat, chatRect);
                const fade = edgeFades(current.chat, crop, chatRect, menuEdge);
                paint(chat, current.chat, chatRect, crop, fade);
                if (chatJoinRect) paint(chatJoin, current.chat, chatJoinRect, crop, fade);
            }
            if (sidebar.frame.isConnected && current.mode === "orbit") {
                paintOrbit(sidePicture);
            } else if (sidebar.frame.isConnected && current.mode === "art") {
                paintIris(sidebar, sidePicture, sideRect);
            } else if (sidebar.frame.isConnected) {
                const crop = compose(sidePicture, sideRect);
                const fade = edgeFades(sidePicture, crop, sideRect, menuEdge);
                paint(sidebar, sidePicture, sideRect, crop, fade);
                if (sideJoinRect) paint(sideJoin, sidePicture, sideJoinRect, crop, fade);
            }
        }
        const elapsed=performance.now()-began;
        paintedReduced=motion.matches;
        paintedBackground=background();
        measured.DragonPaintMs=Number.isFinite(elapsed)?Math.max(0,Math.round(elapsed*10)/10):0;
        if(studio?.energyMetrics){
            measured.PaintCount=++paintCount;
            measured.RenderMs=Math.round(measured.DragonPaintMs);
            measured.Economy=saving();
            measured.MotionReason=motionReason();
        }
        if(measured.ChatPainted && typeof chatDay==="boolean")measured.DragonDay=chatDay;
        const result={ applied: chat.frame.isConnected && !!style.sheet,
            sidebar: (sidebar.frame.isConnected || !!floatingCandidate) && !!style.sheet };
        if(studio?.energyMetrics)result.MotionReason=measured.MotionReason;
        return result;
    }

    function findFlyout(navs, dock, chatBounds) {
        const visibleNavs = navs.filter(node =>
            !node.closest(`${panelLimit}, [hidden], [inert], [aria-hidden="true"]`) && visible(node));
        const standalone = visibleNavs.find(node => node.matches(explicitFlyout));
        if (standalone) return standalone;
        // The compact Windows rail can widen its absolutely positioned navigation without widening the rail.
        return visibleNavs.find(node => {
            const rect = node.getBoundingClientRect();
            const overlap = Math.min(rect.right, chatBounds.right) - Math.max(rect.left, chatBounds.left);
            return rect.width >= 148 && rect.height >= chatBounds.height * .55 &&
                rect.left <= chatBounds.left + 48 && rect.width >= (dock?.width ?? 0) + 24 &&
                overlap >= Math.min(80, rect.width * .35);
        }) ?? null;
    }

    function observeSizes(next) {
        for (const node of observedSize) {
            if (next.has(node)) continue;
            resize.unobserve(node);
            observedSize.delete(node);
        }
        for (const node of next) {
            if (observedSize.has(node)) continue;
            resize.observe(node);
            observedSize.add(node);
        }
    }

    function isDotPage() {
        if (dotPage.test(location.pathname) || dotPage.test(location.hash.slice(1))) return true;
        // Some desktop navigation keeps the app URL on index.html and swaps the content in place.
        return [...document.querySelectorAll(dotContent)].some(node =>
            !node.closest(`${protectedArea}, .app-shell-left-panel, [data-app-shell-floating-left-panel], [hidden], [inert], [aria-hidden="true"]`) && visible(node));
    }

    function discardReplacedLayer(layer,target){
        if(!target || layer.frame.parentElement===target)return;
        for(let i=target.children.length-1;i>=0;--i){
            const child=target.children[i];
            if(child.id===layer.frame.id && child.dataset.dragonWallpaperOwner===layerOwner &&
                child.classList.contains("dragon-wallpaper-layer") && child.getAttribute("aria-hidden")==="true")
                discardCopy(child);
        }
    }
    function mount(layer, target) {
        if (!target && layer===chat)releaseMovie(chatMovie);
        if (!target && layer===sidebar)releaseMovie(sideMovie);
        if (!target) {
            layer.frame.remove();
            // Detached CSS backgrounds can retain multi-megabyte data URLs.
            if (layer.data) {
                layer.art.style.backgroundImage = "";
                layer.data = null;
            }
        }
        else {
            if (layer.frame.parentElement !== target) {
                discardReplacedLayer(layer,target);
                target.prepend(layer.frame);
            }
            if (layer.art.parentNode !== layer.frame) layer.frame.prepend(layer.art);
            if (layer.wash.parentNode !== layer.frame) layer.frame.append(layer.wash);
        }
    }

    function mountTopJoin(layer, pane, menuEdge, roundedFrame) {
        const shell = menuEdge.frame;
        const gap = pane ? pane.top - menuEdge.top : 0;
        if (!shell || gap < .25 || gap > 32 || getComputedStyle(shell).position === "static") {
            mount(layer, null);
            return null;
        }
        // The native spacer sits outside the panes and clips anything painted inside them.
        const parent = shell.getBoundingClientRect();
        const units = parseFloat(getComputedStyle(shell).width) / parent.width || 1;
        const box = layer.frame.style;
        box.left = `${(pane.left - parent.left) * units - shell.clientLeft}px`;
        box.top = `${(menuEdge.top - parent.top) * units - shell.clientTop}px`;
        const width = pane.width * units;
        const height = gap * units;
        // Fill the leading corner cutout with the same artwork, behind the native outline.
        const radius = roundedFrame ? Math.min(24, parseFloat(getComputedStyle(roundedFrame).borderTopLeftRadius) || 12) : 0;
        box.width = `${width}px`;
        box.height = `${height + radius}px`;
        box.clipPath = radius
            ? `path("M 0 0 H ${width} V ${height} H ${radius} A ${radius} ${radius} 0 0 0 0 ${height + radius} Z")`
            : "";
        box.backgroundColor = surface;
        mount(layer, shell);
        return layer.frame.getBoundingClientRect();
    }

    function compose(picture, rect, shared = false, pane = rect) {
        const { width, height } = picture.dimensions;
        if (picture.duo === true) {
            // Luna and Sol share one continuous frame. Protect both profiles
            // from the divider and from each other at very tall/wide ratios.
            const a=width/height, zoom=(picture.zoom ?? 100)/100;
            const w=Math.min(Math.max(rect.width,rect.height*a)*zoom,pane.width*1.50,rect.height*a*1.32);
            const h=w/a;
            const x=rect.left+(rect.width-w)*(picture.x ?? 50)/100;
            const y=rect.top+(rect.height-h)*(picture.y ?? 50)/100;
            return {width:w,height:h,duo:rect,
                x:Math.max(pane.left+pane.width*.035-w*.20,Math.min(x,pane.right-pane.width*.035-w*.80)),
                y:Math.max(rect.top+rect.height*.08-h*.14,Math.min(y,rect.bottom-rect.height*.06-h*.70))};
        }
        const scale = (shared || picture.fit !== "contain" ? Math.max : Math.min)(
            rect.width / width, rect.height / height) * (picture.zoom ?? 100) / 100;
        const w = width * scale, h = height * scale;
        const position = (span, image, anchor) => (span - image) * (image > span ? (anchor ?? 50) / 100 : .5);
        return { width: w, height: h,
            x: rect.left + position(rect.width, w, picture.x),
            y: rect.top + position(rect.height, h, picture.y) };
    }

    const sampleWidth = 24, sampleHeight = 16;
    const surface = "var(--color-surface, Canvas)";
    const chromeSurface = "var(--app-color-background-surface-under, var(--color-surface-secondary, var(--color-surface, Canvas)))";

    function findMenuEdge(candidate, chatRect, sideRect) {
        const top = Math.min(chatRect.top, sideRect?.top ?? chatRect.top);
        const frame = candidate.closest("[data-app-shell-frame]");
        // The native menu spans the app above both panes. Ignore titlebar controls inside a pane.
        for (const menu of frame?.querySelectorAll('[class~="bg-(--header-tint)"]') ?? []) {
            const bounds = menu.getBoundingClientRect();
            if (!bounds.height || bounds.width < frame.clientWidth * .7 ||
                bounds.top >= top || Math.abs(bounds.bottom - top) > 32) continue;
            const color = getComputedStyle(menu).backgroundColor;
            return {
                frame,
                top: bounds.bottom,
                color: color.startsWith("rgb(") ? `var(--codex-titlebar-tint, ${color})` : chromeSurface
            };
        }
        return { top, color: chromeSurface };
    }

    function sampleColor(picture, crop, left, right, vertical) {
        if (!picture.colors || vertical < crop.y || vertical > crop.y + crop.height) return surface;
        const limit = (n, max) => Math.min(max - 1, Math.max(0, Math.floor(n)));
        const x0 = limit((left - crop.x) * sampleWidth / crop.width, sampleWidth);
        const x1 = limit((right - crop.x) * sampleWidth / crop.width, sampleWidth);
        const y = limit((vertical - crop.y) * sampleHeight / crop.height, sampleHeight);
        const sum = [0, 0, 0];
        let weight = 0;
        for (let row = Math.max(0, y - 1); row <= Math.min(sampleHeight - 1, y + 1); row++) {
            for (let col = x0; col <= x1; col++) {
                const index = (row * sampleWidth + col) * 4;
                const alpha = picture.colors[index + 3] / 255;
                for (let channel = 0; channel < 3; channel++) sum[channel] += picture.colors[index + channel] * alpha;
                weight += alpha;
            }
        }
        if (!weight) return surface;
        const sampled = sum.map(channel => Math.round(channel / weight)).join(" ");
        return `rgb(${sampled})`;
    }

    function edgeFades(picture, crop, bounds, menuEdge, paneTop = bounds.top) {
        const topDepth = 46 + Math.min(160, Math.max(78, bounds.height * .125)) * (current.edge ?? 100) / 100;
        const bottomDepth = Math.min(184, Math.max(96, bounds.height * .165));
        let tint = surface;
        if (picture.fadeMode === "custom" && /^#[\da-f]{6}$/i.test(picture.fadeColor)) tint = picture.fadeColor;
        if (picture.fadeMode === "auto") {
            tint = sampleColor(picture, crop, bounds.left, bounds.right, menuEdge.top + topDepth * .45);
        }
        const lower = sampleColor(picture, crop, bounds.left, bounds.right, bounds.bottom - bottomDepth * .38);
        // Keep context labels readable above Luna's ivory coat.
        const blend = picture.duo && picture.fadeMode==="auto" ? Math.min(18,picture.strength) : picture.strength;
        return {
            start: menuEdge.top, top: Math.max(menuEdge.top, paneTop), bottom: bounds.bottom, topDepth, bottomDepth,
            chromeColor: menuEdge.color,
            topColor: `color-mix(in srgb, ${surface} 89%, ${tint})`,
            bottomColor: `color-mix(in srgb, ${surface} ${100 - blend}%, ${lower})`
        };
    }

    // A small, static glass accent below the native toolbar. It shares the
    // wallpaper's negative stacking context; no hit testing, drag region,
    // editable field or text node is touched.
    const crowns = {
        duet:[["#C4B1F4","#FF7054","#FFE081"],["#5D419B","#B83124","#8D5014"]],
        petal:[["#E577A1","#FFA1AC","#FFE0B3"],["#AD3967","#BF4B5E","#8B502B"]],
        lagoon:[["#299E94","#64D7CD","#B2F8DC"],["#146F6A","#187578","#27634C"]],
        ember:[["#D96B3A","#FFAB5F","#FFE89F"],["#A9461C","#AE5731","#875511"]],
        frost:[["#748FE4","#99CAFF","#E0F5FF"],["#4059A3","#38699F","#394F85"]],
        dawn:[["#8A70EA","#F7B998","#FFE3AC"],["#7956D3","#BC608D","#9D5B20"]],
        violet:[["#8E67EE","#CEAAFF","#F2E4FF"],["#7C4DCF","#9178DC","#603D92"]],
        glacier:[["#4089DB","#4EDEDA","#B2FFF1"],["#1E69AB","#139792","#046968"]],
        rose:[["#D579B1","#FF96A4","#FFD49E"],["#BC3D85","#BB5A4C","#90422D"]]
    };
    // A tiny, decorative metal pin rests on the seam, entirely below the
    // interactive toolbar. Native titles, drag regions and buttons stay intact.
    const pins={
        sakura:"M0 0Q-9-8-2-9L0-7L2-9Q9-8 0 0",ripple:"M0-8Q-11 4 0 7Q11 4 0-8Z",
        leaf:"M-8 6Q-8-6 8-7Q8 6-8 6L4-4",crystal:"M0-9V9M-3-6L0-3L3-6M-3 6L0 3L3 6",
        voyage:"M-9 3Q-5-1 0 3T9 3M-6 0L1-8V0ZM4-5L8 0H4Z",
        radio:"M-9-2V2M-6-5V5M-3-3V3M0-8V8M3-4V4M6-6V6M9-2V2",
        luna:"M5-6A7 7 0 1 0 6 5A6 6 0 0 1 5-6ZM6-3V2M3.5-.5H8.5",
        soda:"M1 2A4 4 0 1 0 -7 2A4 4 0 1 0 1 2M8-4A2.6 2.6 0 1 0 2.8-4A2.6 2.6 0 1 0 8-4",
        koi:"M-9 0Q-3-8 4 0L9-4V4L4 0Q-3 8-9 0ZM-5 0H-4",
        kite:"M-6-2L0-8L6-2L0 5ZM-6-2H6M0-8V5Q0 8 5 8",
        paper:"M-9-1L9-7L3 7L-1 1L9-7L-3 5V1Z",pixel:"M-7-5L-2 0L-7 5M1 5H8",
        classic:"M0-7Q1 0 8 0Q1 0 0 7Q-1 0-8 0Q-1 0 0-7Z"
    };
    // One eclipse seal for both the standalone ornament and the double track.
    function duetSeal(ctx,x,y,scale,tint,sun,metal) {
        ctx.save();ctx.translate(x,y);ctx.scale(scale,scale);
        ctx.globalAlpha=1;
        ctx.fillStyle=tint;
        ctx.fill(new Path2D("M-1-8.2C-12-8.1-12 7.3-1 7.9C-6 4.6-6-4.8-1-8.2Z"));
        ctx.translate(3.8,.5);
        const disc=ctx.createLinearGradient(-3,-4,3,4);
        disc.addColorStop(0,metal);disc.addColorStop(.72,sun);
        ctx.fillStyle=disc;ctx.beginPath();ctx.arc(0,0,5.1,0,2*Math.PI);ctx.fill();
        ctx.beginPath();
        for(let i=-4;i<=4;i++){
            const a=i*Math.PI/8, r=i%2===0?8.7:7.6;
            ctx.moveTo(Math.cos(a)*6.5,Math.sin(a)*6.5);ctx.lineTo(Math.cos(a)*r,Math.sin(a)*r);
        }
        line(ctx,metal,.96,.95);
        ctx.restore();
    }
    function pinArt(ctx,id,x,y,paper,tint,metal){
        ctx.save();
        ctx.translate(x,y);
        ctx.globalAlpha=.94;ctx.fillStyle=paper;ctx.strokeStyle=tint;ctx.lineWidth=1;
        ctx.beginPath();ctx.roundRect(-21,-8,42,16,id==="pixel"?2:8);ctx.fill();ctx.stroke();
        if(id==="duet"){duetSeal(ctx,-1,0,.78,tint,metal,metal);ctx.restore();return;}
        ctx.scale(.74,.74);ctx.strokeStyle=metal;ctx.lineCap="round";ctx.lineJoin="round";ctx.lineWidth=1.75;
        const path=new Path2D(pins[id]||pins.classic);
        const count=id==="sakura"?5:id==="crystal"?3:1;
        for(let i=0;i<count;i++){ctx.stroke(path);ctx.rotate(Math.PI*(id==="crystal"?1:2)/count);}
        ctx.restore();
    }
    let headerCanvas;
    function clearHeader() {
        headerCanvas?.remove();
        headerCanvas = null;
    }
    function headerTarget(candidate, bounds, overlapFade) {
        const config = current.crown;
        if(!current.chat.enabled || !config?.level || !["aurora","lunar","line","syzygy"].includes(config.design)) return;
        const scale = bounds.height / candidate.clientHeight || 1;
        // Exclude nested articles, source diffs, search panels and transcripts.
        for (const node of candidate.querySelectorAll("[data-page-toolbar], [data-app-shell-header], :scope > header, :scope > [role=toolbar]")) {
            if(node.closest(`${panelLimit}, ${transcript}, ${composer}, article, [hidden], [inert], [aria-hidden=true]`)) continue;
            const rect = node.getBoundingClientRect();
            const height = (rect.bottom-bounds.top)/scale;
            if (rect.width<bounds.width*.61 || Math.abs(rect.top-bounds.top)>12*scale ||
                rect.height<26*scale || height<32 || height>84 || getComputedStyle(node).visibility==="hidden") continue;
            return {node,height};
        }
        // Versions without a toolbar marker signal the title via the
        // overlapping native fade. Never invent an edge in a blank document.
        if(overlapFade) {
            const rules = getComputedStyle(candidate);
            const token = rules.getPropertyValue("--app-shell-header-height") || rules.getPropertyValue("--height-toolbar");
            const px = /px\s*$/.test(token) ? parseFloat(token) : 0;
            return {height:px>=32 && px<=84 ? px : 46};
        }
    }
    function paintSyzygy(ctx,w,h,motif,bright,tint,sun,metal,colors){
        const x=Math.round(w*.62), y=h-2.5, gap=w<420 ? 0 : w<540 ? 15 : 22;
        const pen=ctx.createLinearGradient(0,0,w,0);
        for(const [at,c] of [[0,tint+"00"],[.15,tint+"92"],[.55,tint],[.62,metal],[.7,sun],[.96,sun+"69"],[1,sun+"00"]])
            pen.addColorStop(at,c);
        // The two inks meet only at the seal. The ribbon never crosses
        // the title baseline and all the engraving stays non-interactive.
        ctx.save();
        ctx.translate(x,y);ctx.scale(Math.min(w*.24,220),14);
        light(ctx,-.44,0,.98,colors?.accent||tint,.22);light(ctx,.49,0,.85,colors?.skill||sun,.22);
        ctx.restore();
        ctx.beginPath();ctx.moveTo(0,y);ctx.lineTo(x-gap,y);
        ctx.moveTo(x+gap,y);ctx.lineTo(w,y);
        line(ctx,pen,.97,1.15);
        if(!gap)return;
        if(w>=540){
            ctx.beginPath();
            ctx.moveTo(w*.063,y+3);
            ctx.bezierCurveTo(w*.21,y-13,w*.42,y+6,x-gap,y-3);
            ctx.moveTo(x+gap,y+3);
            ctx.bezierCurveTo(w*.72,y+9,w*.83,y-5,w*.972,y-2);
            line(ctx,pen,.76,.88);
            ctx.beginPath();
            ctx.moveTo(w*.21,y-1);
            ctx.bezierCurveTo(w*.41,y-8,x-56,y+9,x-gap,y+2);
            ctx.moveTo(x+gap,y-2);
            ctx.bezierCurveTo(x+72,y-13,w*.8,y+7,w*.94,y+2);
            line(ctx,pen,.55,.72);
            for(const side of [-1,1]){
                ctx.beginPath();
                for(let i=1;i<=9;i++){
                    const at=x+side*(gap+i*6);
                    ctx.moveTo(at,y);ctx.lineTo(at,y+side*(i%4===0?4.5:2));
                }
                line(ctx,side<0?tint:metal,.79,.9);
            }
            spark(ctx,w*.28,y-3,3,tint,.88);
            spark(ctx,w*.835,y+2,2.7,metal,.93);
        }
        if(motif && motif!=="duet")pinArt(ctx,motif,x,y,bright?"#fff9e9":"#1c142e",tint,metal);
        else duetSeal(ctx,x-2,y,w<540 ? .88 : 1.26,tint,sun,metal);
    }
    function paintHeader(target) {
        if(!target || !chat.frame.isConnected) { clearHeader(); return; }
        const {design,hue,level} = current.crown;
        if(!headerCanvas) {
            headerCanvas=document.createElement("canvas");
            headerCanvas.style.cssText="position:absolute;top:0;left:0;width:100%;color:var(--color-surface, Canvas);pointer-events:none";
            headerCanvas.addEventListener("contextrestored",()=>{if(headerCanvas){headerCanvas.stamp="";schedule();}});
        }
        const canvas=headerCanvas;
        if(canvas.parentNode!==chat.wash)chat.wash.append(canvas);
        const w=chat.frame.clientWidth, h=Math.round(target.height);
        const density=Math.min(2,devicePixelRatio,3840/Math.max(1,w));
        canvas.style.opacity=Math.min(100,Math.max(0,level))/100;
        const studio=current.workspace;
        const motif=studio && studio.mode!=="off" && decorFactor(studio)>0 && w>=540
            ? (studio.pixel && !studio.headerMotif?"pixel":currentMotif(studio.headerMotif)) : null;
        // Intensity only affects the composite. Keep the decoration static.
        const bright=lightSurface(canvas),colors=appearance(bright);
        const stamp=[w,h,density,design,hue,canvas.surfaceColor,motif,colors?.accent,colors?.skill].join("|");
        if(!w || canvas.stamp===stamp)return;
        canvas.stamp=stamp;
        canvas.width=Math.ceil(w*density);canvas.height=Math.ceil((h+18)*density);
        canvas.style.height=(h+18)+"px";
        const ctx=canvas.getContext("2d");
        if(!ctx)return;
        ctx.setTransform(canvas.width/w,0,0,canvas.height/(h+18),0,0);
        const [tint,second,metal]=(Object.hasOwn(crowns,hue)?crowns[hue]:crowns.dawn)[bright?1:0];
        if(design==="syzygy")return paintSyzygy(ctx,w,h,motif,bright,tint,second,metal,colors);
        const dark = bright ? "#5B456E" : "#0C0A20";
        const edge = h-1.5, offset=design==="lunar" ? .62 : .70;
        const x=Math.round(w*offset);
        // Asymmetric ribbon refraction. All detail lies in the bottom edge or
        // softly behind the title; the top corners remain visually quiet.
        const wash=(a,b,stops,alpha)=>{
            const g=ctx.createLinearGradient(0,a,0,b);
            for(const [p,c] of stops)g.addColorStop(p,c);
            ctx.globalAlpha=alpha;ctx.fillStyle=g;ctx.fillRect(0,a,w,b-a);
        };
        const haze=(cx,y,r,s,c,a)=>{
            ctx.save();ctx.translate(cx,y);ctx.scale(r,s);light(ctx,0,0,1,c,a);ctx.restore();
        };
        const accent=design!=="line";
        if(accent){
            ctx.save();ctx.beginPath();ctx.rect(0,0,w,h);ctx.clip();
            wash(0,h,[[0,tint+"00"],[.62,tint+"21"],[1,tint+"53"]],bright ? .73 : .95);
            haze(x,h*.95,w*.44,h*.95,colors?.skill||second,bright ? .28 : .35);
            haze(w*.27,h,w*.39,h*1.28,colors?.accent||tint,bright ? .23 : .37);
            ctx.restore();
            wash(h,h+16,[[0,dark+"4C"],[1,dark+"00"]],bright ? .4 : .6);
        }
        const contour=ctx.createLinearGradient(0,0,w,0);
        const rim=colors?.accent||tint;
        for(const [p,c] of [[0,tint+"00"],[.08,rim+"47"],[.32,tint+"D9"],[.53,second+"B1"],[offset,metal],[.91,rim+"85"],[1,tint+"00"]])contour.addColorStop(p,c);
        ctx.beginPath();ctx.moveTo(0,edge);ctx.lineTo(w,edge);line(ctx,contour,.96);
        if(motif)pinArt(ctx,motif,w*.53,edge+1,bright?"#f9f9ff":"#171629",tint,metal);
        if(!accent || w<420) return;
        ctx.beginPath();ctx.moveTo(w*.08,h-.75);
        ctx.bezierCurveTo(w*.37,h-1,w*.37,h-20,x,h-4);
        ctx.bezierCurveTo(w*.82,h+2,w*.85,h-3,w*.93,h-5);
        line(ctx,contour,.58,.85);
        ctx.beginPath();ctx.moveTo(w*.13,h-8);
        ctx.bezierCurveTo(w*.32,h+2,w*.50,h-1,x,h-4);
        ctx.bezierCurveTo(w*.78,h-6,w*.82,h-5,w*.93,h-2);
        line(ctx,contour,.63,.8);
        if(design==="lunar"){
            ctx.beginPath();ctx.moveTo(w*.32,h-1);
            ctx.bezierCurveTo(w*.56,h-5,w*.61,h-17,w*.77,h-2);line(ctx,contour,.51,.8);
            // Fine calibration ticks run only along the bottom seam.
            ctx.beginPath();
            for(let i=-8;i<=8;i++)if(i){
                const u=x+i*9;
                ctx.moveTo(u,edge);ctx.lineTo(u,edge-(i%4 ? 2.4 : 4.4));
            }
            line(ctx,metal,.55,.75);
        }
        for(let i=1;i<30;i++){
            const u=(.618033988*i)%1;
            const y=(i*37)%21;
            ctx.beginPath();ctx.arc(w*(.1+.8*u),h-3-y*.64,i%4===0 ? .94 : .56,0,Math.PI*2);
            ctx.globalAlpha=(1-y*.04)*.76;ctx.fillStyle=i%3===0?metal:second;ctx.fill();
        }
        haze(x,edge-2,Math.min(100,w*.16),8,metal,.72);
        spark(ctx,x,h-4.5,5.5,metal,1);
        spark(ctx,x+24,h-5.6,2.2,metal,.86);
        spark(ctx,w*.32,h-9,2.9,metal,.92);
    }

    const floatingTone = {};
    function lightSurface(canvas, floating) {
        // CSS custom properties may be oklch(), color-mix() or inherited.
        // Resolve the actual surface and sample only when that color changes.
        const surfaceColor = floating ? getComputedStyle(floating).backgroundColor : getComputedStyle(canvas).color;
        if (canvas.surfaceColor === surfaceColor) return canvas.bright;
        canvas.surfaceColor = surfaceColor;
        const chip = document.createElement("canvas");
        chip.width = chip.height = 1;
        const brush = chip.getContext("2d", { willReadFrequently: true });
        if (!brush) return;
        brush.fillStyle = surfaceColor;
        brush.fillRect(0, 0, 1, 1);
        const [r, g, b] = brush.getImageData(0, 0, 1, 1).data;
        canvas.bright = .213*r + .715*g + .072*b > 140;
        return canvas.bright;
    }

    // Anchor the iris behind the dock, never over buttons or scrolling content.
    let orbit, orbitTimer;
    function setOrbitContrast(canvas) {
        canvas.style.filter = lightSurface(canvas) ? "invert(1) hue-rotate(180deg)" : "";
    }
    function stopOrbit() {
        clearTimeout(orbitTimer);
        orbitTimer = 0;
        orbit?.remove();
        orbit = null;
        chart = null;
    }
    function paintOrbit(picture) {
        const art = sidebar.art;
        if (orbit && !orbit.isConnected) stopOrbit();
        if (!orbit) {
            orbit = document.createElement("canvas");
            orbit.style.cssText = "display:block;width:100%;height:100%;color:var(--color-surface, Canvas)";
            orbit.addEventListener("contextrestored", event => {
                if (event.target !== orbit) return;
                chart = null;
                orbit.lastFrame = null;
                tickOrbit();
            });
            art.append(orbit);
            sidebar.data = sidebar.mask = sidebar.gradient = null;
            art.style.cssText = "inset:0";
            sidebar.wash.style.backgroundImage = "none";
        }
        setOrbitContrast(orbit);
        art.style.opacity = picture.strength / 100;
        const density = Math.min(devicePixelRatio, 1.5);
        const w = Math.max(1, Math.round(sidebar.frame.clientWidth * density));
        const h = Math.max(1, Math.round(sidebar.frame.clientHeight * density));
        if (orbit.width !== w || orbit.height !== h || frozen() !== orbit.frozen || (!orbitTimer && !frozen())) {
            orbit.frozen = frozen();
            if (orbit.width !== w) orbit.width = w;
            if (orbit.height !== h) orbit.height = h;
            orbit.lastFrame = null;
            tickOrbit();
        }
    }
    document.addEventListener("visibilitychange", () => { if (orbit) tickOrbit(); });
    function tickOrbit() {
        clearTimeout(orbitTimer);
        orbitTimer = 0;
        if (!orbit?.isConnected || document.hidden || forcedColors.matches || orbit.width < 2 || orbit.height < 2) return;
        const player=chatMovie.video;
        const time = player?.readyState >= 2 && !player.error && Math.abs(player.duration - 16) < .1
            ? player.currentTime : performance.now() / 1000;
        const frame = stillFrame() ? 5.5 : background() ? (orbit.lastFrame ?? 5.5) : time % 16;
        if (frame !== orbit.lastFrame) {
            const context = orbit.getContext("2d", { alpha: false });
            if (!context) return;
            drawOrbit(context, frame);
            orbit.lastFrame = frame;
        }
        if (frozen()) chart = null;
        else orbitTimer = setTimeout(tickOrbit, 1000 / (document.hasFocus() ? 24 : current?.workspace?.autoMotion===true ? 8 : 12));
    }
    // The engraved chart, atmosphere and guide stars never move. Keep one
    // unmounted backing plate per viewport, restoring only the two moving ends.
    let chart;
    const tau=Math.PI*2, gold="#ffda9e", pearl="#fff5df", iris="#b6a1ff", blue="#94bffd";
    function disk(c,x,y,r,color,a) {
        c.beginPath(); c.arc(x,y,r,0,tau);
        c.fillStyle=color; c.globalAlpha=a; c.fill();
    }
    function line(c,color,a,width=1) {
        c.strokeStyle=color; c.globalAlpha=a; c.lineWidth=width; c.stroke();
    }
    function light(c,x,y,r,color,a) {
        const g=c.createRadialGradient(x,y,0,x,y,r);
        g.addColorStop(0,color); g.addColorStop(.42,color+"65"); g.addColorStop(1,color+"00");
        c.fillStyle=g; c.globalAlpha=a; c.fillRect(x-r,y-r,r*2,r*2);
    }
    function spark(c,x,y,r,color,a) {
        c.save(); c.translate(x,y); c.scale(r,r*1.32); c.beginPath();
        c.moveTo(0,-1);
        c.bezierCurveTo(.07,-.21,.13,-.1,1,0);
        c.bezierCurveTo(.13,.1,.07,.21,0,1);
        c.bezierCurveTo(-.07,.21,-.13,.1,-1,0);
        c.bezierCurveTo(-.13,-.1,-.07,-.21,0,-1);
        c.fillStyle=color; c.globalAlpha=a; c.fill();
        c.restore();
    }
    function dial(c,cx,cy,r,i,amount) {
        c.beginPath();
        for(let j=0;j<amount;j++){
            const a=tau*j/amount;
            if(j%12!==i&&i>=0)continue;
            const x=Math.cos(a),y=Math.sin(a),length=i===0?7:i<0?2:4;
            c.moveTo(cx+x*r,cy+y*r);
            c.lineTo(cx+x*(r+length),cy+y*(r+length));
        }
        line(c,i===0?gold:blue,i===0?.78:i<0?.36:.55,i===0?1.15:.85);
    }
    function chartAt(width,height) {
        const plate=document.createElement("canvas");
        plate.width=width; plate.height=height;
        const c=plate.getContext("2d",{alpha:false});
        if(!c)return;
        const scale=Math.min(width/300,height/690);
        const w=width/scale,h=height/scale,cx=w-115,cy=Math.min(164,h*.21);
        const ex=w-96,ey=h-136;
        c.setTransform(scale,0,0,scale,0,0);
        const base=c.createLinearGradient(0,0,0,h);
        base.addColorStop(0,"#161630");base.addColorStop(.4,"#0e1225");base.addColorStop(.67,"#0a1221");base.addColorStop(1,"#1a1535");
        c.fillStyle=base;c.fillRect(0,0,w,h);
        light(c,cx,cy,187,"#5a4c98",.48);
        light(c,w,h*.47,234,"#394c87",.29);
        light(c,ex,ey,236,"#61428f",.53);
        light(c,0,h-57,159,"#3d5a89",.35);
        // Quiet, deterministic star field. Alignments stay fixed as the
        // renderer switches from a still to a video-synchronized preview.
        let state=1729;
        const random=()=>((state=Math.imul(state,1664525)+1013904223>>>0)/4294967296);
        for(let i=0;i<226;i++){
            const x=w*random(), y=h*random(), a=(.19+random()*.57)*(.24+.76*x/w);
            disk(c,x,y,.38+random()*.83,i%4?blue:gold,a);
            if(i%26===0)spark(c,x,y,3.45,pearl,a);
        }
        // Bowed meridians cross only the quieter middle of the panel.
        for(let i=0;i<5;i++){
            c.beginPath();c.ellipse(w*.72,h*.54+(i-2)*20,w*.92,h*.165,-.67,0,tau);
            line(c,i===2?gold:iris,i===2?.21:i%2?.13:.075,i===2?.92:.67);
        }
        c.beginPath();c.moveTo(cx,cy+102);
        c.bezierCurveTo(w*.97,h*.41,w*.35,h*.55,ex,ey-61);
        c.setLineDash([1.25,4]);line(c,iris,.58,.89);c.setLineDash([]);
        const points=[[.29,.385],[.46,.415],[.45,.462],[.62,.491],[.84,.45],[.88,.506],[.75,.539],[.62,.491],[.47,.565],[.23,.58],[.11,.646]];
        c.beginPath();
        for(const [x,y] of points)c.lineTo(w*x,h*y);
        line(c,blue,.32,.79);
        for(let i=0;i<points.length;i++){
            const [x,y]=points[i], color=i%2?blue:gold;
            disk(c,w*x,h*y,1.75,color,.67);
            if(i===1||i===4||i===8){
                light(c,w*x,h*y,11,color,.48);spark(c,w*x,h*y,4.55,pearl,.83);
                c.beginPath();c.arc(w*x,h*y,7.4,0,tau);line(c,color,.35,.77);
            }
        }
        // Fine graduation, sockets and opposing crescent ornaments.
        c.save();c.translate(cx,cy);
        const ring=(r,a,b,color,alpha,width=.85)=>{
            c.beginPath();c.arc(0,0,r,a,b);line(c,color,alpha,width);
        };
        ring(78,0,tau,iris,.45);ring(72,0,tau,blue,.26);
        ring(45,0,tau,gold,.22);ring(41,0,tau,blue,.26);
        dial(c,0,0,81,-1,120);dial(c,0,0,81,0,120);dial(c,0,0,81,6,120);
        for(let i=0;i<4;i++){
            const q=i*Math.PI/2;
            ring(92,q+.18,q+1.39,gold,.52);
            ring(96,q+.32,q+1.25,blue,.27);
            c.save();c.rotate(q);
            c.beginPath();c.moveTo(86,0);c.lineTo(93,3.3);c.lineTo(104,0);c.lineTo(93,-3.3);c.closePath();
            line(c,gold,.87,.88);disk(c,93,0,1.4,pearl,.9);
            c.beginPath();c.moveTo(22,-.04);c.lineTo(73,0);line(c,iris,.24,.64);
            c.restore();
            const a=q+Math.PI/4;disk(c,92*Math.cos(a),92*Math.sin(a),1.85,gold,.9);
        }
        for(let i=0;i<8;i++){
            const a=(i+.5)*Math.PI/4, x=62*Math.cos(a), y=62*Math.sin(a);
            c.save();c.translate(x,y);c.rotate(a);
            c.beginPath();c.arc(0,0,4,0,tau);line(c,pearl,.56,.8);
            if(i>0){
                const m=1-Math.abs(4-i)*.25;
                c.beginPath();c.arc(0,0,3.7,-Math.PI/2,Math.PI/2);
                c.bezierCurveTo(4.9*(1-2*m),3.7,4.9*(1-2*m),-3.7,0,-3.7);
                c.fillStyle=gold;c.globalAlpha=.82;c.fill();
            }
            c.restore();
        }
        light(c,0,0,59,"#9771fc",.47);
        c.restore();
        // The left edge is deliberately subdued under the fixed project labels.
        const shade=c.createLinearGradient(0,0,w*.72,0);
        shade.addColorStop(0,"#10142bba");shade.addColorStop(.62,"#10142b4a");shade.addColorStop(1,"#10142b00");
        c.globalAlpha=1;c.fillStyle=shade;c.fillRect(0,0,w,h);
        // A stationary plinth keeps the lower gemstone on a stable horizon.
        for(const r of [57,67,76]){
            c.beginPath(); c.arc(ex,ey,r,.42,Math.PI-.42);
            line(c,r===67?gold:iris,r===67?.48:.3,.85);
            c.beginPath(); c.arc(ex,ey,r,Math.PI+.42,tau-.42);
            line(c,r===67?gold:iris,r===67?.48:.3,.85);
        }
        dial(c,ex,ey,60,-1,84);
        for(let i=-1;i<=1;i+=2)spark(c,ex,ey+i*76,4.8,gold,.91);
        // Let the ribbon recede beneath the project names and timestamps.
        const ribbons=[iris,blue,gold].map(color=>{
            const g=c.createLinearGradient(-ex,0,w-ex,0);
            g.addColorStop(0,color+"38");g.addColorStop(.37,color+"5c");
            g.addColorStop(.62,color);g.addColorStop(.75,color);g.addColorStop(1,color+"79");
            return g;
        });
        return {plate,scale,cx,cy,ex,ey,ribbons,top:Math.ceil((cy+112)*scale),bottom:Math.floor((ey-108)*scale)};
    }
    function drawOrbit(c,t) {
        const {width,height}=c.canvas;
        const changed=!chart||chart.plate.width!==width||chart.plate.height!==height;
        if(changed)chart=chartAt(width,height);
        if(!chart)return;
        const {plate,scale,cx,cy,ex,ey,ribbons,top,bottom}=chart;
        c.setTransform(1,0,0,1,0,0);
        c.globalAlpha=1;
        if(changed)c.drawImage(plate,0,0);
        else{
            // Integer copy boundaries avoid an antialias seam at fractional DPI.
            const left=Math.max(0,Math.floor((cx-113)*scale));
            c.drawImage(plate,left,0,width-left,top,left,0,width-left,top);
            c.drawImage(plate,0,bottom,width,height-bottom,0,bottom,width,height-bottom);
        }
        const {sin,cos}=Math,u=t*tau/16;
        const smooth=(a,b)=>{const x=Math.max(0,Math.min(1,(t-a)/(b-a)));return x*x*(3-2*x)};
        const bloom=smooth(3.8,4.96)-smooth(7.78,8.95);
        const awake=1-smooth(9.83,10.88)+smooth(12.85,13.95);
        const pulse=.5+.5*sin(2*u),power=.32+.68*awake;
        c.setTransform(scale,0,0,scale,0,0);
        c.save();c.translate(cx,cy);
        light(c,0,0,46,gold,(.32+.22*bloom)*power);
        // Preserve the two synchronized states in the 16 second Astra loop.
        for(let i=0;i<2;i++){
            if(i&&!bloom)continue;
            c.save();c.rotate(i?.56+.16*bloom:-.34+.08*sin(u));
            const a=power*(i?bloom:1),rx=i?87:104,ry=(i?24:19)+6*bloom;
            const color=i?iris:gold,q=(i?-2:1)*u;
            c.beginPath();c.ellipse(0,0,rx,ry,0,0,tau);
            line(c,color,a*.82,1.3);
            c.beginPath();c.ellipse(0,0,rx,ry,0,q-.52,q);
            line(c,pearl,a*.82,1.7);
            const x=rx*cos(q),y=ry*sin(q);
            light(c,x,y,9.5,color,.72*a);disk(c,x,y,3.8,color,a);disk(c,x,y,1.85,pearl,a);
            disk(c,-x,-y,2.4,pearl,a*.83);
            c.restore();
        }
        c.save();c.rotate(-u*.5);
        spark(c,0,0,21+bloom*4,iris,.84*power);
        c.restore();
        spark(c,0,0,17+4*pulse+4*bloom,gold,power);
        spark(c,0,0,9,pearl,power);
        disk(c,0,0,2.8,pearl,power);
        c.restore();
        // Smooth Bézier light ribbons replace thousands of wave vertices.
        c.save(); c.translate(ex,ey);
        for(let i=0;i<3;i++){
            const color=ribbons[i];
            const a=60+15*sin(u+i*2),b=30+25*cos(u+i*2),d=74+15*cos(u+i*2);
            c.beginPath();c.moveTo(-ex,a);
            c.bezierCurveTo(-ex*.73,b,-68,d,0,0);
            c.bezierCurveTo(37,-46,58,-b,98,-a);
            line(c,color,.11,9);line(c,color,.24,3);line(c,color,i===2?.94:.7,1.25);
            for(let j=0;j<7;j++){
                const x=(j/7+t/16)%1,k=1-x;
                const px=-ex*k*k*k-3*ex*.73*k*k*x-3*68*k*x*x,py=a*k*k*k+3*b*k*k*x+3*d*k*x*x;
                const alpha=.82*Math.min(1,k*5,x*8);
                if(!j)spark(c,px,py,5,pearl,alpha*(.25+.75*x));
                else disk(c,px,py+sin(j*3+i)*11,j%3?.97:1.6,color,alpha);
            }
        }
        c.translate(0,4*sin(2*u));
        light(c,0,0,83,"#aa70ff",.61+.19*bloom);
        const radius=53+6*bloom,tilt=-.29+.07*sin(u);
        function arc(start) {
            c.beginPath();c.ellipse(0,0,radius,12,tilt,start,start+Math.PI);
            line(c,gold,.94,1.12);
        }
        arc(Math.PI);
        c.beginPath();c.moveTo(0,-53);c.lineTo(31,-3);c.lineTo(0,53);c.lineTo(-31,-3);c.closePath();
        line(c,gold,.84,1);
        // Independently lit facets preserve the crystal's depth while it turns.
        const step=tau/6;
        for(let i=0;i<6;i++){
            const q=u+i*step;
            if(cos(q+step/2)<=0)continue;
            const highlight=.5+.5*cos(q+step/2+.94);
            for(let side=-1;side<=1;side+=2){
                c.beginPath();c.moveTo(0,side*40);
                c.lineTo(23*sin(q),6*cos(q)-4);
                c.lineTo(23*sin(q+step),6*cos(q+step)-4);c.closePath();
                const facet=c.createLinearGradient(0,side*40,0,0);
                facet.addColorStop(0,side<0?pearl:"#8270d8");facet.addColorStop(1,side<0?"#ab7aff":"#49227d");
                c.fillStyle=facet;c.globalAlpha=.72+.28*highlight;c.fill();
                c.fillStyle=side<0?pearl:iris;c.globalAlpha=.69*highlight**4;c.fill();
                line(c,side<0?gold:iris,.74,.85);
            }
        }
        arc(0);
        light(c,0,-2,21,gold,.54);
        spark(c,0,-2,8+2*pulse+3*bloom,pearl,.9);
        c.restore();
    }

    function paintIris(layer, picture, rect) {
        const art = layer.art.style;
        const width = rect.width * picture.zoom / 100;
        const height = width * picture.dimensions.height / picture.dimensions.width;
        const units = layer.frame.clientWidth / rect.width || 1;
        const left = Math.max(rect.width-width, Math.min(0,rect.width*.62-width*.753));
        if (layer.data !== picture.data) {
            art.backgroundImage = 'url("' + picture.data + '")';
            layer.data = picture.data;
        }
        art.inset = "0";
        art.filter = "none";
        art.opacity = picture.strength / 100;
        art.backgroundSize = width*units+"px "+height*units+"px";
        art.backgroundPosition = left*units+"px "+(rect.height-height)*units+"px";
        art.maskImage = "linear-gradient(to top,black 0px,black "+height*units*.55+"px,transparent "+height*units+"px)";
        layer.wash.style.backgroundImage = "none";
        layer.gradient = layer.mask = null;
    }

    const readLevel=()=>Math.max(current.workspace?.longRead===true?90:0,current.reading??0);
    const readSpan=()=>Math.max(current.workspace?.longRead===true?72:0,current.readWidth??58);
    function readingMask(width, strength) {
        // Match StudioPreview.Paint. When text reaches the margins, carry
        // the user's protection to the edges. Leave the sides of a wide
        // panorama exposed and soften only the transition on strong images.
        const protect = readLevel()/100;
        const rim = (100-readSpan())/2;
        const narrow = Math.max(0, Math.min(1, (1160 - width) / 360));
        const edge = protect * .94 * narrow * (2 - narrow);
        const shoulder = edge + (protect - edge) * (.5 + Math.max(0, Math.min(.3, (strength - 50) / 100)));
        const stop = (amount, at) => "rgba(0,0,0," + (1 - amount) + ") " + at + "%";
        return "linear-gradient(90deg," + [
            stop(edge, 0), stop(shoulder, rim / 2), stop(protect, rim),
            stop(protect, 100 - rim), stop(shoulder, 100 - rim / 2), stop(edge, 100)
        ].join(",") + ")";
    }

    // Right-weighted illustrations use the spare margin of the conversation.
    // Keep the actual image aspect ratio. Short windows and narrow panes
    // fall back to the user's regular framing and reading protection.
    function portraitFrame(picture, rect, units, bleed) {
        if (!current.workspace?.framing || picture.data.movie || picture.duo) return;
        const w=rect.width*units, h=rect.height*units;
        const aspect=picture.dimensions.width/picture.dimensions.height;
        if(w<1000 || h<450 || aspect<1.28 || aspect>2.6)return;
        const lane=Math.max(128,(w-760)*.5);
        const size=current.workspace.portraitScale;
        const scale=Number.isFinite(size)&&size>0?Math.max(.75,Math.min(1.25,size*.01)):1;
        const width=Math.min(h*.99*aspect,w*.91,Math.max(512,lane*2.58)*scale);
        const height=width/aspect;
        const top=(h-height)*.48;
        const x=w-width+bleed, y=top+bleed;
        const fit=Math.min(1,Math.max(0,(w-970)/230));
        const protect=readLevel()*.01;
        const ramp=1-protect*(1-fit*.24);
        const mid=(1-protect)*(1-protect*.62);
        const end=Math.max(x+width*.33,w-Math.min(lane,w*(100-readSpan())*.005)+bleed);
        const edge=Math.min(width*.15,lane*.38,w+bleed-end);
        const horizontal="linear-gradient(90deg, transparent "+x+"px, rgba(0,0,0,"+
            mid+") "+(x+width*.33)+"px, rgba(0,0,0,"+mid+") "+end+
            "px, rgba(0,0,0,"+(ramp+fit*(1-ramp))+") "+(end+edge)+"px)";
        const vertical="linear-gradient(180deg, transparent "+y+"px, black "+(y+height*.19)+
            "px, black "+(y+height*.73)+"px, transparent "+(y+height)+"px)";
        return {width,height,x,y,margin:Math.min(370,lane-45,h*.44),mask:horizontal+","+vertical};
    }

    // An etched planisphere in the unused left margin. Coordinates and hues
    // are internal constants. Rasterized once by the compositor at CSS scale.
    /* dragon:motif-library */
    function currentMotif(preference){
        const id=preference??current?.workspace?.motif;
        return id==="sakura" || id==="ripple" || id==="leaf" || id==="crystal" || id==="voyage" || id==="radio" || id==="luna" || id==="soda" || id==="koi" || id==="kite" || id==="paper" || id==="duet" ? id : "";
    }
    function skyChart(iris,glow,gilt,strength){
        const svg='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 330 540">'+
          '<defs><path id="s" d="M0-10 Q1-1 8 0 Q1 1 0 10 Q-1 1-8 0 Q-1-1 0-10"/></defs>'+
          '<g opacity="'+strength.toFixed(3)+'">'+
          '<g fill="none" stroke="'+iris+'" stroke-width=".9" opacity=".43">'+
          '<path d="M-21 16 Q267 55 207 273 T-13 514 M-8 55 Q320 131 176 345 T-18 493"/>'+
          '<circle r="183" cy="269" cx="7" stroke-dasharray="1 8"/>'+
          '<circle r="175" cy="269" cx="7"/><circle r="158" cy="269" cx="7" stroke-dasharray="56 8 4 9 13 240"/>'+
          '<path d="M2 403 68 350 93 266 166 237 204 151 258 125 M93 266 47 228 68 194 42 160" stroke="'+glow+'"/>'+
          '<ellipse cx="89" cy="265" rx="169" ry="23" transform="rotate(-29 89 265)"/></g>'+
          '<g fill="none" stroke="'+glow+'" opacity=".6"><circle r="24" cx="93" cy="266"/>'+
          '<circle r="30" cx="93" cy="266" stroke-dasharray="1 4"/><circle r="9" cx="204" cy="151"/>'+
          '<path d="M93 206v120 M54 266h78 M28 350h35 M68 315v29"/></g>'+
          '<g fill="'+gilt+'"><use href="#s" transform="translate(93 266) scale(1.7)"/>'+
          '<use href="#s" x="68" y="350"/><use href="#s" x="204" y="151"/>'+
          '<use href="#s" transform="translate(152 412) scale(.53)"/>'+
          '<circle r="2" cx="47" cy="228"/><circle r="2" cx="166" cy="237"/><circle r="1.7" cx="258" cy="125"/>'+
          '<circle r="1.7" cx="68" cy="194"/><circle r="1.9" cx="42" cy="160"/></g>'+
          '<g fill="'+glow+'"><circle r="1" cx="196" cy="83"/><circle r="1.6" cx="289" cy="210"/>'+
          '<circle r="1.5" cx="35" cy="411"/><circle r="1" cx="238" cy="355"/><circle r="1.3" cx="157" cy="305"/>'+
          '<path d="M181 251a18 18 0 0 0 0 36 14 18 0 0 1 0-36Z"/></g></g></svg>';
        return 'url("data:image/svg+xml,'+encodeURIComponent(svg)+'")';
    }

    // This is an immutable decorative surface behind the document. No new
    // event targets, image canvases, scroll listeners or animation loops.
    function portraitAtmosphere(layer, picture, framed) {
        if(layer!==chat)return;
        const hue=current.crown?.hue;
        const style=current.workspace?.mode;
        const level=framed && style!=="off" ? picture.strength*.01*(style==="quiet"?.45:1)*decorFactor(current.workspace) : 0;
        const tint=Object.hasOwn(crowns,hue)?crowns[hue]:crowns.dawn;
        const [first,second,accent]=tint[layer.frame.bright?1:0];
        const colors=appearance(layer.frame.bright);
        const detail=level && framed.margin>=150;
        const motif=currentMotif();
        const stamp=level?[motif,first,second,level,framed.height,detail&&framed.margin,colors?.accent,colors?.skill].join("/"):"";
        if(layer.ambience===stamp)return;
        layer.ambience=stamp;
        if(!level) { layer.frame.style.background="";return; }
        const tone=(c,a)=>"color-mix(in srgb,"+c+" "+(a*level)+"%,transparent)";
        const r=framed.height*.56;
        const ring=(x,y,scale,opacity)=>{
            const c=tone(second,opacity);
            return "radial-gradient(circle "+(r*scale)+"px at "+x+"% "+y+"%, transparent calc(100% - 1.2px),"+c+" calc(100% - .6px),transparent 100%)";
        };
        const layers=[
            ring(99,47,1,49),ring(99,47,1.033,21),
            "radial-gradient(ellipse 38% 70% at 100% 47%,"+tone(first,40)+",transparent)",
            "radial-gradient(ellipse 32% 47% at 98% 77%,"+tone(colors?.skill||second,18)+",transparent)",
            "radial-gradient(ellipse 23% 63% at 0% 12%,"+tone(colors?.accent||first,16)+",transparent)",
            "radial-gradient(ellipse 53% 21% at 30% 100%,"+tone(accent,9)+",transparent)"
        ];
        if(detail){
            const strength=level*(layer.frame.bright?.55:.63);
            const chart=motif?motifChart(motif,first,second,accent,strength):skyChart(first,second,accent,strength);
            layers.unshift(chart+" left center/"+framed.margin+"px auto no-repeat");
        }
        layer.frame.style.background=layers.join(",");
    }

    function pairMask(base, rect, crop, units, bleed) {
        const masks=[base], bounds=crop.duo;
        function feather(orientation, start, length, min, max, inset, fraction) {
            const stops=[];
            const at=p=>((start-inset+length*p)*units+bleed).toFixed(2)+"px";
            if (start>min+.25) stops.push("transparent "+at(0),"black "+at(fraction));
            if (start+length<max-.25) stops.push("black "+at(1-fraction),"transparent "+at(1));
            if (stops.length) masks.push("linear-gradient("+orientation+","+stops.join(",")+")");
        }
        feather("90deg", crop.x,crop.width,bounds.left,bounds.right,rect.left,.07);
        feather("180deg",crop.y,crop.height,bounds.top,bounds.bottom,rect.top,.12);
        return masks.join(",");
    }
    function paint(layer, picture, rect, crop, fade) {
        const art = layer.art.style;
        const units = parseFloat(getComputedStyle(layer.frame).width) / rect.width || 1;
        const bleed = picture.blur * 2;
        if (layer.data !== picture.data) {
            art.backgroundImage = `url("${picture.data.poster || picture.data}")`;
            layer.data = picture.data;
        }
        if(layer===chat)paintMovie(chatMovie,picture.data,crop,rect,units,bleed);
        if(layer===sidebar && current.mode==="independent")
            paintMovie(sideMovie,picture.data,crop,rect,units,bleed);
        if (layer === sidebar && current.mode === "shared" && picture.data.movie)
            updateStrip(rect, crop, units, bleed);
        art.opacity = picture.strength / 100;
        const alpha = 1 - (current.frost ?? 0) * .0036;
        const framed=layer===chat && portraitFrame(picture,rect,units,bleed);
        portraitAtmosphere(layer,picture,framed);
        const baseMask = framed ? framed.mask : (layer === chat || layer === chatJoin)
            ? readingMask(rect.width * units, picture.strength)
            : "linear-gradient(rgba(0,0,0,"+alpha+"),rgba(0,0,0,"+alpha+"))";
        const mask=crop.duo ? pairMask(baseMask,rect,crop,units,bleed) : baseMask;
        if (layer.mask !== mask) {
            art.maskImage = mask; art.maskComposite = framed || crop.duo ? "intersect" : ""; layer.mask = mask;
        }
        art.filter = picture.blur ? `blur(${picture.blur}px)` : "";
        art.inset = `-${bleed}px`;
        art.backgroundSize = framed ? framed.width+"px "+framed.height+"px" : `${crop.width * units}px ${crop.height * units}px`;
        art.backgroundPosition = framed ? framed.x+"px "+framed.y+"px" : `${(crop.x - rect.left) * units + bleed}px ${(crop.y - rect.top) * units + bleed}px`;
        const start = fade.start - rect.top;
        const top = fade.top - rect.top;
        const bottom = rect.bottom - fade.bottom;
        const join = fade.top > fade.start
            ? `color-mix(in srgb, ${fade.chromeColor} 94%, ${fade.topColor}) ${top * units}px,`
            : "";
        // The portrait fades to the native surface before it reaches the
        // footer. A full-strength panorama sample would leave a separate band.
        const footerColor=framed?"color-mix(in srgb,"+surface+" 87%,"+fade.bottomColor+")":fade.bottomColor;
        // The thin project strip uses subdued native text. Keep that final
        // line on the same base as the controls, even above a bright coat.
        const footing = crop.duo && (layer===chat || layer===sidebar)
            ? `linear-gradient(to top, ${surface} ${bottom*units+36}px, transparent ${bottom*units+70}px),` : "";
        const wash = footing+`linear-gradient(to bottom,
            ${fade.chromeColor} ${start * units}px,
            ${join}
            color-mix(in srgb, ${fade.chromeColor} 60%, ${fade.topColor}) ${(top + 24) * units}px,
            color-mix(in srgb, ${fade.topColor} 95%, transparent) ${(top + 46) * units}px,
            color-mix(in srgb, ${fade.topColor} 80%, transparent) ${(top + 46 + (fade.topDepth-46)*.24) * units}px,
            color-mix(in srgb, ${fade.topColor} 44%, transparent) ${(top + 46 + (fade.topDepth-46)*.52) * units}px,
            color-mix(in srgb, ${fade.topColor} 12%, transparent) ${(top + 46 + (fade.topDepth-46)*.80) * units}px,
            transparent ${(top + fade.topDepth) * units}px),
            linear-gradient(to top,
            color-mix(in srgb, ${footerColor} 82%, transparent) ${bottom * units}px,
            color-mix(in srgb, ${footerColor} 60%, transparent) ${(bottom + fade.bottomDepth * .32) * units}px,
            color-mix(in srgb, ${footerColor} 20%, transparent) ${(bottom + fade.bottomDepth * .68) * units}px,
            transparent ${(bottom + fade.bottomDepth) * units}px)`;
        if(layer.gradient!==wash){layer.wash.style.backgroundImage=wash;layer.gradient=wash;}
    }

    const schedule = () => {
        if (!queued && !document.hidden && (current?.chat?.enabled || current?.sidebar?.enabled))
            queued = requestAnimationFrame(sync);
    };
    motion.addEventListener("change", () => {
        if(motion.matches)stopPressure();
        for(const track of movies)if(stillFrame(track))releaseMovie(track);
        schedule();
    });
    function windowFocusChanged(){
        if(current?.workspace?.motionPolicy!=="foreground")return;
        if(background())stopPressure();
        movies.forEach(playWhenVisible);
        schedule();
    }
    window.addEventListener("blur",windowFocusChanged);
    window.addEventListener("focus",windowFocusChanged);
    const resize = new ResizeObserver(schedule);
    const inlineTags = new Set(["SPAN", "BR", "CODE", "STRONG", "EM", "B", "I"]);
    const shellClasses = `${transcript}, ${composer}, ${dockParts}`;
    // Only skip a Markdown edit under a transcript, never inside an embedded
    // surface. Inspect the changed subtrees (including detached ones), not the
    // message history. Unknown tags such as img, textarea or style require sync.
    const streamBoundary = `${shellClasses}, ${dotContent}, ${nativeShade}, ${explicitFlyout}, ${panelLimit},
        .app-shell-left-panel, [data-app-shell-active-page], [data-app-shell-main-surface], [data-app-shell-main-content-layout],
        [data-page-toolbar], [data-app-shell-header], [data-app-shell-fade], [role=toolbar], [role=main],
        [data-thread-scroll-footer], [data-composer-placement], [data-codex-composer-root],
        [contenteditable]:not([contenteditable=false]), [data-dragon-wallpaper-owner], [class~="bg-(--header-tint)"]`;
    const streamStructure = `${streamBoundary},
        :not(p,div,pre,span,code,strong,em,b,i,br,a,ol,ul,li,blockquote,h1,h2,h3,h4,h5,h6,hr,button,svg,path)`;
    function touchesStructure(node) {
        return node.nodeType === 1 && (node.matches(streamStructure) ||
            (node.childElementCount && node.querySelector(streamStructure)));
    }
    function needsInspection(node) {
        if (node.nodeType !== 1) return false;
        if (node.childElementCount || !inlineTags.has(node.tagName)) return true;
        // Preserve the inexpensive path for plain text wrappers and tokens.
        return node.attributes.length !== 0 &&
            (node.attributes.length !== 1 || !node.hasAttribute("class") || node.matches(shellClasses));
    }
    function changed(record, test) {
        return Array.prototype.some.call(record.addedNodes, test) ||
            Array.prototype.some.call(record.removedNodes, test);
    }
    const observer = new MutationObserver(records => {
        if (queued || document.hidden || forcedColors.matches || (!current?.chat?.enabled && !current?.sidebar?.enabled)) return;
        for (const record of records) {
            const target = record.target;
            if (target === style || target.closest?.(".dragon-wallpaper-layer")) continue;
            // Streaming text, inline tokens and cursors do not move the wallpaper.
            // ResizeObserver still handles the host changing size.
            if (record.type === "childList" && host?.isConnected && host.contains(target)) {
                if (!changed(record, needsInspection)) continue;
                if (target.closest('[data-markdown-text-style="assistant-message"], .markdown') &&
                    target.closest(streamBoundary)?.matches(transcript) && !changed(record, touchesStructure)) continue;
            }
            schedule();
            break;
        }
    });
    observer.observe(document.documentElement, {
        childList: true, subtree: true, attributes: true,
        // A Dot view may reuse its host and only toggle the page markers.
        attributeFilter: ["aria-hidden", "hidden", "inert", "data-app-shell-active-page", "data-page-toolbar", "data-app-shell-header", "src",
            "contenteditable", "data-composer-surface-variant", "data-thread-scroll-footer", "data-composer-placement",
            "data-codex-composer-root", "data-composer-body", "data-temporary-chat", "data-app-shell-fade",
            "role", "popover", "data-app-shell-floating-left-panel", "data-app-shell-trailing-sidebar",
            "data-orbit-profile-trigger", "data-orbit-profile", "data-orbit-message-parts", "data-orbit-thread-only"]
    });
    window.navigation?.addEventListener("currententrychange", schedule);
    window.addEventListener("popstate", schedule);
    window.addEventListener("hashchange", schedule);
    matchMedia("(prefers-color-scheme: dark)").addEventListener("change", schedule);
    const themeObserver = new MutationObserver(schedule);
    const themeAttributes = { attributes: true, attributeFilter: ["class", "style", "data-theme", "data-color-mode", "data-color-scheme", "data-appearance"] };
    let themeRoots = new Set();
    // A CSS transition can still expose the old color on the first frame.
    // Re-sample only our surfaces and shell roots when that transition settles.
    function finishTheme(event) {
        const node=event.target;
        if ((node===chat.frame || node===sidebar.frame || node===headerCanvas || themeRoots.has(node)) &&
            !event.pseudoElement && ["color","background-color","--color-surface","--color-text-foreground"].includes(event.propertyName))
            schedule();
    }
    document.addEventListener("transitionend", finishTheme);
    document.addEventListener("transitioncancel", finishTheme);
    function watchTheme(...panes) {
        // Watch inherited colors only on the hosts and their ancestry. A
        // subtree style/class observer would also see every streamed token.
        const next = new Set([document.documentElement, document.body].filter(Boolean));
        for (let node of panes) {
            while (node && !next.has(node)) {
                next.add(node);
                node = node.parentElement;
            }
        }
        if (next.size === themeRoots.size && [...next].every(node => themeRoots.has(node))) return;
        themeObserver.disconnect();
        for (const node of next) themeObserver.observe(node, themeAttributes);
        themeRoots = next;
    }
    watchTheme();
    forcedColors.addEventListener("change", () => {
        if (forcedColors.matches) clearMarks();
        else schedule();
    });
    document.addEventListener("load", event => {
        if (event.target instanceof HTMLImageElement && host?.contains(event.target)) schedule();
    }, true);

    // Reuse the launcher's existing layout poll. A healthy page needs no
    // searches, new timers or artwork transfers.
    function missingPaint(layer) {
        return layer.art.parentNode !== layer.frame || layer.wash.parentNode !== layer.frame;
    }
    function missingScope() {
        for(const attr of workspaceScopes){
            const roots=styled.get(attr);
            if(roots)for(const node of roots)
                if(!node.isConnected || !node.hasAttribute(attr) || !node.hasAttribute("data-dragon-tone"))return true;
        }
        return false;
    }
    // A renderer can reject every decode during a page transition. The
    // launcher has already sent this revision, so retry from the same data
    // on a later layout poll, even if neither picture could initially mount.
    let pendingDecode;
    // Never retain identifiers on the shared metrics object. The desktop tray
    // asks for this signal only when local task monitoring has been enabled.
    const localThread = /^\/local\/([a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12})\/?$/i;
    const excludedCard = panelLimit + ', [hidden], [inert], [aria-hidden=true], [aria-disabled=true], [data-state=closed], [data-app-shell-active-page=false], [data-thread-user-message-navigation-content], [data-turn-key], [data-message-id], .markdown, [contenteditable=true]';
    function onScreen(node) {
        if(!node.checkVisibility({opacityProperty:true,visibilityProperty:true}))return false;
        const box=node.getBoundingClientRect();
        return box.width>0 && box.height>0 && box.top<innerHeight && box.left<innerWidth && box.bottom>0 && box.right>0;
    }
    function withTraySignal() {
        if(current?.workspace?.taskOverview!==true || document.hidden)return measured;
        const route=location.pathname;
        const shell=route==="/" || route==="/index.html";
        const path=shell ? location.hash.slice(1).split("?")[0] : route;
        const id=localThread.exec(path)?.[1].toLowerCase();
        if(!id && (!shell || location.hash))return measured;
        const main=host?.isConnected?host:document;
        const footers=Array.from(main.querySelectorAll('[data-thread-scroll-footer="true"]'))
            .filter(el=>findHost(el) && !el.closest(excludedCard) && onScreen(el));
        if(footers.length!==1)return measured;
        // A memory router may keep the shell URL unchanged. Only Codex's
        // own fixed/progress portals count, never a generic conversation ID.
        // During navigation the old portal can coexist with the new route.
        let session=id;
        for(const node of footers[0].querySelectorAll('[data-above-composer-portal][data-above-composer-conversation-id]:is([data-above-composer-progress-content="true"],[data-above-composer-fixed-content-portal="true"])')){
            if(node.closest(excludedCard))continue;
            const value=node.getAttribute("data-above-composer-conversation-id").toLowerCase();
            if(!localThread.test("/local/"+value) || value.length!==36 || (session&&session!==value))return measured;
            session=value;
        }
        if(!session)return measured;
        let waiting=false;
        for(const card of footers[0].querySelectorAll('[data-codex-approval-surface="true"]')){
            if(card.closest(excludedCard) || !onScreen(card))continue;
            for(const btn of card.querySelectorAll('button:not(:disabled):not([aria-haspopup])')){
                if(btn.closest(excludedCard) || !onScreen(btn))continue;
                const b=btn.getBoundingClientRect();
                const hit=document.elementFromPoint(b.left+b.width/2,b.top+b.height/2);
                if(hit && btn.contains(hit)){waiting=true;break;}
            }
            if(waiting)break;
        }
        return {...measured,TaskSession:session,TaskWaiting:waiting,TaskFocused:document.hasFocus()};
    }
    function sampleMotion(){
        if(!measured)return;
        // Only count this instance's actual media elements. Other webviews,
        // transcript media and hardware decoder usage are outside this scope.
        const visible=!document.hidden && !forcedColors.matches;
        measured.DragonVisible=visible;
        measured.DragonFocused=visible && document.hasFocus();
        let videos=0,running=0;
        for(const track of movies)if(track.video?.isConnected){
            videos++;
            if(visible && moviePlaying(track) && !frozen(track))running++;
        }
        measured.DragonVideos=videos;
        measured.DragonPlaying=running>0;
        measured.DragonPlayingCount=running;
        if(current?.workspace?.energyMetrics)measured.MotionReason=motionReason();
    }
    function layout() {
        sampleMotion();
        if (!current || document.hidden || forcedColors.matches) return measured;
        if (pendingDecode && requested === current && performance.now() >= pendingDecode.due && !isDotPage()) {
            const next = { ...current };
            for (const field of ["chat", "sidebar"]) {
                if (current[field]) next[field] = { ...current[field] };
            }
            for (const field of pendingDecode.failed) next[field].enabled = true;
            void globalThis[key].set(next, pendingDecode).catch(() => {});
        }
        if (!current.chat?.enabled && !current.sidebar?.enabled) return withTraySignal();
        // Chromium can coalesce a quick pair of media or window changes.
        // Reconcile against the last actual paint on the normal status path,
        // even if no second change event arrived to restore the video.
        if (!measured || paintedReduced!==motion.matches || paintedBackground!==background() ||
            !style.isConnected || !style.sheet || !host?.isConnected || missingScope() ||
            (current.chat.enabled && (chat.frame.parentNode !== host || missingPaint(chat) || !host.hasAttribute(attributes.host))) ||
            (measured.SidebarPainted && (!sidebar.frame.isConnected || missingPaint(sidebar))) ||
            (headerCanvas && headerCanvas.parentNode!==chat.wash) || (orbit && !orbit.isConnected) || (strip && !strip.canvas.isConnected) ||
            movies.some(({video,layer})=>video && video.parentNode!==layer.art)) {
            if (!queued) {sync();sampleMotion();}
        }else for(const track of movies)if(track.video?.paused && !track.video.error && !frozen(track))playWhenVisible(track);
        return withTraySignal();
    }
    document.addEventListener("visibilitychange", () => {
        if (!document.hidden) schedule();
        else if (queued) { cancelAnimationFrame(queued); queued = 0; }
    });
    globalThis[key] = {
        revision,
        layout,
        async set(next, retry) {
            requested = next;
            pendingDecode = null;
            const failed = [];
            const round = retry ? retry.round + 1 : 0;
            for(const key of ["chat","sidebar"]) {
                const picture=next[key];
                if(!picture?.enabled || (key==="sidebar" && next.mode==="orbit"))continue;
                picture.data = next.images?.[key] ?? picture.data ??
                    (picture.hash && current?.[key]?.hash===picture.hash ? current[key].data : null);
                if(!picture.data)throw new Error("Artwork cache miss");
            }
            delete next.images;
            await Promise.all(["chat", "sidebar"].map(async key => {
                const picture = next[key];
                if (!picture?.enabled || (key==="sidebar" && next.mode==="orbit")) return;
                if (current?.[key]?.data === picture.data && current[key].dimensions) {
                    picture.dimensions = current[key].dimensions;
                    picture.colors = current[key].colors;
                    return;
                }
                // A renderer swap can abort the first decode. Retry locally
                // with a fresh image, keeping the MP4 in the renderer cache.
                let img;
                for (const delay of [0, 180, 650, 1500]) {
                    if (delay) await new Promise(resolve => setTimeout(resolve,delay));
                    if (requested !== next) return;
                    if (retry && (document.hidden || forcedColors.matches)) break;
                    img = new Image();
                    img.src = picture.data.poster || picture.data;
                    try { await img.decode(); break; }
                    catch { img = null; }
                }
                if (requested !== next) return;
                if (!img) { picture.enabled = false; failed.push(key); return; }
                picture.dimensions = { width: img.naturalWidth, height: img.naturalHeight };
                try {
                    const sample = document.createElement("canvas");
                    sample.width = sampleWidth;
                    sample.height = sampleHeight;
                    const context = sample.getContext("2d", { willReadFrequently: true });
                    if (context) {
                        context.drawImage(img, 0, 0, sampleWidth, sampleHeight);
                        picture.colors = context.getImageData(0, 0, sampleWidth, sampleHeight).data;
                    }
                } catch {
                    // Decoded artwork is still usable if the renderer cannot sample its colors.
                }
            }));
            if (requested !== next) return { applied: false };
            if (failed.length && round < 2) {
                pendingDecode = { failed, round, due: performance.now() + (round ? 6000 : 1500) };
            }
            for(const track of movies){
                const picture=next[track.key];
                if(!picture?.enabled || current?.[track.key]?.data!==picture.data ||
                    (track===sideMovie && next.mode!=="independent"))releaseMovie(track);
                track.failed=false;
            }
            appliedScheme=undefined;
            current = next;
            // If hidden during a retry, keep the result and the bounded retry
            // count. visibilitychange schedules the first visible paint.
            if (retry && document.hidden) return { applied: false };
            return sync();
        }
    };
    return globalThis[key].set(settings);
}
