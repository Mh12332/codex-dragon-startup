(settings) => {
    const key = "__codexDragonWallpaper";
    if (globalThis[key]) return globalThis[key].set(settings);

    const attributes = {
        host: "data-dragon-chat-host",
        positioned: "data-dragon-chat-positioned",
        clear: "data-dragon-chat-clear",
        scrolled: "data-dragon-under-header",
        nativeShade: "data-dragon-native-shade",
        image: "data-dragon-chat-image",
        sidebar: "data-dragon-sidebar-host",
        sidebarClear: "data-dragon-sidebar-clear",
        floating: "data-dragon-floating-sidebar",
        shared: "data-dragon-wallpaper-shared"
    };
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
    style.id = "dragon-chat-wallpaper-css";
    style.textContent = `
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
            mask-image: linear-gradient(to bottom,transparent max(0px,calc(var(--app-shell-header-height,var(--height-toolbar,46px)) - var(--dragon-thread-offset,0px))),black max(16px,calc(var(--app-shell-header-height,var(--height-toolbar,46px)) + 16px - var(--dragon-thread-offset,0px)))) !important;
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
            .dragon-wallpaper-layer > div:first-child { transition: opacity 160ms ease-out; }
        }
        [data-dragon-chat-image] { background-color: var(--color-surface, Canvas) !important; }
        @media (forced-colors: active), print { .dragon-wallpaper-layer { display: none !important; } }
    `;
    function makeLayer(id) {
        const frame = document.createElement("div");
        const art = document.createElement("div");
        const wash = document.createElement("div");
        frame.id = id;
        frame.className = "dragon-wallpaper-layer";
        frame.setAttribute("aria-hidden", "true");
        frame.append(art, wash);
        return { frame, art, wash };
    }
    const chat = makeLayer("dragon-chat-wallpaper");
    const sidebar = makeLayer("dragon-sidebar-wallpaper");
    const chatJoin = makeLayer("dragon-chat-wallpaper-top");
    const sideJoin = makeLayer("dragon-sidebar-wallpaper-top");
    // The dock samples only its visible strip from the chat's single decoder.
    const motion = matchMedia("(prefers-reduced-motion: reduce)");
    let player, strip, frameRequest;
    function clearStrip() {
        if (!strip) return;
        if (frameRequest != null) player.cancelVideoFrameCallback(frameRequest);
        frameRequest = null;
        strip.canvas.remove();
        strip = null;
    }
    function drawStrip() {
        if (!strip || !player || player.readyState < 2 || document.hidden) return;
        const { ctx, canvas, x, y, w, h } = strip;
        ctx.drawImage(player, x * player.videoWidth, y * player.videoHeight,
            w * player.videoWidth, h * player.videoHeight, 0, 0, canvas.width, canvas.height);
    }
    function nextFrame() {
        frameRequest = null;
        if (!strip || !player || document.hidden || player.paused) return;
        drawStrip();
        frameRequest = player.requestVideoFrameCallback(nextFrame);
    }
    function updateStrip(rect, crop, units, bleed) {
        if (!player?.requestVideoFrameCallback || !player.videoWidth || player.error) return;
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
        Object.assign(strip, { x: (rect.left - crop.x - padding) / crop.width,
            y: (rect.top - crop.y - padding) / crop.height, w, h });
        const width = Math.ceil(Math.min(w * player.videoWidth, rect.width * devicePixelRatio + 2 * bleed));
        const height = Math.ceil(Math.min(h * player.videoHeight, rect.height * devicePixelRatio + 2 * bleed));
        if (strip.canvas.width !== width) strip.canvas.width = width;
        if (strip.canvas.height !== height) strip.canvas.height = height;
        if (frameRequest == null) nextFrame();
        else drawStrip();
    }
    function releaseMovie() {
        if (!player) return;
        clearStrip();
        player.pause();
        player.removeAttribute("src");
        player.load();
        player.remove();
        player = null;
    }
    function playWhenVisible() {
        if (!player) return;
        if (document.hidden || !chat.frame.isConnected || motion.matches) player.pause();
        else if (player.paused && !player.error) player.play().catch(() => {});
    }
    function paintMovie(data, crop, rect, units, bleed) {
        if (!data.movie || motion.matches) { releaseMovie(); return; }
        if (!player) {
            player = document.createElement("video");
            player.muted = player.defaultMuted = player.loop = player.playsInline = true;
            player.disablePictureInPicture = true;
            player.disableRemotePlayback = true;
            player.tabIndex = -1;
            player.style.cssText = "position:absolute;max-width:none;max-height:none;object-fit:fill;pointer-events:none;visibility:hidden";
            const video = player;
            video.onplaying = () => {
                if (player !== video) return;
                video.style.visibility = "visible";
                if (strip && frameRequest == null) nextFrame();
                schedule();
            };
            video.onerror = () => {
                video.style.visibility = "hidden";
                if (player === video) clearStrip();
            };
            video.preload = "none";
            video.src = data.movie;
        }
        if (player.parentNode !== chat.art) chat.art.append(player);
        Object.assign(player.style, {
            width: crop.width * units + "px", height: crop.height * units + "px",
            left: (crop.x - rect.left) * units + bleed + "px",
            top: (crop.y - rect.top) * units + bleed + "px"
        });
        playWhenVisible();
    }
    document.addEventListener("visibilitychange", playWhenVisible);
    chatJoin.frame.classList.add("dragon-wallpaper-top-join");
    sideJoin.frame.classList.add("dragon-wallpaper-top-join");
    let host, current, requested, queued = 0, measured;
    const styled = new Map();
    const observedSize = new Set();
    const visible = element => element?.getBoundingClientRect().width > 0 &&
        element.getBoundingClientRect().height > 0 && getComputedStyle(element).visibility !== "hidden";
    const findHost = element => element?.closest('[data-app-shell-main-surface="default"]') ??
        element?.closest('main, [role="main"]') ??
        element?.closest("[data-app-shell-main-content-layout]");

    function unmark(node, attribute) {
        node.removeAttribute(attribute);
        if(attribute === attributes.scrolled) node.style.removeProperty("--dragon-thread-offset");
    }
    function clearMarks(waitingFor = new Set()) {
        stopOrbit();
        releaseMovie();
        chat.frame.remove();
        sidebar.frame.remove();
        chatJoin.frame.remove();
        sideJoin.frame.remove();
        for (const [attribute, nodes] of styled) for (const node of nodes) unmark(node,attribute);
        styled.clear();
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

    function sync() {
        queued = 0;
        if (!current || (!current.chat?.enabled && !current.sidebar?.enabled) ||
            matchMedia("(forced-colors: active)").matches || isDotPage()) {
            clearMarks();
            return { applied: false };
        }
        const transcripts = [...document.querySelectorAll(transcript)];
        const composers = [...document.querySelectorAll(composer)];
        const threads = transcripts.filter(node =>
            visible(node) && !node.closest(protectedArea) && findHost(node));
        const boxes = composers.filter(node =>
            visible(node) && !node.closest(protectedArea) &&
            node.querySelector('[contenteditable=true], textarea') && findHost(node));
        const targets = [...new Set([...threads, ...boxes].map(findHost))];
        const candidate = targets.length === 1 ? targets[0] : null;
        if (!candidate || candidate.clientWidth < 240 || candidate.clientHeight < 280) {
            // A cold workspace can already contain the thread at zero width.
            // Keep watching its size even when there is nothing to paint yet.
            const pending = [...transcripts,...composers].filter(node => !node.closest(protectedArea));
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
                if (parent.closest(protectedArea)) break;
                if (parent.clientWidth >= candidate.clientWidth * .62 &&
                    parent.clientHeight >= candidate.clientHeight * .45) mark(attributes.clear, parent);
            }
        }

        const chatBounds = candidate.getBoundingClientRect();
        const sides = [...document.querySelectorAll(".app-shell-left-panel")].filter(node =>
            visible(node) && !node.contains(candidate) && !candidate.contains(node) &&
            node.getBoundingClientRect().right <= chatBounds.left + 12);
        const side = sides.length === 1 ? sides[0] : null;
        const sideBounds = side?.getBoundingClientRect();
        const navs = [...document.querySelectorAll(`${explicitFlyout}, ${sidebarNavigation}`)];
        const flyout = findFlyout(navs, sideBounds, chatBounds);
        const shared = current.mode === "shared" && current.chat.enabled && !!(side || flyout);
        const sidePicture = shared ? current.chat : (current.mode === "independent" || current.mode === "orbit" || current.mode === "art") ? current.sidebar : null;
        const sideCandidate = sidePicture?.enabled && !(current.mode === "art" && flyout && sideBounds?.width < 148) ? side : null;
        const floatingCandidate = flyout;

        if (current.chat.enabled) {
            mark(attributes.host, candidate);
            if (shared) mark(attributes.shared, candidate);
            const shell = candidate.closest("[data-app-shell-workspace]") ??
                candidate.closest("[data-app-shell-main-content-layout]") ?? candidate.parentElement;
            let overlapFade = false;
            for (const shade of shell.querySelectorAll(nativeShade)) {
                if (shade.closest(protectedArea) || shade.childNodes.length) continue;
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
            for (const thread of threads) {
                if (findHost(thread) !== candidate) continue;
                clearPath(thread);
                const offset = thread.getBoundingClientRect().top - chatBounds.top;
                if (overlapFade && offset >= -1 && offset < 40 && !thread.querySelector("[data-page-toolbar], [data-app-shell-fade]")) {
                    mark(attributes.scrolled, thread);
                    const px = Math.max(0,offset) + "px";
                    if(thread.style.getPropertyValue("--dragon-thread-offset")!==px)
                        thread.style.setProperty("--dragon-thread-offset",px);
                }
                for (const img of thread.querySelectorAll('img:not([aria-hidden="true"])')) {
                    const size = img.getBoundingClientRect();
                    if (!img.closest(protectedArea) && size.width >= 56 && size.height >= 40) {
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
                if (node.closest(`${explicitFlyout}, ${protectedArea}, [role="tooltip"], [role="listbox"]`) ||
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
        mount(chat, current.chat.enabled ? candidate : null);
        mount(sidebar, surface);
        if (!surface || current.mode !== "orbit") stopOrbit();
        if (!shared || !sideCandidate) clearStrip();
        host = candidate;
        observeSizes(new Set([candidate, side, ...navs].filter(Boolean)));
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
            const crop = compose(current.chat, bounds, true);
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
        return { applied: chat.frame.isConnected && !!style.sheet,
            sidebar: (sidebar.frame.isConnected || !!floatingCandidate) && !!style.sheet };
    }

    function findFlyout(navs, dock, chatBounds) {
        const visibleNavs = navs.filter(node =>
            !node.closest(`${protectedArea}, [hidden], [inert], [aria-hidden="true"]`) && visible(node));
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

    function mount(layer, target) {
        if (!target && layer === chat) releaseMovie();
        if (!target) layer.frame.remove();
        else if (layer.frame.parentElement !== target) target.prepend(layer.frame);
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

    function compose(picture, rect, shared = false) {
        const { width, height } = picture.dimensions;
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
        return {
            start: menuEdge.top, top: Math.max(menuEdge.top, paneTop), bottom: bounds.bottom, topDepth, bottomDepth,
            chromeColor: menuEdge.color,
            topColor: `color-mix(in srgb, ${surface} 89%, ${tint})`,
            bottomColor: `color-mix(in srgb, ${surface} ${100 - picture.strength}%, ${lower})`
        };
    }

    // Anchor the iris behind the dock, never over buttons or scrolling content.
    let orbit, orbitTimer;
    function stopOrbit() {
        clearTimeout(orbitTimer);
        orbitTimer = 0;
        orbit?.remove();
        orbit = null;
    }
    function paintOrbit(picture) {
        const art = sidebar.art;
        if (!orbit) {
            orbit = document.createElement("canvas");
            orbit.style.cssText = "display:block;width:100%;height:100%";
            art.append(orbit);
            sidebar.data = sidebar.mask = sidebar.gradient = null;
            art.style.cssText = "inset:0";
            sidebar.wash.style.backgroundImage = "none";
        }
        art.style.opacity = picture.strength / 100;
        const density = Math.min(devicePixelRatio, 1.5);
        const w = Math.max(1, Math.round(sidebar.frame.clientWidth * density));
        const h = Math.max(1, Math.round(sidebar.frame.clientHeight * density));
        if (orbit.width !== w || orbit.height !== h || motion.matches !== orbit.frozen || (!orbitTimer && !motion.matches)) {
            orbit.frozen = motion.matches; orbit.width = w;
            orbit.height = h;
            tickOrbit();
        }
    }
    document.addEventListener("visibilitychange", () => { if (orbit) tickOrbit(); });
    function tickOrbit() {
        clearTimeout(orbitTimer);
        orbitTimer = 0;
        if (!orbit?.isConnected || document.hidden) return;
        const time = player?.readyState >= 2 && Math.abs(player.duration - 16) < .1
            ? player.currentTime : performance.now() / 1000;
        drawOrbit(orbit.getContext("2d"), motion.matches ? 5.5 : time % 16);
        if (!motion.matches) orbitTimer = setTimeout(tickOrbit, 1000 / 24);
    }
    function drawOrbit(c, t) {
        const tau = Math.PI * 2, u = tau * t / 16, {sin, cos} = Math;
        const smooth = (a,b) => {
            const x = Math.max(0, Math.min(1,(t-a)/(b-a)));
            return x*x*(3-2*x);
        };
        const bloom = smooth(3.8,4.96)-smooth(7.78,8.95);
        const awake = 1-smooth(9.83,10.88)+smooth(12.85,13.95);
        const scale = Math.min(c.canvas.width/300,c.canvas.height/690);
        const w = c.canvas.width/scale, h = c.canvas.height/scale;
        const gold="#ffcd84", ice="#88cafa", violet="#c79aff";
        const cy = Math.min(151,h*.19), cx = w/2;
        c.setTransform(scale,0,0,scale,0,0);
        c.globalAlpha=1;
        c.fillStyle="#0b1020"; c.fillRect(0,0,w,h);
        function glow(x,y,r,color,alpha) {
            const g=c.createRadialGradient(x,y,0,x,y,r);
            g.addColorStop(0,color); g.addColorStop(1,color+"00");
            c.fillStyle=g; c.globalAlpha=alpha; c.fillRect(x-r,y-r,r*2,r*2);
        }
        function dot(x,y,r,color,a) {
            c.beginPath(); c.arc(x,y,r,0,tau);
            c.globalAlpha=a; c.fillStyle=color; c.fill();
        }
        function stroke(color,a,width=1) {
            c.globalAlpha=a; c.lineWidth=width; c.strokeStyle=color; c.stroke();
        }
        function star(x,y,r,a) {
            glow(x,y,r*2,gold,a*.38);
            c.beginPath();
            for(let j=0;j<16;j++){
                const q=j*tau/16, d=r*(j%2?.19:j%4?.64:1);
                c.lineTo(x+d*cos(q),y+d*sin(q)*1.17);
            }
            c.closePath(); c.fillStyle=gold; c.globalAlpha=a; c.fill();
            dot(x,y,r*.11,"#fff5e0",a);
        }
        glow(cx,cy,196,"#424586",.42);
        glow(w-16,h-128,254,"#633c82",.42);
        glow(0,h*.54,193,"#234a77",.28);
        for(let i=1;i<=124;i++) {
            const x=w*((i*.618034)%1), y=h*((i*i*.43279)%1);
            dot(x,y,i%9?.65:1.25,i%3?ice:gold,.36+.24*sin(i+u*2));
        }
        // A sparse celestial meridian leaves the middle of the list quiet.
        for(let i=0;i<3;i++){
            c.beginPath(); c.ellipse(cx+40,h*.51+i*36,w*.83,h*.15,-.69,0,tau);
            stroke(i===1?gold:ice,i===1?.13:.23,.75);
        }
        const points=[[.14,.38],[.29,.42],[.21,.49],[.41,.54],[.69,.49],[.77,.55],[.86,.52]];
        c.beginPath();
        for(const [x,y] of points)c.lineTo(w*x,h*y);
        stroke(ice,.14+.36*bloom,.75);
        points.forEach(([x,y],i)=>{
            const a=.38+bloom*(.4+.22*cos(u*4-i));
            dot(w*x,h*y,1.6,ice,a);
            if(i%3===0)star(w*x,h*y,4.6,a);
        });
        for(let i=0;i<74;i++){
            const p=i/74,y=42+(h-84)*p;
            c.fillStyle=ice; c.globalAlpha=.16+.56*Math.pow((1+cos(u-p*tau))/2,65);
            if(i%10!==9)c.fillRect(w-6-(i%5?3:8),y,i%5?3:8,1);
        }
        // The two orbits unfold with the inspiration cue in Astra.mp4.
        c.save(); c.translate(cx,cy);
        const power=.24+.76*awake;
        glow(0,0,88,violet,.12+.16*bloom);
        for(let i=0;i<96;i++){
            const q=i*tau/96+u/4, r=83+6*bloom;
            if(i%24>=19)continue;
            const l=i%6===0?8:2.5;
            c.beginPath(); c.moveTo(r*cos(q),r*sin(q)); c.lineTo((r+l)*cos(q),(r+l)*sin(q));
            stroke(ice,power*(i%6?.38:.79),1);
        }
        for(let i=0;i<4;i++){
            const q=i*tau/4-u*.5;
            c.beginPath(); c.arc(0,0,78+5*bloom,q,q+1.28);
            stroke(ice,.5*power,.85);
            dot(78*cos(q),78*sin(q),1.6,gold,.8*power);
        }
        c.beginPath(); c.arc(0,0,55,0,tau); stroke(gold,.28*power);
        for(let i=0;i<2;i++){
            c.save(); c.rotate(i?.36+.32*bloom:-.24+.09*sin(u));
            const a=power*(i?bloom:1),rx=i?96:125,ry=(i?31:22)+9*bloom;
            c.beginPath(); c.ellipse(0,0,rx,ry,0,0,tau); stroke(i?ice:gold,a*.87,1.25);
            for(let j=0;j<2;j++){
                const q=(i?-2:1)*u+j*Math.PI;
                const x=rx*cos(q),y=ry*sin(q),color=j?violet:gold;
                glow(x,y,14,color,.55*a); dot(x,y,j?2.7:3.5,color,a);
                dot(x,y,1.3,"#fff4df",a);
            }
            c.restore();
        }
        star(0,0,21+4*sin(2*u)+7*bloom,power);
        c.restore();

        // All three currents meet at the floating crystal. Use the same
        // 16-second phase for the caustics, particles and the upper dial.
        const ex=w*.68+3*sin(u), ey=h-139+6*sin(2*u);
        const pulse=.5+.5*sin(2*u);
        const colors=[violet,ice,gold];
        glow(ex,ey,102,"#8656df",.31+.16*bloom);
        function wave(x,j,spread=0) {
            const d=(x-ex)*300/w;
            const q=Math.tanh(d/66);
            return ey-66*q+q*((17+6*sin(u+j))*sin(d*.023+u+j*2.1)+spread);
        }
        for(let j=0;j<3;j++){
            const color=colors[j];
            for(let k=5;k>=0;k--){
                c.beginPath();
                for(let n=0;n<=60;n++){
                    const x=w*n/60;
                    c.lineTo(x,wave(x,j,k*(j===1?-4:3)));
                }
                stroke(color,k ? .16-.024*k : .84,k ? 2.8 : 1.25);
            }
            for(let n=0;n<19;n++){
                const p=(n/19+t/16*(j===1?2:1))%1;
                const x=w*p, y=wave(x,j)+sin(n*34+j)*sin(n*2.1)*22;
                const a=(.68+.3*cos(u*3+n))*Math.min(1,p*15,(1-p)*15);
                dot(x,y,n%4?.92:1.55,color,a);
                if(n%6===0)glow(x,y,9,color,.42*a);
            }
            const x=w*((t/16+j/3)%1),y=wave(x,j);
            star(x,y,5+2*pulse,Math.min(1,x/18,(w-x)/18));
        }

        // Project the front faces of a rotating hexagonal bipyramid.
        c.save(); c.translate(ex,ey);
        const radius=48+7*bloom, tilt=-.22+.08*sin(u);
        function orbitArc(start) {
            c.beginPath(); c.ellipse(0,0,radius,11,tilt,start,start+Math.PI);
            stroke(gold,.59+.19*bloom,.95);
        }
        orbitArc(Math.PI);
        glow(0,0,48,violet,.46+.21*pulse);
        c.beginPath(); c.moveTo(0,-46); c.lineTo(28,0);
        c.lineTo(0,46); c.lineTo(-28,0); c.closePath();
        stroke(gold,.78,.92);
        const step=tau/6;
        for(let j=0;j<6;j++){
            const q=u+j*step;
            if(cos(q+step/2)<=0)continue;
            const light=.5+.5*cos(q+step/2+.94);
            for(const top of [true,false]){
                c.beginPath(); c.moveTo(0,top?-34:36);
                c.lineTo(19*sin(q),4*cos(q)-3);
                c.lineTo(19*sin(q+step),4*cos(q+step)-3); c.closePath();
                const tint=c.createLinearGradient(0,top?-34:36,0,0);
                tint.addColorStop(0,top?"#fff1d5":"#7064bd");
                tint.addColorStop(1,top?"#9e7aff":"#502b85");
                c.fillStyle=tint; c.globalAlpha=.68+.31*light; c.fill();
                c.fillStyle=top?"#fff4de":"#b9aeff";
                c.globalAlpha=.58*Math.pow(light,4); c.fill();
                stroke(top?"#fff2cd":"#e0c7ff",.64,.84);
            }
        }
        orbitArc(0);
        star(0,-2,6+2*pulse+3*bloom,.8+.2*awake);
        dot(0,-53,1.55,gold,.9); dot(0,53,1.55,gold,.9);
        c.restore();

        function trail(p) {
            return [ex+(cx-ex)*p+sin(tau*p*1.5)*(16+5*sin(u)),ey-54-(ey-54-cy)*p];
        }
        c.beginPath();
        for(let i=0;i<=90;i++)c.lineTo(...trail(i/90));
        stroke(violet,.22,.85);
        for(let i=0;i<28;i++){
            const p=(i/28+t/16)%1,[x,y]=trail(p);
            const a=(.55+.36*sin(i*37+u))*Math.min(1,(1-p)*10,p*25);
            dot(x+sin(i*47)*13*sin(p*Math.PI),y,i%4?.95:1.8,i%2?violet:gold,a);
            if(i%7===0)glow(x,y,9,violet,a*.55);
        }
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

    function paint(layer, picture, rect, crop, fade) {
        const art = layer.art.style;
        const units = parseFloat(getComputedStyle(layer.frame).width) / rect.width || 1;
        const bleed = picture.blur * 2;
        if (layer.data !== picture.data) {
            art.backgroundImage = `url("${picture.data.poster || picture.data}")`;
            layer.data = picture.data;
        }
        if (layer === chat) paintMovie(picture.data, crop, rect, units, bleed);
        if (layer === sidebar && current.mode === "shared" && picture.data.movie)
            updateStrip(rect, crop, units, bleed);
        art.opacity = picture.strength / 100;
        const protect = (layer === chat || layer === chatJoin) ? (current.reading ?? 0) : (current.frost ?? 0) * .36;
        const radius = (current.readWidth ?? 58) / 2;
        const alpha = 1 - protect / 100;
        const mask = (layer === chat || layer === chatJoin)
            ? "linear-gradient(90deg,black,rgba(0,0,0,"+alpha+") "+(50-radius)+"%,rgba(0,0,0,"+alpha+") "+(50+radius)+"%,black)"
            : "linear-gradient(rgba(0,0,0,"+alpha+"),rgba(0,0,0,"+alpha+"))";
        if (layer.mask !== mask) { art.maskImage = mask; layer.mask = mask; }
        art.filter = picture.blur ? `blur(${picture.blur}px)` : "";
        art.inset = `-${bleed}px`;
        art.backgroundSize = `${crop.width * units}px ${crop.height * units}px`;
        art.backgroundPosition = `${(crop.x - rect.left) * units + bleed}px ${(crop.y - rect.top) * units + bleed}px`;
        const start = fade.start - rect.top;
        const top = fade.top - rect.top;
        const bottom = rect.bottom - fade.bottom;
        const join = fade.top > fade.start
            ? `color-mix(in srgb, ${fade.chromeColor} 94%, ${fade.topColor}) ${top * units}px,`
            : "";
        const wash = `linear-gradient(to bottom,
            ${fade.chromeColor} ${start * units}px,
            ${join}
            color-mix(in srgb, ${fade.chromeColor} 60%, ${fade.topColor}) ${(top + 24) * units}px,
            color-mix(in srgb, ${fade.topColor} 95%, transparent) ${(top + 46) * units}px,
            color-mix(in srgb, ${fade.topColor} 80%, transparent) ${(top + 46 + (fade.topDepth-46)*.24) * units}px,
            color-mix(in srgb, ${fade.topColor} 44%, transparent) ${(top + 46 + (fade.topDepth-46)*.52) * units}px,
            color-mix(in srgb, ${fade.topColor} 12%, transparent) ${(top + 46 + (fade.topDepth-46)*.80) * units}px,
            transparent ${(top + fade.topDepth) * units}px),
            linear-gradient(to top,
            color-mix(in srgb, ${fade.bottomColor} 82%, transparent) ${bottom * units}px,
            color-mix(in srgb, ${fade.bottomColor} 60%, transparent) ${(bottom + fade.bottomDepth * .32) * units}px,
            color-mix(in srgb, ${fade.bottomColor} 20%, transparent) ${(bottom + fade.bottomDepth * .68) * units}px,
            transparent ${(bottom + fade.bottomDepth) * units}px)`;
        if(layer.gradient!==wash){layer.wash.style.backgroundImage=wash;layer.gradient=wash;}
    }

    const schedule = () => { if (!queued) queued = requestAnimationFrame(sync); };
    motion.addEventListener("change", schedule);
    const resize = new ResizeObserver(schedule);
    const observer = new MutationObserver(records => {
        if (!current?.chat?.enabled && !current?.sidebar?.enabled) return;
        if (records.some(({ target }) => !target.closest?.(".dragon-wallpaper-layer") && target !== style)) schedule();
    });
    observer.observe(document.documentElement, {
        childList: true, subtree: true, attributes: true,
        attributeFilter: ["aria-hidden", "hidden", "inert", "data-app-shell-active-page", "src"]
    });
    window.navigation?.addEventListener("currententrychange", schedule);
    window.addEventListener("popstate", schedule);
    window.addEventListener("hashchange", schedule);
    matchMedia("(prefers-color-scheme: dark)").addEventListener("change", schedule);
    const themeObserver = new MutationObserver(schedule);
    themeObserver.observe(document.documentElement, { attributes: true, attributeFilter: ["class", "style", "data-theme"] });
    matchMedia("(forced-colors: active)").addEventListener("change", schedule);
    document.addEventListener("load", event => {
        if (event.target instanceof HTMLImageElement && host?.contains(event.target)) schedule();
    }, true);

    // Reuse the launcher's existing layout poll. A healthy page needs no
    // searches, new timers or artwork transfers.
    function layout() {
        if (!current || document.hidden || (!current.chat?.enabled && !current.sidebar?.enabled)) return measured;
        if (!measured || !style.isConnected || !style.sheet || !host?.isConnected ||
            (current.chat.enabled && (chat.frame.parentNode !== host || !host.hasAttribute(attributes.host))) ||
            (measured.SidebarPainted && !sidebar.frame.isConnected) ||
            (player && player.parentNode !== chat.art)) {
            if (!queued) sync();
        } else if (player?.paused && !player.error && !motion.matches) playWhenVisible();
        return measured;
    }
    document.addEventListener("visibilitychange", () => { if (!document.hidden) schedule(); });
    globalThis[key] = {
        layout,
        async set(next) {
            requested = next;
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
                    img = new Image();
                    img.src = picture.data.poster || picture.data;
                    try { await img.decode(); break; }
                    catch { img = null; }
                }
                if (!img) { picture.enabled = false; return; }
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
            if (current?.chat?.data !== next.chat?.data || !next.chat?.enabled) {
                releaseMovie();
                for (const layer of [chat, chatJoin, sidebar, sideJoin]) {
                    if (layer.data?.movie) {
                        layer.data = null;
                        layer.art.style.backgroundImage = "";
                    }
                }
            }
            current = next;
            return sync();
        }
    };
    return globalThis[key].set(settings);
}
