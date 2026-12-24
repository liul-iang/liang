// Adapted from HeiGeAi/heige-codex-skin-studio, src/skin-css.mjs (MIT).
async (theme, operation, revision, key) => {
  const doc = document;
  if (location.href !== 'app://-/index.html' || doc.documentElement.dataset.codexWindowType !== 'electron') return 'skip';
  const old = doc.getElementById(key);
  const ticket=Symbol.for(key+'.pending');
  const registry=Symbol.for(key+'.instance');
  const token={};
  doc[ticket]=token;
  if (operation !== 'apply' && operation !== 'clear') { delete doc[ticket]; return 'skip'; }
  if (operation === 'clear') {
    // Dispose via the registry, not only via the style element: if the
    // client removed style/canvas, the old closure is still alive and
    // would otherwise self-heal back after we report 'clean'.
    let clearError=false;
    const live=doc[registry];
    if (live && live!==token) { try{live.dispose();}catch(e){clearError=true;} }
    if (old?.dataset.mist) {
      try{old.mistDispose?.();}catch(e){clearError=true;}
      try{old.mistResize?.disconnect();}catch(e){clearError=true;}
      old.remove();
    }
    const startup=doc[Symbol.for(key+'.startup')];
    if (startup && startup.stop) { try{startup.stop();}catch(e){clearError=true;} }
    const mistMarks='[data-mist-input],[data-mist-liner],[data-mist-surface-role],[data-mist-clear],[data-mist-toolbar],[data-mist-menu],[data-mist-portal],[data-mist-visual-mask],[data-mist-settings-plate],[data-mist-dot-bubble],[data-mist-thread-edge],[data-mist-shell-sidebar],[data-mist-wait],[data-mist-fit-after-dock],[data-mist-cover]';
    const sweep=()=>{
      for (const n of doc.querySelectorAll('body > canvas[data-mist-canvas]')) n.remove();
      for (const n of doc.querySelectorAll('style[data-mist-startup]')) n.remove();
      for (const n of doc.querySelectorAll(mistMarks)){
        for(const prop of ['background-color','background-image','backdrop-filter','border-radius','box-shadow','background-size','background-position','background-repeat'])n.style.removeProperty(prop);
        for(const a of Array.from(n.attributes))if(a.name.startsWith('data-mist-'))n.removeAttribute(a.name);
      }
      for(const a of ['data-mist-paused','data-mist-loading','data-mist-tone','data-mist-dot-edge-active'])doc.documentElement.removeAttribute(a);
    };
    sweep();
    delete doc[registry];
    delete doc[ticket];
    // Orphan closure self-heals in a MutationObserver microtask after
    // canvas removal; wait then re-sweep before reporting clean.
    await Promise.resolve(); await Promise.resolve();
    sweep();
    await Promise.resolve();
    if(clearError||doc.querySelector('body > canvas[data-mist-canvas],style[data-mist-startup],'+mistMarks)||
       ['data-mist-paused','data-mist-loading','data-mist-tone','data-mist-dot-edge-active'].some(a=>doc.documentElement.hasAttribute(a)))return 'clear-incomplete';
    return 'clean';
  }
  if (!doc.body||!doc.head) return 'wait';
  const systemColors=matchMedia('(forced-colors: active)');
  const reducedTransparency=matchMedia('(prefers-reduced-transparency: reduce)');
  if(systemColors.matches){delete doc[ticket];if(old?.dataset.mist){try{old.mistDispose?.();}catch(e){}old.remove();}return 'system-colors';}
  const other = doc.documentElement.hasAttribute('data-dream-skin') ? ':dream' : '';
  const load = async data => {
    const img = new Image();
    img.src = 'data:image/jpeg;base64,' + data;
    await img.decode();
    return {img};
  };
  if (!theme || typeof theme.Picture !== 'string' || !/^[A-Za-z0-9+/=]+$/.test(theme.Picture)) {
    delete doc[ticket]; return 'skip';
  }
  const {img} = await load(theme.Picture);
  const sidebar = theme.Mode === 1 && theme.Panel !== theme.Picture ? await load(theme.Panel) : null;
  if (location.href !== 'app://-/index.html'||doc[ticket]!==token)return 'skip';
  delete doc[ticket];
  if(systemColors.matches){if(old?.dataset.mist){try{old.mistDispose?.();}catch(e){}old.remove();}return 'system-colors';}
  const accents=['#17b697','#4798f5','#e48442','#e3679a','#c9a227','#7d8ca3','#4a7fb5','#b04a63','#2e7d6b','#b08968','#6d5bd0','#8a6d3b'];
  const accentIndex=Number.isInteger(theme.Accent)&&theme.Accent>=0&&theme.Accent<accents.length?theme.Accent:0;
  const accent=accents[accentIndex];
  // Clamp every numeric theme field before it is interpolated into CSS.
  // C# Validate() already ranges these, but the script must not trust
  // its caller: a stray string here would break the whole stylesheet.
  const clamp=(v,lo,hi,d)=>Number.isFinite(v)?Math.max(lo,Math.min(hi,v)):d;
  theme.GlassOpacity=clamp(theme.GlassOpacity,0,100,43);
  theme.Blur=clamp(theme.Blur,0,40,18);
  theme.Radius=clamp(theme.Radius,0,28,16);
  theme.Veil=clamp(theme.Veil,0,100,55);
  theme.Side=clamp(theme.Side,0,100,70);
  theme.SideBlurRadius=clamp(theme.SideBlurRadius,0,40,12);
  theme.SideGlassOpacity=clamp(theme.SideGlassOpacity,0,100,15);
  theme.Zoom=clamp(theme.Zoom,10,500,100);
  theme.SideZoom=clamp(theme.SideZoom,10,500,100);
  theme.PanX=clamp(theme.PanX,-1,1,0); theme.PanY=clamp(theme.PanY,-1,1,0);
  theme.SidePanX=clamp(theme.SidePanX,-1,1,0); theme.SidePanY=clamp(theme.SidePanY,-1,1,0);
  theme.Mode=[0,1,2].includes(theme.Mode)?theme.Mode:0;
  theme.Fit=[0,1,2].includes(theme.Fit)?theme.Fit:0;
  theme.Position=[0,1,2].includes(theme.Position)?theme.Position:1;
  theme.Reading=clamp(theme.Reading,0,100,15);
  // Boolean fields: reject string/number truthiness ("false" must not
  // enable glass). Undefined keeps C# defaults (true for these).
  for(const f of ['SideGlass','Highlight','Hover','Divider'])
    theme[f]=theme[f]===undefined?true:theme[f]===true;
  for(const f of ['TopGlass','InputGlass','TintBubble'])
    theme[f]=theme[f]===true;
  const wash=n=>`color-mix(in srgb, var(--mist-base) ${n}%, transparent)`;
  const outgoingAccent=(Number.isInteger(theme.OutgoingAccent)&&theme.OutgoingAccent>=0&&theme.OutgoingAccent<accents.length)?accents[theme.OutgoingAccent]:accent;
  const outgoingStrength=Number.isFinite(theme.OutgoingStrength)?Math.max(0,Math.min(100,theme.OutgoingStrength)):22;
  const outgoingFill=`color-mix(in srgb,${outgoingAccent} ${outgoingStrength}%,${wash(85)})`;
  const glass = `
      background: ${wash(theme.GlassOpacity)} !important;
      backdrop-filter: ${theme.Blur ? `blur(${theme.Blur}px) saturate(125%)` : 'none'} !important;
  `;
  const sideGlass = theme.SideGlass && theme.Mode !== 2;
  const sideOpacity = sideGlass
    ? 100 - (100 - theme.Side) * (100 - theme.SideGlassOpacity) / 100
    : theme.Side;
  const root = 'html:root[data-codex-window-type="electron"] body #root#root';
  const dotComposer='[data-codex-composer-root][data-dot-composer]';
  const conversationMessengerComposer='.composer-ebIxkP[data-codex-composer-root]';
  const quickChat='[data-quick-chat-host],[data-floating-chat-surface],[data-floating-chat-fit-compact]';
  // In the installed embedded Dot route, the conversation footer is a sibling
  // of .messaging-root, not its descendant.
  const embeddedDot='main.thread-pane:has(.messaging-root.messaging-embedded)';
  const dotScope=':is(.messaging-root,'+embeddedDot+')';
  const nativeDotFooter=':is(.messaging-root .conversation-footer,'+embeddedDot+' > .conversation-footer)';
  // feedbackRoom can omit data-dot-composer even in a live messenger.
  // Require the installed messenger root and transcript structure instead of
  // accepting a generic regular-chat composer as a Dot editor.
  const untaggedDot=':is('+dotScope+' '+conversationMessengerComposer+', '+
    conversationMessengerComposer+':has(> .transcriptBackdrop-I_4iC6 > .background-uNUrfY.combined-vZM0uN[aria-hidden="true"]))';
  // The native app uses reply-chain-host for both the normal Dot editor and
  // an open reply panel. Only the actual reply-panel state is exceptional.
  const openReply='.reply-chain-host-open,.reply-chain-composer,.reply-chain-panel,.reply-chain-focus-panel';
  const paintExcluded=':is('+quickChat+','+openReply+',[role=dialog],[data-auth-dialog],[data-approval],[data-checkout],[data-permission-prompt],[data-security-prompt])';
  const accessMask=':is([inert],[aria-hidden="true"])';
  const visualMaskAttr='data-mist-visual-mask';
  const paintMaskOff=accessMask+':not(['+visualMaskAttr+'])';
  // Dot's verified decorative native frame may be ARIA-hidden itself even
  // with no popup; retain the established top/bottom paint handling there.
  const inertPaintOff='[inert]:not(['+visualMaskAttr+'])';
  const dotPaintOwner=':is('+dotComposer+','+conversationMessengerComposer+'):not('+paintExcluded+','+paintExcluded+' *,'+
    inertPaintOff+','+inertPaintOff+' *)';
  const dotOuter=':is('+dotComposer+','+conversationMessengerComposer+'):not([data-composer-body])';
  const composerExcluded=':is('+paintExcluded+',[inert],[aria-hidden="true"])';
  const mainDotComposer=':is('+dotComposer+','+untaggedDot+'):not('+composerExcluded+','+composerExcluded+' *)';
  // The live reported layers remain painted across accessibility and layout
  // changes. Do not make paint ownership depend on finding a visible editor.
  const dotTranscriptHost=dotPaintOwner+' .transcriptBackdrop-I_4iC6:has(> .background-uNUrfY)';
  const dotTranscriptLayer=dotTranscriptHost+' > .background-uNUrfY';
  const standaloneComposer=':is([data-composer-surface-variant="default"],[data-composer-surface-variant="opaque"],[data-composer-surface-variant="secondary"])';
  const composerPlate='.ComposerSurface-kBJVbE';
  const nativeDotSurface=dotPaintOwner+' :is('+standaloneComposer+composerPlate+':has([data-composer-body]),'+
    standaloneComposer+':has([data-composer-body]) '+composerPlate+')';
  const dotHeaderFade='div[class*="--app-shell-content-fade"]:is([aria-hidden="true"],.pointer-events-none):not('+paintExcluded+','+paintExcluded+' *)';
  const dotNativeThread='body:has(#root '+dotPaintOwner+')';
  function ownDotDecoration(n){
    return n.matches(dotHeaderFade)||!!n.closest('.transcriptBackdrop-I_4iC6')&&!n.closest(paintExcluded);
  }
  const agentPreviewScroll='.root-YiOr12 .thread-scroll-container';
  const agentPreviewFade=agentPreviewScroll+' .clearance-S2v1c2[aria-hidden="true"] > .background-uNUrfY.fade-AcMqqj[aria-hidden="true"]';
  const agentPreviewFill=agentPreviewScroll+' [data-thread-scroll-footer="true"].footer-GAkOsO.bottom-wZaAMO > .background-uNUrfY.surface-nr8PSS[aria-hidden="true"]';
  const main = ':is(.main-surface,.browser-main-surface,[data-app-shell-main-surface="default"],.messaging-root .thread-pane)';
  const globalSurfaces=(theme.GlobalSurfaces===undefined||theme.GlobalSurfaces===true);
  const catalogSurfaces=globalSurfaces&&(theme.CatalogSurfaces===undefined||theme.CatalogSurfaces===true);
  const overlaySurfaces=globalSurfaces&&(theme.OverlaySurfaces===undefined||theme.OverlaySurfaces===true);
  const reading=Number.isFinite(theme.Reading)?Math.max(0,Math.min(100,theme.Reading)):0;
  const replyOptions=reading>0&&(theme.ReplyOptionCards===undefined||theme.ReplyOptionCards===true);
  const replyFiles=reading>0&&(theme.ReplyFileCards===undefined||theme.ReplyFileCards===true);
  const actualPage='[data-app-shell-page-surface],[data-app-shell-main-pane],[data-app-shell-pane-content-viewport],'+
    '[data-app-shell-surface-backing],[data-app-shell-active-page]';
  const fileDock='[data-app-shell-focus-area="right-panel"]';
  const dockTabs='[data-app-shell-tabs="true"]';
  const activeDockTab='[role=tabpanel][data-app-shell-tab-panel-controller][data-tab-id]:not([inert]):not([aria-hidden=true])';
  const splitChat='[data-app-shell-main-pane]';
  const paneViewport='[data-app-shell-pane-content-viewport]';
  const actualSide='[data-app-shell-page-sidebar],[data-app-shell-responsive-sidebar]';
  const routes=new Set(['settings','library','projects','project','search','work','onboarding','welcome','empty','error',
    'plugins','plugin','apps','app-directory','gpts','gpt','resources','archive','history','workspace','help','notifications',
    'account','profile','discover','images','image','artifacts','artifact','canvas','voice','tasks','automations','devices','memory',
    'space','spaces','dots','skills','scheduled','inbox','sites','pull-requests','remote-connections','diff','plan-summary']);
  const pageCandidate=[actualPage,'[data-app-shell-main-surface],main,[role=main],[data-testid$="-page"],[data-page],[data-route],[data-view]'].join(',');
  const panelCandidate=[actualSide,'[data-app-shell-floating-left-panel],[data-browser-sidebar-toolbar="true"]','[data-testid$="-panel"],[data-testid$="-card"],[data-app-panel],[data-surface-role="panel"]'].join(',');
  const dialogCandidate='dialog[open],[role=dialog],[aria-modal=true],[data-testid="settings-dialog"],[data-testid="search-dialog"]';
  const popoverCandidate='[role=menu],[role=listbox],[role=tooltip],[popover],[data-app-popover],[data-testid$="-popover"]';
  const scrimCandidate='[data-testid="modal-backdrop"],[data-testid="dialog-overlay"],[data-app-modal-backdrop],[data-app-dialog-overlay]';
  const portalCandidate='[data-app-portal],[data-overlay-container],[data-radix-portal],[data-headlessui-portal],[data-radix-popper-content-wrapper]';
  // A native popup can accessibility-hide its siblings even though they
  // remain visible. Conversely, the popup is not part of the wallpaper frame.
  const desktopContextMenu='[data-popcorn-context-menu]';
  const popupGeometry=desktopContextMenu+','+dialogCandidate+','+popoverCandidate+','+scrimCandidate+','+portalCandidate+
    ',[role=alertdialog],[role=menuitem],[data-radix-menu-content],'+quickChat;
  const surfaceCandidate=[pageCandidate,panelCandidate,dialogCandidate,popoverCandidate,scrimCandidate].join(',');
  const protectedSurface='article,pre,code,iframe,img,video,canvas,audio,svg,object,embed,[data-message-id],[data-user-message-bubble],'+
    '[data-response-annotation-conversation],.composer-surface-chrome,[data-composer-root],[contenteditable],'+
    '.monaco-editor,.cm-editor,[data-editor-root],[data-media-viewer],[role=alertdialog],'+
    '[data-auth-dialog],[data-checkout],[data-approval],[data-permission-prompt],[data-security-prompt],[data-chatgpt-file-drop-overlay],[data-stripe-checkout-dialog],[data-popcorn-context-menu],[data-mcp-app-portal-target],[data-codex-terminal],[data-codex-xterm]';
  const sensitiveMarker=/(?:^|[\s_-])(?:auth|login|sign[- ]?in|pass(?:word|key)|verify|verification|security|permission|approval|confirm|checkout|payment|purchase|consent|captcha|credential|wallet|billing)(?:[\s_-]|$)/i;
  // Strong markers pause the wallpaper canvas. Approval/permission prompts
  // are deliberately NOT strong: they are routine in this client and are
  // already excluded per-node; pausing on them broke 4 regression tests
  // once the CSS specificity actually hid the canvas.
  const sensitiveStrong='input[type=password],input[autocomplete="one-time-code"],'+
    'input[autocomplete="current-password"],input[autocomplete="new-password"],'+
    'input[autocomplete^="cc-"],input[name*="cc-number" i],input[id*="cc-number" i],'+
    'input[name*="card-number" i],input[id*="card-number" i],'+
    '[data-auth-dialog],[data-checkout],[data-stripe-checkout-dialog]';
  function syncSensitivePause(){
    const hit=!!doc.querySelector(sensitiveStrong);
    const rootEl=doc.documentElement;
    if(hit && !rootEl.hasAttribute('data-mist-paused')) rootEl.setAttribute('data-mist-paused','');
    else if(!hit && rootEl.hasAttribute('data-mist-paused')) rootEl.removeAttribute('data-mist-paused');
    return hit;
  }
  const layers=new Map();
  const shellNode='html:root[data-codex-window-type="electron"]';
  const pluginContext=':is([data-page="plugins"],[data-route="plugins"],[data-route="/plugins"],[data-testid="plugins-page"])';
  const pluginSearch=':is(#plugins-store-page-search,#plugins-page-search)';
  const pluginSticky='.shell-yWQKe6[data-sticky]';
  const pluginCardShell='div.relative.flex.flex-col.border.rounded-2xl';
  const pluginCardLink='a.absolute.inset-0[aria-labelledby][href^="/plugins/"]';
  const pluginCard=pluginCardShell+':has(> '+pluginCardLink+')';
  const pluginMain=':is(main,[data-app-shell-page-surface]):has('+pluginCardShell+' > '+pluginCardLink+')';
  const pluginHeader=':is('+pluginSticky+':has('+pluginSearch+'),'+pluginContext+' '+pluginSticky+','+pluginMain+' '+pluginSticky+')';
  const libraryContext=':is([data-page="library"],[data-route="library"],[data-route="/library"],[data-testid="library-page"])';
  const librarySearch='input[id^="library-search-"]';
  const libraryMain=':is(main,[data-app-shell-page-surface]):has([data-library-item],[data-library-column])';
  const libraryHeader=':is('+pluginSticky+':has('+librarySearch+'),'+libraryContext+' '+pluginSticky+','+libraryMain+' '+pluginSticky+')';
  const catalogHeader=':is('+pluginHeader+','+libraryHeader+'):not([role=dialog] *, [data-library-share] *, [data-file-preview] *)';
  const moreMenu='[role="menu"]:has([data-sidebar-destination][class~="group/explore-row"])'+
    ':not([data-approval], [data-auth-dialog] *, [data-checkout] *, [data-security-prompt] *)';
  const tagFor=role=>shellNode+' body :is(#root#root [data-mist-surface-role="'+role+'"],[data-mist-surface-role="'+role+'"][data-mist-portal])';
  // Shared cards are recognized by their native component hooks, not by text,
  // generic card names, clickable files in a viewer, or every approval dialog.
  const cardPaintBoundary=':is('+paintExcluded+',[role=alertdialog],[aria-modal=true],dialog,[hidden],[data-file-preview],[data-library-share],[data-media-viewer],[data-space-preview-stage],[data-library-card-artwork],[data-space-image-thumbnail],[data-mcp-app-portal-target],[data-codex-terminal])';
  const cardExcluded=':is('+cardPaintBoundary+','+paintMaskOff+')';
  const cardGuard=':not('+cardExcluded+','+cardExcluded+' *)';
  const dotMessageLane='.messaging-root .message-list';
  const workThreadLane=':is(.thread-scroll-container,[data-thread-scroll-layout],[class~="group/thread-scroll-layout"])';
  const chatTurn=':is(article[data-turn],article[data-testid^="conversation-turn-"],section[data-testid^="conversation-turn-"],section[data-turn][data-testid^="conversation-turn-"])';
  const chatLane=':is(main,[data-app-shell-main-pane],[data-app-shell-pane-content-viewport]) '+chatTurn;
  const workCardLane=':is([data-thread-composer-backdrop],[data-page="work"],[data-route="work"],[data-route="/work"])';
  // ARIA and inert change accessibility/interaction, not paint. When they
  // sit at or above a known transcript, they cannot reset its skin. Still
  // reject masks *inside* a transcript (e.g. virtual/recycled individual rows).
  const transcriptPaintHost=':is('+dotMessageLane+',.messaging-root,'+workThreadLane+','+workCardLane+')';
  const transcriptChild=':is('+dotMessageLane+',.messaging-root,'+workThreadLane+','+workCardLane+','+chatTurn+')';
  const messageMask=accessMask+':not('+transcriptPaintHost+',:has('+transcriptChild+'))';
  const messageExcluded=':is('+cardPaintBoundary+','+messageMask+')';
  const messageGuard=':not('+accessMask+','+messageExcluded+','+messageExcluded+' *)';
  const authored=(role)=>':is('+chatLane+','+workThreadLane+' [data-message-id]) [data-message-author-role="'+role+'"]';
  const prose=':is(.markdown,[data-message-content],[data-testid="message-content"])';
  const legacyReply='[data-response-annotation-conversation]';
  const legacyOutgoing='[data-user-message-bubble]';
  const roleReply=authored('assistant')+' '+prose+':not('+prose+' '+prose+','+legacyReply+','+legacyReply+' *,:has('+legacyReply+'))';
  const outgoingShape=':is(.user-message-bubble,.whitespace-pre-wrap,[data-message-content])';
  const roleOutgoing=authored('user')+' '+outgoingShape+
    ':not('+legacyOutgoing+','+legacyOutgoing+' *,:has('+legacyOutgoing+'),'+outgoingShape+' '+outgoingShape+')';
  const sharedMessageLane=':is('+dotMessageLane+','+workThreadLane+' [data-message-id],main [data-message-id])';
  const dotOptionCard='[data-dot-request-card]:not([data-dot-request-card="sign-in"],[data-dot-request-card="browser"],[data-codex-approval-surface]):has(>[role=group]>[data-option-picker-choice][data-dot-request-action])';
  const sharedResourceCard=':is(:is([data-dot-file-chip],[data-dot-file-card],[data-dot-link-card])[class~="group/resource-card"],'+
    '.attachment-card.attachment-document:has(> .attachment-document-open[data-action="open-attachment"]))';
  // Observed desktop Dot file: the marked outer div paints its native 8%
  // tint; an unmarked wrapper holds the transparent shared resource component.
  // Scope this path to the message row, independent of virtualized list wrappers.
  const dotOuterFile='div[data-dot-file-card]:not([class~="group/resource-card"]):has(> [class~="group/resource-card"],> div > [class~="group/resource-card"])';
  const dotOuterFileLane=':is(.messaging-root,main.thread-pane:has(.messaging-root.messaging-embedded,.messaging-root .message-list)) .message-row';
  const workFileResult='div[class~="group/resource-card"]:has(.end-resource-default-subtitle):has(.end-resource-hover-subtitle)';
  // The inline composer request is a separate component from browser/
  // connection and OS approval flows. Style only the plate, never controls.
  const workOptionCard='[data-composer-request-card][data-codex-approval-surface][class~="@container/approval-card"]';
  const workOptionLane=':is('+workThreadLane+',[data-thread-composer-backdrop],[data-page="work"],[data-route="work"],[data-route="/work"])';
  const libraryTile=':is('+libraryContext+','+libraryMain+') div[data-library-card][class~="group/library-card"]:has([data-library-item-action])'+cardGuard;
  const replyCards=[
    ...(replyOptions?[dotMessageLane+' '+dotOptionCard+messageGuard,workOptionLane+' '+workOptionCard+messageGuard]:[]),
    ...(replyFiles?[sharedMessageLane+' '+sharedResourceCard+':not([data-dot-file-card] *)'+messageGuard,
      dotOuterFileLane+' '+dotOuterFile+messageGuard,workThreadLane+' '+workFileResult+messageGuard]:[])
  ].map(s=>root+' '+s).join(', ');
  const replyCss=reading?`
    ${shellNode} body {--mist-reply-plate:${wash(reading)};}
    @media (prefers-reduced-transparency: reduce) {
      ${shellNode} body {--mist-reply-plate:var(--mist-base);}
    }
    ${root} .messaging-root [data-mist-dot-bubble="incoming"]${messageGuard},
    ${root} ${legacyReply}${messageGuard},
    ${root} ${roleReply}${messageGuard} {
      background-color:var(--mist-reply-plate)!important;
      background-image:none!important;
      border-radius:8px;
    }
    ${replyCards?`${replyCards} {
      --dot-activity-bubble-background:var(--mist-reply-plate);
      background-color:var(--mist-reply-plate)!important;
      background-image:none!important;
      border-radius:${theme.Radius}px!important;
    }` : ''}
  `:'';
  const settingsRoot='[data-settings-panel],.settings-dialog-content,main[data-route="settings"],main[data-route^="/settings/"],[data-testid="settings-dialog"]';
  const settingsRow='div[data-settings-search-entry][role=group][aria-label]';
  // Native shared settings section. Require its actual header AND body
  // contract; a generic section, inline search anchor or arbitrary text does
  // not become a bubble.
  const settingsSection='[class~="group/settings"][data-density] section.flex.flex-col'+
    ':has(> div.flex.justify-between > div.flex.min-w-0.flex-1.flex-col > div.text-default)'+
    ':has(> div.flex.flex-col[class~="gap-1.5"])';
  const settingsHeader=':scope > div.flex.justify-between > div.flex.min-w-0.flex-1.flex-col';
  const settingsBody=':scope > div.flex.flex-col[class~="gap-1.5"]';
  const profileTrigger='.sidebar-item button[aria-haspopup="menu"][aria-expanded="true"][aria-controls]';
  const nativeOpenMenu='[role=menu][data-radix-menu-content][data-state=open]';
  const settingsBlocked=':is([role=alertdialog],[data-auth-dialog],[data-approval],[data-checkout],[data-permission-prompt],[data-security-prompt],'+
    '[data-stripe-checkout-dialog],[data-codex-terminal],[data-code-editor],[data-editor-root],[data-mcp-app-portal-target],'+
    '[data-file-preview],[data-media-viewer],[hidden],'+paintMaskOff+')';
  const settingsGuardText=/安全验证|登录验证|验证码|密码|付款|账单|身份验证|操作授权/;
  const settingsExtraText='h1,h2,h3,h4,h5,h6,p,dt,dd,legend,label,[role=heading],[data-settings-description],[data-settings-label]';
  const settingsNoText='button,a,input,textarea,select,summary,pre,code,table,svg,[role=switch],[role=combobox],[role=tab],[role=option],[role=menuitem],[contenteditable],[data-settings-search-entry]:not([role=group])';
  const settingsPlateAttr='data-mist-settings-plate';
  const settingsCss=globalSurfaces&&reading?`
    ${shellNode} body [${settingsPlateAttr}]:not([role=menuitem]:is([data-highlighted],:focus),[role=menuitemcheckbox]:is([data-highlighted],:focus),[role=menuitemradio]:is([data-highlighted],:focus)) {
      background-color:var(--mist-reply-plate)!important;
      background-image:none!important;
      border-radius:${theme.Radius}px!important;
    }
    ${shellNode} body [${settingsPlateAttr}]:not(:focus-visible,:focus-within,[data-highlighted]) {
      box-shadow:inset 0 0 0 1px color-mix(in srgb,currentColor 14%,transparent);
    }
  `:'';
  const catalogCss=catalogSurfaces?`
    /* Only the native Library and Plugin directory chrome, never artwork. */
    ${root} ${libraryTile} {background-color:${wash(74)}!important;}
    ${root} ${catalogHeader} {backdrop-filter:none!important;}
    ${root} ${catalogHeader}::before {
      background-color:color-mix(in srgb,var(--mist-shell-base) 60%,transparent)!important;
      background-image:none!important;
      backdrop-filter:none!important;
      box-shadow:none!important;
    }
    ${root} ${pluginMain} ${pluginCard}:not([aria-disabled="true"],[data-disabled]) {
      background-color:color-mix(in srgb,var(--mist-shell-base) 74%,transparent)!important;
    }
    @media (prefers-reduced-transparency: reduce) {
      ${root} ${libraryTile}, ${root} ${catalogHeader}::before,
      ${root} ${pluginMain} ${pluginCard}:not([aria-disabled="true"],[data-disabled]) {
        background-color:var(--mist-shell-base)!important;backdrop-filter:none!important;
      }
    }
  `:'';
  const overlayCss=overlaySurfaces?`
    ${tagFor('dialog')} {background-color:var(--mist-dialog)!important;background-image:none!important;}
    ${tagFor('popover')} {background-color:var(--mist-popover)!important;background-image:none!important;}
    ${tagFor('popover')}${moreMenu},${shellNode} body ${moreMenu} {
      background-color:color-mix(in srgb,var(--mist-shell-base) 78%,transparent)!important;
      background-image:none!important;
      backdrop-filter:blur(16px) saturate(120%)!important;
    }
    @media (prefers-reduced-transparency: reduce) {
      ${tagFor('dialog')}, ${tagFor('popover')}${moreMenu},${shellNode} body ${moreMenu} {background-color:var(--mist-shell-base)!important;backdrop-filter:none!important;}
    }
    ${tagFor('scrim')},${tagFor('dialog')}::backdrop {background:var(--mist-scrim)!important;}
  `:'';
  const surfaceCss=globalSurfaces?`
    ${shellNode} body {
      --mist-panel:color-mix(in srgb,var(--mist-shell-base) 88%,transparent);
      --mist-dialog:color-mix(in srgb,var(--mist-shell-base) 97%,transparent);
      --mist-popover:color-mix(in srgb,var(--mist-shell-base) 97%,CanvasText 3%);
      --mist-scrim:rgba(0,0,0,.42);
    }
    ${tagFor('page')},${tagFor('page')}::before,${tagFor('page')}::after {background:transparent!important;}
    ${tagFor('panel')} {background-color:var(--mist-panel)!important;background-image:none!important;}
    @media (prefers-reduced-transparency: reduce) {
      ${tagFor('panel')} {background-color:var(--mist-shell-base)!important;}
    }
    ${catalogCss} ${overlayCss}
  `:'';
  function routeKind(node,suffix){
    const parts=[node.getAttribute('data-page'),node.getAttribute('data-route'),node.getAttribute('data-view'),
      node.getAttribute('data-app-panel'),node.dataset.testid?.replace(new RegExp('-(?:'+suffix+')$'),'')];
    return parts.find(x=>x&&routes.has(x.toLowerCase()));
  }
  function protectedNode(node){
    if(node.closest(protectedSurface))return true;
    for(let n=node;n&&n!==doc.body;n=n.parentElement){
      const label=[n.id,n.dataset?.testid,n.getAttribute('aria-label')].filter(Boolean).join(' ');
      if(sensitiveMarker.test(label)||/安全验证|身份验证|验证码|授予权限|授权确认|确认付款|输入密码|本人確認|認証コード/.test(label))return true;
    }
    return false;
  }
  function chooseMain(){
    const prior=Array.from(app?.querySelectorAll(main)||[]).find(n=>
      !n.closest(fileDock+','+popupGeometry)&&paintVisible(n,30,30));
    if(!globalSurfaces||!app)return prior;
    let best=null,score=0;
    for(const n of Array.from(app.querySelectorAll(main+','+pageCandidate)).slice(0,80)){
      if(protectedNode(n)||n.closest('.app-shell-left-panel,'+fileDock+','+popupGeometry)||!paintVisible(n,90,45))continue;
      const r=n.getBoundingClientRect();
      if(!n.matches(main+',main,[role=main],[data-app-shell-main-surface],'+actualPage)&&!routeKind(n,'page'))continue;
      const x=Math.min(innerWidth,r.right)-Math.max(0,r.left),y=Math.min(innerHeight,r.bottom)-Math.max(0,r.top);
      if(x<innerWidth*.28||y<innerHeight*.26)continue;
      const val=x*y*(n.matches(main)?1.3:n.matches('[data-app-shell-main-pane],[data-app-shell-active-page]')?1.2:1);
      if(val>score){best=n;score=val;}
    }
    return best||prior;
  }
  const sideSelector = root+' .app-shell-left-panel'+(globalSurfaces?', '+root+' [data-mist-shell-sidebar]':'');
  const style=doc.createElement('style');
  style.id=key;
  style.dataset.mist=revision;
  let app=doc.getElementById('root');
  const back=doc.createElement('canvas');
  back.setAttribute('aria-hidden','true');
  back.setAttribute('data-mist-canvas',revision);
  const ctx=back.getContext('2d',{alpha:false});
  if(!ctx)return 'blocked';

  const exclusive='button,a,input,textarea,select,[contenteditable=true],[role=button],[role=radio],[role=tab],[role=tablist],[role=menu],[role=dialog],[role=listbox],[role=tooltip],[aria-modal=true],.composer-surface-chrome,[data-user-message-bubble],[data-response-annotation-conversation],article,pre,code,[data-message-id]';
  // Keep all native layout and hit testing. The single backing canvas lives outside React.
  style.textContent=`
    html:root[data-codex-window-type="electron"][data-mist-paused] body > canvas[data-mist-canvas]{display:none!important;}
    html:root[data-codex-window-type="electron"][data-mist-paused] body #root#root#root *,html:root[data-codex-window-type="electron"][data-mist-paused] body *{backdrop-filter:none!important;}
    html:root[data-codex-window-type="electron"][data-mist-paused] body{--mist-panel:var(--mist-shell-base);--mist-dialog:var(--mist-shell-base);--mist-popover:var(--mist-shell-base);--mist-reply-plate:var(--mist-shell-base);--mist-scrim:transparent;}
    html:root[data-codex-window-type="electron"][data-mist-paused] body [data-mist-cover]{background-image:none!important;}
    html:root[data-codex-window-type="electron"] body { background:transparent!important; }
    ${shellNode} body { --mist-shell-base:light-dark(#fafafa,#18191b); --mist-base:var(--mist-shell-base); }
    ${shellNode}[data-mist-tone="dark"] body { --mist-shell-base:#18191b; }
    ${shellNode}[data-mist-tone="light"] body { --mist-shell-base:#fafafa; }
    html:root[data-codex-window-type="electron"] body > canvas[data-mist-canvas] {
      position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;
      display:block!important;z-index:-2147483000!important;pointer-events:none!important;
      padding:0!important;margin:0!important;border:0!important;max-width:none!important;max-height:none!important;
    }
    ${root} { --mist-base:var(--mist-shell-base,light-dark(#fafafa,#18191b));background:transparent!important; }
    ${root}::before,${root}::after,
    ${root} ${main},${root} ${main}::before,${root} ${main}>:is(main,[role=main]),
    ${root} [data-mist-clear],${root} [data-mist-clear]::before,${root} [data-mist-clear]::after,
    ${root} [data-app-shell-main-titlebar],${root} [data-app-shell-main-titlebar]::before,
    ${root} [data-app-shell-main-titlebar]::after {
      background:transparent!important;
    }
    ${root} ${main}::after,${root} [data-mist-clear]::before,${root} [data-mist-clear]::after {
      background:transparent!important;box-shadow:none!important;
    }
    ${root} [data-app-shell-main-titlebar],
    ${root} [data-app-shell-main-titlebar]::before,
    ${root} [data-app-shell-main-titlebar]::after,
    ${root} [data-mist-toolbar],
    ${root} [data-mist-toolbar]::before,
    ${root} [data-mist-toolbar]::after {
      box-shadow:none!important;backdrop-filter:none!important;
    }
    ${root} [data-mist-clear] {background-color:transparent!important;background-image:none!important;}
    ${root} ${fileDock}[data-mist-clear] {--app-shell-panel-background:transparent;}
    ${root} [data-mist-menu],${root} [role=menubar] {
      background:var(--mist-base)!important;
    }
    ${sideSelector} {
      background:transparent!important;
      box-shadow:${theme.Divider?'inset -1px 0 0 color-mix(in srgb,currentColor 18%,transparent), 5px 0 18px #0002':'none'}!important;
      border-right-color:transparent!important;
    }
    html[data-mist-loading] body #root#root :is([data-mist-wait],.app-shell-left-panel,[data-mist-menu],[data-app-loading],[data-app-splash],.loading-screen,.splash-screen),
    html[data-mist-loading] body #root#root [data-mist-wait]::before,
    html[data-mist-loading] body #root#root [data-mist-wait]::after {
      background:transparent!important;box-shadow:none!important;
    }
    ${theme.InputGlass ? `${root} [data-mist-liner],
    ${root} [data-mist-liner]::before,${root} [data-mist-liner]::after,
    ${root} [data-mist-input]::before,${root} [data-mist-input]::after {
      background:transparent!important;backdrop-filter:none!important;box-shadow:none!important;
    }
    ${root} [data-mist-input]:not(${dotOuter}),
    ${shellNode} body ${nativeDotSurface} {
      ${glass}
      --composer-layout-surface-fill:${wash(theme.GlassOpacity)}!important;
      --composer-layout-surface-background:${wash(theme.GlassOpacity)}!important;
      box-shadow:none!important;
      border-radius: ${theme.Radius}px !important;
      border-color: color-mix(in srgb,currentColor 22%,transparent) !important;
    }
    ${root} .ComposerSurface-kBJVbE[data-mist-input],
    ${shellNode} body ${nativeDotSurface} {
      transition-property:none!important;
    }
    ${root} [data-mist-input]:not(${dotOuter}):focus-within {
      border-color: color-mix(in srgb,${accent} 65%,transparent) !important;
    }` : ''}
    @media (prefers-reduced-transparency: reduce) {
      ${root} [data-mist-input]:not(${dotOuter}),
      ${shellNode} body ${nativeDotSurface} {background-color:var(--mist-base)!important;backdrop-filter:none!important;}
    }
    /* The real thread has dedicated fade plates; preserve scrolling, masks and composer layout. */
    ${root} [data-mist-thread-edge],
    ${root} [data-mist-thread-edge]::before,
    ${root} [data-mist-thread-edge]::after {
      background-color:transparent!important;
      background-image:none!important;
      box-shadow:none!important;
    }
    /* Native Dot header/footer paint has its own lifecycle, independent of editor focus and DOM geometry. */
    ${shellNode}[data-mist-dot-edge-active] ${dotNativeThread} ${dotHeaderFade},
    ${shellNode}[data-mist-dot-edge-active] ${dotNativeThread} ${dotHeaderFade}::before,
    ${shellNode}[data-mist-dot-edge-active] ${dotNativeThread} ${dotHeaderFade}::after {
      background:transparent!important;
    }
    ${root} ${nativeDotFooter} .composer-wrap:not([data-has-composer-surface]) {
      border-bottom-color:transparent!important;
    }
    ${root} ${agentPreviewFade},
    ${root} ${agentPreviewFill},
    ${shellNode} body ${dotTranscriptHost},
    ${shellNode} body ${dotTranscriptLayer},
    ${shellNode} body ${dotTranscriptLayer}::before,
    ${shellNode} body ${dotTranscriptLayer}::after,
    ${root} ${nativeDotFooter} .composer-disclaimer-above .background-uNUrfY[aria-hidden="true"] {
      background:transparent!important;
    }
    /* Text uses matched message plates; replyCss paints only known safe card
       shells and text, without modifying attachments or interactive content. */
    ${root} .messaging-root [data-mist-fit-after-dock] {width:fit-content!important;max-inline-size:100%;}
    ${root} .messaging-root .thread-pane,
    ${root} .messaging-root .composer-disclaimer {
      background-color:transparent!important;
    }
    ${theme.TintBubble ? `${root} .messaging-root [data-mist-dot-bubble="outgoing"]${messageGuard},
    ${root} ${legacyOutgoing}${messageGuard},
    ${root} ${roleOutgoing}${messageGuard} {
      background-color:${outgoingFill}!important;
      background-image:none!important;
      border-radius:${theme.Radius}px!important;
    }` : ''}
    ${replyCss}
    ${settingsCss}
    ${theme.Highlight ? `${root} :is(.app-shell-left-panel,[data-mist-shell-sidebar],[data-app-shell-floating-left-panel]) :is([data-app-action-sidebar-thread-active="true"],[data-app-action-sidebar-thread-selected="true"]) {
      background: color-mix(in srgb, ${accent} 21%, transparent) !important;
      box-shadow: inset 3px 0 ${accent} !important;
    }` : ''}
    ${theme.Hover ? `${root} :is(.app-shell-left-panel,[data-mist-shell-sidebar],[data-app-shell-floating-left-panel]) :is([data-app-action-sidebar-thread-active="false"],[data-app-action-sidebar-thread-selected="false"]):not([data-app-action-sidebar-thread-active="true"],[data-app-action-sidebar-thread-selected="true"]):hover {
      background: color-mix(in srgb, ${accent} 13%, transparent) !important;
    }` : ''}
  ${surfaceCss}
  `;
  function crop(w,h,ratio,zoom,fit,anchor,px,py) {
    // Match the editor: only the current pane matters, not the first layout painted.
    zoom=Math.max(100,zoom);
    const bw=fit===2?w:(fit===1?Math.min:Math.max)(w,h*ratio);
    const bh=fit===2?h:bw/ratio;
    // Reveal the remaining image before stretching only the exhausted axis.
    const width=Math.ceil(Math.max(w,bw*zoom/100));
    const height=Math.ceil(Math.max(h,bh*zoom/100));
    const bound=(span,size,a,p)=>Math.min(0,Math.max(span-size,Math.round((span-size)*a+p*size)));
    return {width,height,x:bound(w,width,anchor,px),y:bound(h,height,.5,py)};
  }
  if(old && !old.dataset.mist)return 'conflict';
  let frame=0, last='', dead=false;
  let cleared=new Set(),paintedBars=new Set(),menu=null;
  const scheme=matchMedia('(prefers-color-scheme: dark)');
  const toolbar='[data-app-shell-main-titlebar],[data-app-shell-titlebar],[role=toolbar],header'+
    (globalSurfaces?', [data-app-shell-header-toolbar], [data-app-shell-inline-page-header]':'');
  const resize=new ResizeObserver(update);
  let trackedSide,trackedMain,barAnchors=new Set();
  const dockTabsByPane=new Map();
  function track(){
    const next=doc.getElementById('root');
    const replaced=next!==app;
    if(replaced){
      clearInputs();clearSurfaceRoles();clearThreadEdges();clearDotBubbles();clearDotFit();clearSettingsPlates();setVisualMasks(new Set());
      for(const n of cleared)n.removeAttribute('data-mist-clear');
      for(const n of Array.from(owned.keys()))release(n);
      for(const n of paintedBars)n.removeAttribute('data-mist-toolbar');
      paintedBars.clear();cleared.clear();barAnchors.clear();dockTabsByPane.clear();
      menu?.removeAttribute('data-mist-menu');menu=null;app=next;
    }
    const sidebarCandidate=n=>{
      if(n.closest(popupGeometry)||!paintVisible(n,1,24))return false;
      const r=n.getBoundingClientRect();
      return r.left<8&&r.width>1&&r.height>innerHeight*.35&&r.right<innerWidth-40;
    };
    const nativeSide=Array.from(app?.querySelectorAll('.app-shell-left-panel')||[]).find(sidebarCandidate);
    const s=nativeSide||(globalSurfaces?Array.from(app?.querySelectorAll(actualSide)||[]).find(sidebarCandidate):null),m=chooseMain();
    if(replaced||s!==trackedSide||m!==trackedMain){
      if(globalSurfaces&&s!==trackedSide){
        trackedSide?.removeAttribute('data-mist-shell-sidebar');
        if(s&&!s.matches('.app-shell-left-panel'))s.setAttribute('data-mist-shell-sidebar','');
      }
      resize.disconnect();if(app)resize.observe(app);
      if(s)resize.observe(s);
      if(m)resize.observe(m);
      trackedSide=s;trackedMain=m;
    }
  }
  const owned=new Map();
  function override(el,k,v){
    if(!owned.has(el))owned.set(el,new Map());
    const map=owned.get(el),s=el.style,cur=s.getPropertyValue(k),priority=s.getPropertyPriority(k);
    let prior=map.get(k);
    if(!prior||prior.written!==cur||priority!=='important')map.set(k,prior={cur,priority});
    if(cur!==v||priority!=='important')s.setProperty(k,v,'important');
    prior.written=s.getPropertyValue(k);
  }
  function releaseProp(el,k){
    const map=owned.get(el); if(!map)return;
    const p=map.get(k); if(!p)return;
    if(el.style.getPropertyValue(k)===p.written&&el.style.getPropertyPriority(k)==='important'){
      if(p.cur)el.style.setProperty(k,p.cur,p.priority); else el.style.removeProperty(k);
    }
    map.delete(k);
  }
  function release(el){
    for(const [k,p] of owned.get(el)||[]){
      if(el.style.getPropertyValue(k)===p.written&&el.style.getPropertyPriority(k)==='important'){
        if(p.cur)el.style.setProperty(k,p.cur,p.priority);
        else el.style.removeProperty(k);
      }
    }
    owned.delete(el);
  }
  const editorSelector='textarea:not([readonly]),[contenteditable="true"],[contenteditable="plaintext-only"],[role="textbox"],#prompt-textarea,.ProseMirror';
  const composerChrome='.composer-surface-chrome,[data-composer-surface],[data-testid="composer"],[data-type="composer"],[data-composer-root],[data-codex-composer-root][data-dot-composer],#composer-background';
  const outside='.app-shell-left-panel,header,[role=menu],[role=dialog],[role=search],[role=searchbox],[aria-modal=true],[data-message-id],[data-user-message-bubble],article,.monaco-editor,.cm-editor,pre,code,[data-response-annotation-conversation]';
  const protectedPart='.reply-chain-host,.reply-chain-composer,button,a,svg,img,video,canvas,[role=button],[role=menu],[role=listbox],[role=dialog],[role=tab],[data-testid*="attachment"],[data-attachment],[data-file-id],[contenteditable=false]';
  let boxes=new Set(),liners=new Set(),visibleComposers=new Set();
  const opaque=cs=>cs.backgroundImage!=='none'||!['transparent','rgba(0, 0, 0, 0)'].includes(cs.backgroundColor);
  // Use paint visibility only for trusted outer shell/layout surfaces, not
  // interactive controls. ARIA and inert are intentionally left untouched.
  function paintVisible(el,minWidth=1,minHeight=1){
    if(!el?.isConnected||el.closest('[hidden]'))return false;
    const r=el.getBoundingClientRect();
    if(Math.min(innerWidth,r.right)-Math.max(0,r.left)<minWidth||
       Math.min(innerHeight,r.bottom)-Math.max(0,r.top)<minHeight)return false;
    for(let n=el;n&&n!==doc.documentElement;n=n.parentElement){
      const cs=getComputedStyle(n);
      if(cs.visibility!=='visible'||cs.display==='none'||Number(cs.opacity)<=0.02)return false;
    }
    return true;
  }
  function visible(el,minWidth=1,minHeight=1,allowOwnAriaHidden=false){
    return !!el?.isConnected&&!el.closest('[inert]')&&
       !(allowOwnAriaHidden?el.parentElement:el)?.closest('[aria-hidden="true"]')&&paintVisible(el,minWidth,minHeight);
  }
  function unmarkSurface(n){
    const entry=layers.get(n);
    if(n.getAttribute('data-mist-surface-role')===entry?.role)n.removeAttribute('data-mist-surface-role');
    if(entry?.portal)n.removeAttribute('data-mist-portal');
    if(entry?.inline)release(n);
    layers.delete(n);
  }
  function clearSurfaceRoles(){for(const n of layers.keys())unmarkSurface(n);}
  function syncSurfaces(){
    if(!globalSurfaces||!app||stage){clearSurfaceRoles();return;}
    const next=new Map();
    function role(n,portal){
      const scrim=n.matches(scrimCandidate);
      if(!overlaySurfaces&&(scrim||n.matches(dialogCandidate+','+popoverCandidate)))return;
      const backing=n.matches('[data-app-shell-surface-backing]')&&n.getAttribute('aria-hidden')==='true'&&
        getComputedStyle(n).pointerEvents==='none'&&!n.querySelector('button,a,input,[tabindex],[contenteditable]');
      const previous=layers.get(n)?.role;
      const shellPaint=!portal&&!n.closest(popupGeometry)&&(n===trackedMain||
        n.matches(main+','+actualPage+','+actualSide+', [data-app-shell-floating-left-panel]')||previous==='page'||previous==='panel');
      if(n===trackedSide||protectedNode(n)||n.matches('button,input,textarea,select,a,[role=button],.app-shell-left-panel,[data-mist-menu]')||
         n.closest('[data-mist-input],[data-mist-liner]')||!(shellPaint?paintVisible(n,12,8):visible(n,12,8,scrim||backing)))return;
      const r=n.getBoundingClientRect();
      let found=null;
      if(scrim){
        const guarded=Array.from(n.parentElement?.querySelectorAll(dialogCandidate+',[role=alertdialog]')||[]).slice(0,16)
          .some(el=>visible(el,40,30)&&(protectedNode(el)||el.querySelector(sensitiveStrong)));
        if(!guarded&&r.width>=innerWidth*.65&&r.height>=innerHeight*.55)found='scrim';
      }else if(n.matches(dialogCandidate)){
        if(!n.querySelector(sensitiveStrong))found='dialog';
      }else if(n.matches(popoverCandidate)){
        const tooltip=n.matches('[role=tooltip]');
        if(!n.querySelector(sensitiveStrong)&&(!n.matches('[popover]')||n.matches(':popover-open'))&&r.width>=(tooltip?12:70)&&r.height>=(tooltip?8:22))found='popover';
      }else if(!portal&&!n.closest(dialogCandidate+','+popoverCandidate)){
        const primary=n===trackedMain||n.matches(main+','+actualPage+', [data-app-shell-main-surface]');
        const known=n.matches(pageCandidate)&&routeKind(n,'page');
        if((primary||known)&&r.width>=Math.min(360,innerWidth*.4)&&r.height>=innerHeight*.35)found='page';
        else if(n.matches('[data-browser-sidebar-toolbar="true"]')&&r.width>=100&&r.height>=20)found='panel';
        else if((known||n.matches(actualSide+', [data-app-shell-floating-left-panel]')||n.matches(panelCandidate)&&(routeKind(n,'panel|card')||
                n.hasAttribute('data-app-panel')||n.matches('[data-surface-role="panel"]')))&&r.width>=100&&r.height>=40)
          found='panel';
      }
      if(found)next.set(n,{role:found,portal,inline:layers.get(n)?.role===found&&!!layers.get(n)?.inline});
    }
    for(const n of Array.from(app.querySelectorAll(main+','+surfaceCandidate)).slice(0,150))role(n,false);
    if(overlaySurfaces)for(const n of Array.from(doc.body.children).slice(0,40)){
      if(n===app||n===back||protectedNode(n))continue;
      if(n.matches(dialogCandidate+','+popoverCandidate+','+scrimCandidate))role(n,true);
      if(n.matches(portalCandidate))
        for(const panel of Array.from(n.querySelectorAll(dialogCandidate+','+popoverCandidate+','+scrimCandidate)).slice(0,28))role(panel,true);
    }
    for(const [n,prev] of Array.from(layers)){
      const repl=next.get(n);
      if(!repl||repl.role!==prev.role||repl.portal!==prev.portal)unmarkSurface(n);
    }
    for(const [n,entry] of next){
      if(!layers.has(n)){
        n.setAttribute('data-mist-surface-role',entry.role);
        if(entry.portal)n.setAttribute('data-mist-portal','');
      }
      layers.set(n,entry);
    }
  }
  function applySurfaceStyles(){
    if(!globalSurfaces||stage)return;
    const targets={page:'transparent',panel:'var(--mist-panel)',dialog:'var(--mist-dialog)',
      popover:'var(--mist-popover)',scrim:'var(--mist-scrim)'};
    for(const [n,entry] of layers){
      releaseProp(n,'backdrop-filter');
      for(const [prop,value] of [['background-color',targets[entry.role]],['background-image','none']]){
        if(n.style.getPropertyPriority(prop)==='important'){
          const next=prop==='background-color'&&entry.role==='popover'&&n.matches(moreMenu)
            ?(reducedTransparency.matches?'var(--mist-shell-base)':'color-mix(in srgb,var(--mist-shell-base) 78%,transparent)'):value;
          override(n,prop,next);entry.inline=true;
        }
      }
    }
  }
  const composerHint='[class*="composer" i],[data-testid*="composer" i],[id*="composer" i]';
  function buttonMeansSend(button){
    const name=(button.getAttribute('aria-label')||button.title||button.textContent||'').trim();
    return /^(send(?: message| prompt)?|submit prompt|发送(?:消息|提示词)?|送信|전송)$/i.test(name)||
      button.matches('[data-testid="send-button"],[data-testid="composer-send-button"]');
  }
  function inertDecor(n){
    return n.matches('div,span')&&!n.textContent.trim()&&
      getComputedStyle(n).pointerEvents==='none'&&
      !n.closest(protectedPart)&&!n.querySelector(protectedPart+','+editorSelector+',[tabindex],a,input,select,label,form,iframe,[role=combobox],[role=checkbox],[role=switch]');
  }
  function findComposers(){
    if(!app||!trackedMain)return;
    const next=new Set(),inside=new Set(),measure=new Set();
    const nativeDots=Array.from(doc.querySelectorAll(mainDotComposer)).filter(n=>!n.closest(fileDock));
    const fields=new Set(trackedMain.querySelectorAll(editorSelector));
    for(const dot of nativeDots)for(const field of dot.querySelectorAll(editorSelector))fields.add(field);
    for(const field of fields){
      const dotHost=field.closest(mainDotComposer);
      const nativeDot=!!dotHost;
      if(field.closest(outside+','+composerExcluded)||field.matches('[type=search],[aria-autocomplete=list][role=combobox],:disabled')||
         !visible(field,nativeDot?1:48,nativeDot?1:5))continue;
      // Shared standalone composer can paint its radius and fill on a decorative
      // sibling and duplicate opaque fill on the editor body when attachments mount.
      // Only use this contract where the editor belongs to that exact native body.
      const body=field.closest('[data-composer-body]');
      const layout=body?.closest('[data-composer-surface-variant]');
      const verifiedBody=nativeDot?(dotHost.contains(body)?body:null):body;
      if(nativeDot&&(!verifiedBody||!visible(verifiedBody,90,20)))continue;
      let picked=null,score=-1;
      const path=[];
      const fieldHint=[field.id,field.getAttribute('data-testid'),field.getAttribute('aria-label'),field.getAttribute('placeholder')].filter(Boolean).join(' ');
      if(/\b(?:feedback|search|comment|review|rename|filter)\b|反馈|搜索|重命名|筛选/i.test(fieldHint)||
         field.closest('[id*="feedback" i],[data-testid*="feedback" i],[role=search]'))continue;
      const prompt=field.matches('#prompt-textarea,[data-testid*="composer" i]')||
        /(?:^|\b)(?:ask anything|message chatgpt|enter a prompt|chat message)(?:\b|$)|询问任何问题|问问 ChatGPT|输入提示词/i.test(fieldHint);
      for(let node=field;node&&node!==app&&path.length<11;node=node.parentElement){
        if(node.matches(main+',main,body,[role=main]'))break;
        const r=node.getBoundingClientRect();
        if(!nativeDot&&((r.width>innerWidth*.99&&r.height>innerHeight*.55)||r.height>innerHeight*.87))break;
        if(nativeDot&&!dotHost.contains(node))break;
        path.push(node);
        if(r.width<(nativeDot?90:155)||r.height<(nativeDot?20:26)||!visible(node,90,20))continue;
        if(node.matches(dotOuter)||(nativeDot&&node!==verifiedBody))continue;
        const known=node===verifiedBody||node.matches(composerChrome);

        const hint=known||node.matches(composerHint);
        const controls=Array.from(node.querySelectorAll('button,[role=button]')).slice(0,20);
        const hasSend=controls.some(b=>buttonMeansSend(b)&&visible(b,5,5));
        if(!hint&&!prompt&&!hasSend)continue;
        const cs=getComputedStyle(node);
        const round=parseFloat(cs.borderTopLeftRadius)>=6||parseFloat(cs.borderBottomLeftRadius)>=6;
        const rank=(known?12:0)+(controls.length?4:0)+(hasSend?3:0)+(round?5:0)+(opaque(cs)?3:0)+(hint?2:0)+(node===field?0:1);
        if(rank>score){picked=node;score=rank;}
      }
      if(!picked)continue;
      const nativeLayout=layout&&(nativeDot?dotHost.contains(layout):trackedMain.contains(layout))&&
        !layout.closest(composerExcluded+','+fileDock);
      if(nativeLayout&&!layout.matches(standaloneComposer))continue;
      const paint=nativeLayout&&verifiedBody&&layout.matches(standaloneComposer)
        ?[layout,...layout.querySelectorAll(composerPlate)].find(n=>n.matches(composerPlate)&&
          n.closest('[data-composer-surface-variant]')===layout&&visible(n,90,20,true)&&
          (n===layout||n===verifiedBody||(!n.contains(verifiedBody)&&
          getComputedStyle(n).pointerEvents==='none'&&!n.querySelector('button,a,input,textarea,[contenteditable],[tabindex],iframe')))):null;
      next.add(paint||picked);measure.add(paint?verifiedBody:picked);
      if(paint){
        // These are the proven shared layout/body layers, never the full-width
        // reply host, scroll gradient, send controls, or attachment previews.
        inside.add(layout);inside.add(verifiedBody);
        for(const input of verifiedBody.querySelectorAll('[data-composer-input]')){
          if(input.closest('[data-composer-body]')===verifiedBody&&!input.matches(editorSelector))inside.add(input);
        }
      }
      for(const n of path){
        if(n===picked)continue;
        if(picked.contains(n))inside.add(n);
        else {
          const r=n.getBoundingClientRect(),b=picked.getBoundingClientRect();
          const footer=n.matches('footer,[role=contentinfo]') || getComputedStyle(n).position==='sticky';
          if((r.width<=b.width+100 || footer) && r.height<=b.height+108 && !n.closest(protectedPart)){
            inside.add(n);
            // Only bounded, fully inert decoration branches; don't walk into sibling dialogs or controls.
            let budget=20;
            const q=Array.from(n.children).filter(child=>!child.contains(field)).map(child=>[child,0]);
            while(q.length&&budget-->0){
              const [child,depth]=q.shift();
              if(!inertDecor(child))continue;
              inside.add(child);
              if(depth<3)for(const el of Array.from(child.children).slice(0,10))q.push([el,depth+1]);
            }
          }
        }
      }
    }
    for(const n of next){
      const r=n.getBoundingClientRect();
      for(const part of n.querySelectorAll('div,form,section,footer,[aria-hidden=true]')){
        if(part.closest(protectedPart)||part.closest(editorSelector))continue;
        const p=part.getBoundingClientRect();
        if(p.width>=r.width*.66&&p.height>=16&&p.height<=r.height+3)inside.add(part);
      }
      inside.delete(n);
    }
    visibleComposers=measure;
    if(!theme.InputGlass)return;
    for(const n of next)inside.delete(n);
    for(const n of inside)if(ownDotDecoration(n))inside.delete(n);
    for(const n of boxes)if(!next.has(n)){n.removeAttribute('data-mist-input');release(n);}
    for(const n of liners)if(!inside.has(n)){n.removeAttribute('data-mist-liner');release(n);}
    for(const n of inside){
      if(!n.hasAttribute('data-mist-liner'))n.setAttribute('data-mist-liner','');
      if(n.style?.getPropertyPriority('background-color'))override(n,'background-color','transparent');
      if(n.style?.getPropertyPriority('background-image'))override(n,'background-image','none');
    }
    for(const n of next){
      if(!n.hasAttribute('data-mist-input'))n.setAttribute('data-mist-input','');
      if(n.style.getPropertyPriority('background-color'))override(n,'background-color',reducedTransparency.matches?'var(--mist-base)':wash(theme.GlassOpacity));
      if(n.style.getPropertyPriority('background-image'))override(n,'background-image','none');
      if(n.style.getPropertyPriority('backdrop-filter'))override(n,'backdrop-filter',theme.Blur&&!reducedTransparency.matches?'blur('+theme.Blur+'px) saturate(125%)':'none');
      if(n.style.getPropertyPriority('border-radius'))override(n,'border-radius',theme.Radius+'px');
    }
    boxes=next;liners=inside;
  }
  function clearInputs(){
    for(const n of boxes){n.removeAttribute('data-mist-input');release(n);}
    for(const n of liners){n.removeAttribute('data-mist-liner');release(n);}
    boxes.clear();liners.clear();visibleComposers.clear();
  }
  const dotRow='.messaging-root .message-list .message-row[data-message-id]';
  const dotBubble='.message-bubble-surface > .message-bubble,.incoming-message-surface';
  const dotRich='[data-orbit-message-parts],[data-orbit-message-block],[data-dot-typing],.system-message,.reply-chain-backdrop,'+
    '[data-dot-request-card],[data-dot-file-chip],[data-dot-file-card],[data-dot-link-card],.attachment-card.attachment-document,'+
    '[data-attachment],[data-file-id],[data-testid*="attachment"],[data-testid*="activity-card"],[data-testid*="link-preview"],iframe,video,audio,canvas,pre';
  let settingsPlates=new Set();
  function clearSettingsPlates(){
    for(const n of settingsPlates)n.removeAttribute(settingsPlateAttr);
    settingsPlates.clear();
  }
  function syncSettingsPlates(){
    const next=new Set();
    if(globalSurfaces&&reading){
      const privateControl=sensitiveStrong+',[data-approval],[data-auth-dialog],[data-checkout],[data-security-prompt],[data-permission-prompt],iframe,[data-editor-root]';

      function privateText(n){
        const name=(n?.textContent||'').trim().slice(0,100);
        return sensitiveMarker.test(name)||settingsGuardText.test(name);
      }
      const sectionNames='h1,h2,h3,h4,h5,h6,legend,[role=heading],.text-default';
      const secureControls=sensitiveStrong+',[data-security-prompt],[data-permission-prompt]';
      const secureSettings=n=>{
        const panel=n.closest(settingsRoot);
        for(let el=n;el&&el!==panel;el=el.parentElement){
          if(el.matches('section,fieldset,[role=group]')&&
             (el.querySelector(secureControls)||privateText(el.querySelector(sectionNames))))return true;
        }
        return false;
      };
      function take(n){
        if(n&&!n.closest(settingsBlocked)&&!protectedNode(n)&&!n.querySelector(privateControl)&&
           (!n.closest(settingsRoot)||!secureSettings(n)))next.add(n);
      }
      for(const panel of Array.from(doc.querySelectorAll(settingsRoot)).slice(0,20)){
        if(protectedNode(panel)||panel.closest(settingsBlocked))continue;
        for(const n of Array.from(panel.querySelectorAll(settingsRow)).slice(0,260))
          if(n.closest(settingsRoot)===panel)take(n);
        for(const section of Array.from(panel.querySelectorAll(settingsSection)).slice(0,100)){
          if(section.closest(settingsRoot)!==panel||section.closest(settingsBlocked)||protectedNode(section))continue;
          const header=section.querySelector(settingsHeader);
          if(privateText(header?.querySelector(':scope > .text-default')))continue;
          take(header);
          const body=section.querySelector(settingsBody);
          if(body&&!body.querySelector(settingsRow))take(body);
        }
        // Standalone headings/descriptions/labels in the real settings
        // container, including subpages that don't use the indexed component.
        // Never style a generic div by its text or walk into a secure panel.
        const claimedText=new Set(next);
        for(const n of Array.from(panel.querySelectorAll(settingsExtraText)).slice(0,360)){
          if(n.closest(settingsRoot)!==panel||n.closest(settingsNoText)||n.querySelector(settingsNoText+','+settingsExtraText)||
             !n.textContent.trim()||privateText(n))continue;
          let claimed=false;
          for(let a=n;a&&a!==panel;a=a.parentElement)
            if(claimedText.has(a)){claimed=true;break;}
          if(!claimed)take(n);
        }
      }
      // Some native settings groups nest a searchable row inside another.
      // Leave one bottom plate at the leaf, rather than stacking opacities.
      for(const n of next)for(let a=n.parentElement;a&&a.closest(settingsRoot);a=a.parentElement)next.delete(a);

      if(overlaySurfaces&&app){
        const menus=new Set();
        function controlled(trigger){
          const id=trigger.getAttribute('aria-controls');
          const menu=id&&id.length<=180?doc.getElementById(id):null;
          const owner=menu?.getAttribute('aria-labelledby');
          if(menu?.matches(nativeOpenMenu)&&(!owner||(trigger.id&&owner.split(/\s+/).includes(trigger.id)))&&
             !menu.closest(settingsBlocked)&&!protectedNode(menu)&&visible(menu,50,20))menus.add(menu);
        }
        // Do not guess from a generic Radix role. Only the identified native
        // profile button and its actual controlled Help/submenu portal.
        for(const trigger of app.querySelectorAll(profileTrigger))
          if(/^(open profile menu|打开个人资料菜单)$/i.test((trigger.getAttribute('aria-label')||'').trim()))controlled(trigger);
        const appMenu=doc.getElementById('application-menu-content');
        if(appMenu)for(const menu of [appMenu,...appMenu.querySelectorAll('[role=menu][data-state=open]')])
          if(menu.matches('[role=menu][data-state=open]')&&!menu.closest(settingsBlocked)&&
             !protectedNode(menu)&&visible(menu,50,20))menus.add(menu);
        for(const menu of menus){
          if(menus.size>12)break;
          for(const sub of menu.querySelectorAll('[aria-haspopup="menu"][aria-expanded="true"][aria-controls]'))controlled(sub);
          for(const label of Array.from(menu.querySelectorAll('[data-menu-row-content]')).slice(0,80))
            if(!label.matches('button,a,input,[role=menuitem],[role=menuitemcheckbox],[role=menuitemradio]')&&
                label.closest('[role=menu]')===menu&&!label.querySelector('[data-menu-row-content]')&&!privateText(label))take(label);
          // Some profile/Help variants render a plain menu label without
          // data-menu-row-content. Keep styling scoped to the owned portal.
          for(const item of Array.from(menu.querySelectorAll('[role=menuitem],[role=menuitemcheckbox],[role=menuitemradio]')).slice(0,80)){
            if(item.closest('[role=menu]')!==menu||item.querySelector('[data-menu-row-content],[role=menu]')||privateText(item))continue;
            for(const leaf of item.querySelectorAll(':scope > :is(span,div),:scope > :is(span,div) > :is(span,div)'))
              if(!leaf.matches('[aria-hidden=true],[data-shortcut],[role]')&&!leaf.children.length&&leaf.textContent.trim())take(leaf);
            if(!item.children.length&&item.textContent.trim())take(item);
          }
        }
      }
    }
    for(const n of settingsPlates)if(!next.has(n))n.removeAttribute(settingsPlateAttr);
    for(const n of next)if(!settingsPlates.has(n))n.setAttribute(settingsPlateAttr,'');
    settingsPlates=next;
  }
  let visualMasks=new Set();
  function setVisualMasks(next){
    for(const n of visualMasks)if(!next.has(n)){n.removeAttribute(visualMaskAttr);dotDirty=true;}
    for(const n of next)if(!visualMasks.has(n)){n.setAttribute(visualMaskAttr,'');dotDirty=true;}
    visualMasks=next;
  }
  function syncVisualMasks(){
    const next=new Set();
    if(!stage&&app&&trackedMain){
      const layoutLane='.messaging-root,.message-list,'+workThreadLane+',[data-app-shell-main-pane],[data-app-shell-pane-content-viewport],'+
        '[data-thread-composer-backdrop],[data-page="work"],[data-route="work"],[data-route="/work"]';
      const masks=new Set();
      // Windows has a separate Popcorn context-menu host. It stays native
      // and may use a plain wrapper rather than a Radix menu portal.
      const secureOverlay='[role=alertdialog],[data-auth-dialog],[data-approval],[data-checkout],[data-permission-prompt],[data-security-prompt]';
      function desktopMenu(n){
        if(!n.matches(desktopContextMenu)||!visible(n,45,18)||n.matches('[data-state=closed]')||
           n.closest(openReply+','+quickChat+','+secureOverlay+',article,[data-message-id]')||
           n.querySelector(secureOverlay+','+sensitiveStrong))return false;
        return !!n.querySelector('[role=menuitem],[role=menuitemcheckbox],[role=menuitemradio],button,[tabindex="0"]');
      }
      function hold(el){
        for(let n=el;n&&n!==doc.documentElement;n=n.parentElement)
          if(n.matches(accessMask)&&!n.closest(openReply+','+quickChat+','+dialogCandidate+','+popoverCandidate)&&
             !protectedNode(n)&&paintVisible(n,80,35))masks.add(n);
      }
      if(!protectedNode(trackedMain)&&paintVisible(trackedMain,100,50)){
        hold(trackedMain);
        for(const lane of Array.from(trackedMain.querySelectorAll(layoutLane)).slice(0,32))
          if(!protectedNode(lane)&&paintVisible(lane,100,50))hold(lane);
      }
      if(masks.size){
        const overlay='[role=menu],[role=listbox],dialog[open],[role=dialog][aria-modal="true"]';
        const native=Array.from(doc.querySelectorAll(desktopContextMenu)).slice(0,32).some(desktopMenu)||
          Array.from(doc.querySelectorAll(overlay)).slice(0,64).some(n=>
          !protectedNode(n)&&!n.closest(openReply+','+quickChat+',article,[data-message-id],'+
            '[data-auth-dialog],[data-approval],[data-checkout],[data-permission-prompt],[data-security-prompt]')&&
          !n.matches('[data-state="closed"]')&&visible(n,45,18)&&
          !!n.querySelector('button,[role=menuitem],[role=option],a[href],input,select,[tabindex="0"]')&&
          (n.matches('dialog[open],[aria-modal="true"],[data-state="open"]')||
            !!n.closest(portalCandidate)||!app.contains(n)));
        if(native)for(const n of masks)next.add(n);
      }
    }
    setVisualMasks(next);
  }
  const dotMarkers=new Set();
  let dotDirty=true;
  function clearDotBubbles(){
    dotDirty=true;
    for(const n of dotMarkers)n.removeAttribute('data-mist-dot-bubble');
    dotMarkers.clear();
  }
  function syncDotBubbles(){
    if(stage||!app||!(theme.TintBubble||reading)){if(dotMarkers.size)clearDotBubbles();return;}
    if(!dotDirty)return;
    dotDirty=false;
    const next=new Map();
    const rows=app.querySelectorAll(dotRow);
    // Do not leave older items unthemed. Work only after a structural/role
    // change, not on each scroll, focus change, or streamed text mutation.
    for(let i=rows.length-1;i>=0;i--){
      const row=rows[i];
      if(row.matches('.system-message,[data-dot-typing]')||row.closest(dialogCandidate+','+popoverCandidate)||
         row.matches(accessMask)||row.closest(messageExcluded))continue;
      const outgoing=row.matches('.self:not(.assistant)');
      if(outgoing?!theme.TintBubble:!reading)continue;
      for(const bubble of Array.from(row.querySelectorAll(dotBubble)).slice(0,5)){
        if(bubble.closest('.message-row')!==row||bubble.matches(dotRich)||bubble.closest(dotRich)||
           bubble.matches(accessMask)||bubble.closest(messageExcluded)||bubble.querySelector(dotRich))continue;
        // A single physical plate per message; never tint both nested wrappers.
        if(bubble.querySelector(dotBubble))continue;
        next.set(bubble,outgoing?'outgoing':'incoming');
      }
    }
    for(const el of dotMarkers)if(!next.has(el)){el.removeAttribute('data-mist-dot-bubble');dotMarkers.delete(el);}
    for(const [el,role] of next){
      if(el.getAttribute('data-mist-dot-bubble')!==role)el.setAttribute('data-mist-dot-bubble',role);
      dotMarkers.add(el);
    }
  }
  const fittedDotText='.message-row[data-message-id][data-dot-message]:not(.self):not(.assistant) .message-bubble-surface > .message-bubble > .message-text > [data-fitted-message-text]';
  const dotFitHosts=new Map(),dotFitMarkers=new Set();
  const dotFitResize=new ResizeObserver(schedule);
  function clearDotFit(){
    for(const n of dotFitMarkers)n.removeAttribute('data-mist-fit-after-dock');
    dotFitMarkers.clear();dotFitHosts.clear();dotFitResize.disconnect();
  }
  function syncDotFit(){
    if(stage||!app){if(dotFitHosts.size||dotFitMarkers.size)clearDotFit();return;}
    const split=Array.from(app.querySelectorAll(fileDock+' '+activeDockTab)).some(n=>visible(n,70,90)&&!protectedNode(n));
    const hosts=new Set(Array.from(app.querySelectorAll('.messaging-root .message-list')).filter(n=>!n.closest(fileDock)&&visible(n,80,80)));
    for(const n of dotFitHosts.keys())if(!hosts.has(n)){dotFitResize.unobserve(n);dotFitHosts.delete(n);}
    for(const n of dotFitMarkers){
      if(split||!hosts.has(n.closest('.message-list'))||n.closest(dotRich)||n.querySelector(dotRich)){
        n.removeAttribute('data-mist-fit-after-dock');dotFitMarkers.delete(n);
      }
    }
    for(const host of hosts){
      const width=host.clientWidth;
      let data=dotFitHosts.get(host);
      if(!data){data={narrow:0,closed:0,settle:0};dotFitHosts.set(host,data);dotFitResize.observe(host);}
      if(split){
        data.narrow=width;data.closed=0;data.settle=0;
        continue;
      }
      if(data.narrow){
        if(!data.closed)data.closed=performance.now();
        if(width>data.narrow+64&&width>=data.narrow*1.28){
          if(data.settle++<2){schedule();continue;}
          for(const n of host.querySelectorAll(fittedDotText)){
            if(n.closest('.message-list')!==host||n.closest(dialogCandidate+','+popoverCandidate+',[data-approval],[data-auth-dialog],[data-security-prompt]')||n.closest(dotRich)||n.querySelector(dotRich)||
               n.children.length!==1||!n.firstElementChild.matches('[data-fit-line]')||!/^\d+(?:\.\d+)?px$/.test(n.style.width)||
               n.style.getPropertyPriority('width'))continue;
            const cached=parseFloat(n.style.width);
            if(cached<80||cached>data.narrow*.96||cached>width*.72||n.textContent.trim().length<42)continue;
            const range=doc.createRange();range.selectNodeContents(n.firstElementChild);
            const lines=new Set(Array.from(range.getClientRects(),r=>Math.round(r.top)));
            if(lines.size<2)continue;
            n.setAttribute('data-mist-fit-after-dock','');dotFitMarkers.add(n);
          }
          data.narrow=0;data.closed=0;
        }else if(performance.now()-data.closed>800){data.narrow=0;data.closed=0;}
      }
    }
  }
  const threadLayout='[class~="group/thread-scroll-layout"],[data-thread-scroll-layout],.thread-scroll-container';
  const threadDock='[data-thread-composer-backdrop]';
  const threadEdges=new Map();
  const edgePaint={'background-color':'transparent','background-image':'none','box-shadow':'none'};
  function cleanEdge(el){
    const props=threadEdges.get(el);
    if(!props)return;
    for(const [k,p] of props)
      if(el.style.getPropertyValue(k)===p.written&&el.style.getPropertyPriority(k)==='important'){
        if(p.value)el.style.setProperty(k,p.value,p.priority);else el.style.removeProperty(k);
      }
    el.removeAttribute('data-mist-thread-edge');threadEdges.delete(el);
  }
  function clearThreadEdges(){for(const el of threadEdges.keys())cleanEdge(el);doc.documentElement.removeAttribute('data-mist-dot-edge-active');}
  function syncThreadEdges(){
    if(stage||!app||!trackedMain){clearThreadEdges();return;}
    const keep=new Map(), scopes=[];
    const bodyQuery=threadDock+' [data-composer-body]';
    function take(el,role){
      if(!el||protectedNode(el)||el.closest(dialogCandidate+','+popoverCandidate)||(!app.contains(el)&&!role.startsWith('live-dot-')))return;
      if(!keep.get(el)?.startsWith('live-dot-'))keep.set(el,role);
    }
    let activeDotEdge=false;
    for(const owner of doc.querySelectorAll(dotPaintOwner)){
      const o=owner.getBoundingClientRect(),styleOwner=getComputedStyle(owner);
      if(o.width<220||o.height<22||o.top<innerHeight*.40||o.bottom>innerHeight+60||
         styleOwner.visibility!=='visible'||styleOwner.display==='none'||Number(styleOwner.opacity)<.07)continue;
      activeDotEdge=true;
      for(const el of owner.querySelectorAll('.transcriptBackdrop-I_4iC6 > .background-uNUrfY')){
        const d=el.getBoundingClientRect();
        if(d.width>=o.width*.85&&d.height>1&&d.height<245&&Math.abs(d.bottom-o.bottom)<36&&
           (el.getAttribute('aria-hidden')==='true'||getComputedStyle(el).pointerEvents==='none')&&
           !el.querySelector('button,[tabindex],input,textarea,[contenteditable],iframe,video,canvas'))take(el,'live-dot-bottom');
      }
      for(const el of doc.querySelectorAll(dotHeaderFade)){
        const d=el.getBoundingClientRect();
        if(d.top>=-8&&d.top<=155&&d.height>1&&d.height<210&&d.width>=o.width*.85&&
           Math.abs(d.left-o.left)<48&&Math.abs(d.right-o.right)<48&&
           !el.querySelector('button,[tabindex],input,textarea,[contenteditable],iframe,video,canvas'))take(el,'live-dot-top');
      }
    }
    // The two observed paints can remain on the thread surface while the
    // editor itself is reparented. Match the live painter pair by pane bounds.
    const liveDotLane=Array.from(doc.querySelectorAll('.messaging-root.messaging-embedded,'+dotPaintOwner)).some(n=>{
      const r=n.getBoundingClientRect(),c=getComputedStyle(n);
      return !n.closest(paintExcluded+','+inertPaintOff)&&r.width>=innerWidth*.52&&r.height>=22&&r.bottom>=innerHeight-185&&
        c.visibility==='visible'&&c.display!=='none'&&Number(c.opacity)>.07;
    });
    if(liveDotLane){
      const pure=n=>!n.closest(paintExcluded)&&!protectedNode(n)&&
        (n.getAttribute('aria-hidden')==='true'||getComputedStyle(n).pointerEvents==='none')&&
        !n.querySelector('button,[tabindex],input,textarea,[contenteditable],iframe,video,canvas');
      const tops=Array.from(doc.querySelectorAll(dotHeaderFade)).filter(n=>{
        const r=n.getBoundingClientRect();return pure(n)&&r.width>=innerWidth*.55&&r.height>1&&r.height<210&&r.top>=-8&&r.top<175;
      });
      const bottoms=Array.from(doc.querySelectorAll('.transcriptBackdrop-I_4iC6 > .background-uNUrfY')).filter(n=>{
        const r=n.getBoundingClientRect();return pure(n)&&r.width>=innerWidth*.55&&r.height>1&&r.height<235&&r.bottom>=innerHeight-160&&r.bottom<=innerHeight+50;
      });
      for(const top of tops)for(const bottom of bottoms){
        const t=top.getBoundingClientRect(),b=bottom.getBoundingClientRect();
        if(Math.abs(t.left-b.left)>=24||Math.abs(t.right-b.right)>=24)continue;
        activeDotEdge=true;take(top,'live-dot-top');take(bottom,'live-dot-bottom');
      }
    }
    doc.documentElement.toggleAttribute('data-mist-dot-edge-active',activeDotEdge);
    for(const body of Array.from(trackedMain.querySelectorAll(bodyQuery)).slice(0,16)){
      const dock=body.closest(threadDock);
      if(protectedNode(dock)||dock.closest(dialogCandidate+','+popoverCandidate))continue;
      // The footer's reference compositor can itself be an inert aria-hidden paint clone.
      if(!visible(body,140,20)){
        const bref=body.getBoundingClientRect(),css=getComputedStyle(body),wrapper=getComputedStyle(dock);
        if(bref.width<140||bref.height<20||css.visibility!=='visible'||wrapper.visibility!=='visible'||
           dock.closest('[hidden]')||!dock.closest('[data-thread-scroll-footer="true"],.footer-A8ZvKV'))continue;
      }
      const footer=dock.closest('.footer-A8ZvKV,footer,[role=contentinfo]')||
         dock.closest('[data-thread-scroll-footer="true"]')?.parentElement;
      const scope=dock.closest(threadLayout)||footer?.closest(threadLayout)||trackedMain;
      const r=body.getBoundingClientRect(),sr=scope.getBoundingClientRect();
      // New-chat cards in the middle are not the persistent footer.
      if(r.bottom<sr.top+sr.height*.62||r.top>=sr.bottom||r.top<sr.top)continue;
      if(!footer&&!dock.hasAttribute('data-pip-obstacle')&&!dock.closest(threadLayout))continue;
      scopes.push(scope);
      take(footer,'footer');
      take(dock,'backdrop');
    }
    for(const scope of new Set(scopes)){
      const pane=(scope.closest(main)||trackedMain).getBoundingClientRect();
      for(const fade of Array.from(app.querySelectorAll('[data-app-shell-fade]')).slice(0,32)){
        if(fade.getAttribute('aria-hidden')!=='true'||fade.querySelector('button,a,input,[contenteditable],[tabindex]'))continue;
        const r=fade.getBoundingClientRect();
        const overlap=Math.min(pane.right,r.right)-Math.max(pane.left,r.left);
        if(r.top>=pane.top-8&&r.top<=pane.top+120&&r.height<=140&&r.height>0&&
          overlap>=Math.min(pane.width*.7,r.width*.85)&&r.width>=pane.width*.55)take(fade,'top');
      }
      for(const el of Array.from(scope.querySelectorAll('.background-uNUrfY[aria-hidden="true"],[data-thread-footer-background] > [aria-hidden="true"]')).slice(0,30)){
        if(!el.textContent.trim()&&!el.querySelector('button,a,input,textarea,select,[tabindex],[contenteditable]')&&
           getComputedStyle(el).pointerEvents==='none')take(el,'paint');
      }
    }
    for(const el of threadEdges.keys())if(!keep.has(el))cleanEdge(el);
    for(const [el,role] of keep){
      let props=threadEdges.get(el);
      if(!props){props=new Map();threadEdges.set(el,props);el.setAttribute('data-mist-thread-edge',role);}
      for(const [prop,value] of Object.entries(edgePaint)){
        const prior=props.get(prop), current=el.style.getPropertyValue(prop), priority=el.style.getPropertyPriority(prop);
        if(priority!=='important'&&!role.startsWith('live-dot-'))continue;
        if(prior?.written===current&&priority==='important')continue;
        if(role.startsWith('live-dot-')){
          const actual=getComputedStyle(el).getPropertyValue(prop).trim();
          if(actual===value||(prop==='background-color'&&actual==='rgba(0, 0, 0, 0)'))continue;
        }
        el.style.setProperty(prop,value,'important');
        props.set(prop,{value:current,priority,written:el.style.getPropertyValue(prop)});
      }
    }
  }
  const splashSelector='[data-app-loading],[data-testid="loading-screen"],[data-app-splash],.loading-screen,.splash-screen,.splash';
  function waiting(){
    if(!app||!trackedMain)return true;
    if(globalSurfaces?Array.from(app.querySelectorAll(dialogCandidate)).slice(0,16).some(el=>visible(el,40,30)):
       app.querySelector('[aria-modal=true]:not([hidden]),[role=dialog]:not([hidden])'))return false;
    for(const panel of app.querySelectorAll(splashSelector)){
      const r=panel.getBoundingClientRect();
      if(r.width>innerWidth*.9&&r.height>innerHeight*.9&&getComputedStyle(panel).visibility!=='hidden')return true;
    }
    const b=trackedMain.getBoundingClientRect();
    if(b.width<30||b.height<30)return true;
    if(globalSurfaces&&(routeKind(trackedMain,'page')||trackedMain.matches('[data-app-shell-active-page]'))&&
       !trackedMain.matches('[aria-busy="true"]')&&!trackedMain.querySelector('[role=progressbar]'))return false;
    if(trackedMain.querySelector(editorSelector+',.composer-surface-chrome,[data-message-id],article,[data-response-annotation-conversation],[data-user-message-bubble]'))return false;
    if(trackedMain.querySelector('button,[role=button],a,iframe,img,video,canvas,[role=tabpanel]'))return false;
    const accessibleText=trackedMain.innerText?.trim()||'';
    if(accessibleText&&!trackedMain.querySelector('[role=progressbar],[aria-busy="true"]'))return false;
    return true;
  }
  let busyPanels=new Set(),stage=false;
  function stageView(on){
    const next=new Set();
    if(on){
      doc.documentElement.setAttribute('data-mist-loading','');
      if(app){
        const q=[app];
        for(let i=0;i<q.length&&i<64;i++){
          const n=q[i];
          if(n.matches('dialog,[role=dialog],[role=alertdialog],[aria-modal=true],button,video,img,svg,canvas,iframe'))continue;
          if(n!==app){
            const r=n.getBoundingClientRect();
            if(r.height<innerHeight*.54||r.width<innerWidth*.44)continue;
            next.add(n);
          }
          for(const child of Array.from(n.children).slice(0,18))q.push(child);
        }
      }
    }else doc.documentElement.removeAttribute('data-mist-loading');
    for(const n of busyPanels)if(!next.has(n)){
      n.removeAttribute('data-mist-wait');n.removeAttribute('data-mist-cover');release(n);
    }
    for(const n of next){
      if(!busyPanels.has(n))n.setAttribute('data-mist-wait','');
      const r=n.getBoundingClientRect();
      if(n.matches(splashSelector)&&r.width>=innerWidth*.9&&r.height>=innerHeight*.9){
        // An overlay above an existing page must remain opaque; otherwise the old input and text
        // show through while its replacement is loading. Reuse the full-canvas crop.
        if(!n.hasAttribute('data-mist-cover'))n.setAttribute('data-mist-cover','');
        continue;
      }
      if(n.hasAttribute('data-mist-cover')){n.removeAttribute('data-mist-cover');release(n);}
      if(n.style.getPropertyPriority('background-color'))override(n,'background-color','transparent');
      if(n.style.getPropertyPriority('background-image'))override(n,'background-image','none');
    }
    busyPanels=next;stage=on;
  }
  function paintSplash(w,h,dark){
    if(doc.documentElement.hasAttribute('data-mist-paused'))return;
    const offset=crop(w,h,img.naturalWidth/img.naturalHeight,theme.Zoom,theme.Fit,
      theme.Fit===2?.5:theme.Position/2,theme.PanX,theme.PanY);
    const rgb=dark?'24,25,27':'250,250,250';
    const tint='rgba('+rgb+','+(theme.Veil/100)+')';
    for(const n of busyPanels){
      if(!n.hasAttribute('data-mist-cover'))continue;
      const r=n.getBoundingClientRect();
      override(n,'background-color','rgb('+rgb+')');
      override(n,'background-image','linear-gradient('+tint+','+tint+'),url("'+img.src+'")');
      override(n,'background-size','100% 100%,'+offset.width+'px '+offset.height+'px');
      override(n,'background-position','0 0,'+(offset.x-r.left)+'px '+(offset.y-r.top)+'px');
      override(n,'background-repeat','no-repeat');
    }
  }
  function outsideCover(){
    for(const n of Array.from(doc.body.children).slice(0,40)){
      if(n===app||n===back||n.matches('dialog,[role=dialog],[role=alertdialog],[aria-modal=true],[popover],script,style,'+scrimCandidate)||layers.has(n))continue;
      const r=n.getBoundingClientRect(),cs=getComputedStyle(n);
      if(r.left>8||r.top>8||r.right<innerWidth-8||r.bottom<innerHeight-8||
         !['absolute','fixed'].includes(cs.position)||Number(cs.opacity)<.99||cs.visibility!=='visible'||
         (cs.zIndex!=='auto'&&Number(cs.zIndex)<0))continue;
      // Only claim coverage for a viewport-sized painted opaque color, not a transparent image or a dialog.
      const color=cs.backgroundColor;
      if(color.startsWith('rgb(')||/^rgba\([^)]*,\s*1\s*\)$/.test(color))return true;
    }
    return false;
  }
  // Detect a missed new native paint layer instead of claiming visual success.
  // Read-only, runs on explicit/periodic status, never on typing or every animation frame.
  function dotEdgeCover(){
    const candidates=new Set(app.querySelectorAll(dotScope));
    for(const host of doc.querySelectorAll(mainDotComposer))candidates.add(host);
    for(const pane of candidates){
      const composer=pane.matches(mainDotComposer);
      if((!composer&&!pane.querySelector(mainDotComposer))||!visible(pane,160,composer?40:200))continue;
      const p=pane.getBoundingClientRect();
      const decorations=Array.from(pane.querySelectorAll('div[aria-hidden="true"],span[aria-hidden="true"]'));
      for(const el of decorations.length<=160?decorations:[...decorations.slice(0,80),...decorations.slice(-80)]){
        if(protectedNode(el)||el.closest(paintExcluded+',[role=alertdialog],[role=menu]')||el.textContent.trim()||
           el.querySelector('button,a,input,textarea,[contenteditable],[tabindex],iframe,canvas,video,svg,img'))continue;
        const r=el.getBoundingClientRect(),css=getComputedStyle(el);
        if(css.pointerEvents!=='none'||css.visibility!=='visible'||Number(css.opacity)<.18||
           r.width<p.width*.8||r.height<20||r.height>Math.min(240,composer?Math.max(135,p.height*.75):p.height*.3)||
           (Math.abs(r.bottom-p.bottom)>115&&Math.abs(r.top-p.top)>85))continue;
        if(/^rgb\(/.test(css.backgroundColor))return true;
        const image=css.backgroundImage;
        if(image.includes('gradient(')&&(/\brgb\(/.test(image)||/rgba\([^)]*,\s*(?:0\.[2-9]\d*|1)\)/.test(image)))return true;
      }
    }
    return false;
  }
  let lastMeasure=null;
  style.mistMeasure=()=>!dead&&!stage&&lastMeasure?lastMeasure.join(','):null;
  style.mistCheck=()=>{
    if(systemColors.matches)return 'system-colors';
    if(dead||!back.isConnected||!style.isConnected||!style.sheet)return 'missing';
    if(doc.hidden)return 'hidden';
    if(paintedPixelRatio!==devicePixelRatio)schedule();
    if(stage||!app?.isConnected||!trackedMain?.isConnected)return 'loading';
    // Intentional sensitive pause hides the canvas; that is not obscured.
    if(doc.documentElement.hasAttribute('data-mist-paused'))return 'ok:paused';
    if(outsideCover()||dotEdgeCover())return 'obscured';
    if(theme.InputGlass){
      if(!boxes.size){
        // The client can replace its main composer with the native reply/request
        // UI. Do not recolor that editor or report a failed detection.
        if(Array.from(trackedMain.querySelectorAll(':is('+openReply+') [data-composer-body],'+
          workOptionLane+' '+workOptionCard+cardGuard)).some(n=>visible(n,90,20)))return 'no-composer';
        const onlyPages=new Set(['settings','library','search','plugins','plugin','apps','app-directory','gpts',
          'resources','archive','history','workspace','help','notifications','profile','discover','images',
          'automations','devices','memory','space','spaces','skills','scheduled','inbox','sites','pull-requests','remote-connections','diff','plan-summary']);
        const nodes=[trackedMain,...Array.from(trackedMain.querySelectorAll('[data-testid$="-page"],[data-page],[data-view],[data-route]')).slice(0,30)];
        const forms=trackedMain.querySelector(composerChrome+',.messaging-root,[data-thread-composer-backdrop]');
        if(globalSurfaces&&!forms&&nodes.some(n=>visible(n,120,60)&&onlyPages.has(routeKind(n,'page')?.toLowerCase())))return 'no-composer';
        return 'noinput';
      }
      let visibleBoxes=0;
      for(const el of boxes){
        if(!visible(el,90,20,el.matches(composerPlate)))continue;
        visibleBoxes++;
        const cs=getComputedStyle(el);
        if(!el.isConnected||cs.backgroundImage!=='none'||(theme.Blur>0&&!reducedTransparency.matches&&!cs.backdropFilter.includes('blur(')))return 'noinput';
      }
      if(!visibleBoxes)return 'noinput';
    }
    return style.mistDegraded?.()?'ok:degraded':'ok';
  };
  function shell(){
    const w=innerWidth,h=innerHeight;
    const s=trackedSide?.getBoundingClientRect();
    const left=s&&s.width>1&&s.height>h*.35&&s.left<8&&s.right<w-40?Math.max(0,Math.round(s.right)):0;
    let top=s&&s.top>0&&s.top<=72?Math.round(s.top):0;
    let nextMenu=null,barH=0;
    const menuSelector='[data-app-shell-titlebar],[role=menubar]'+(globalSurfaces?', [data-app-shell-application-menu-bar]':'');
    for(const n of app.querySelectorAll(menuSelector)){
      const r=n.getBoundingClientRect();
      if(r.width>=w*.75 && r.top<=4 && r.bottom>=16 && r.bottom<=68 &&
         !n.hasAttribute('data-app-shell-main-titlebar')&&!n.closest(popupGeometry)&&paintVisible(n,20,12)){
        nextMenu=n;top=Math.round(r.bottom);break;
      }
    }
    for(const n of app.querySelectorAll('[data-mist-menu]'))if(n!==nextMenu)n.removeAttribute('data-mist-menu');
    if(nextMenu!==menu){
      menu?.removeAttribute('data-mist-menu');menu=nextMenu;menu?.setAttribute('data-mist-menu','');
    }
    const fresh=new Set();
    // protectedNode exclusion must stay on even when GlobalSurfaces is off:
    // turning global surfaces off must never weaken sensitive exclusion.
    const mark=n=>{if(n!==app&&n!==menu&&app.contains(n)&&!n.closest(exclusive+','+popupGeometry)&&!ownDotDecoration(n)&&
      !protectedNode(n)&&
      !(globalSurfaces&&(n.matches('[data-app-shell-surface-backing][aria-hidden="true"]')||n.closest('[data-mist-surface-role]:not([data-mist-surface-role="page"])'))))fresh.add(n)};
    if(menu){
      for(const el of menu.querySelectorAll('div:empty,span:empty')){
        const r=el.getBoundingClientRect();if(r.width>w*.42 && r.bottom<=top+1)mark(el);
      }
    }
    const width=w-left;
    const bars=[],nextBars=new Set();
    const bar=n=>{mark(n);if(fresh.has(n))nextBars.add(n)};
    const headerCandidate=n=>n!==menu&&app.contains(n)&&
      !n.closest('.app-shell-left-panel,[role=menubar],'+fileDock+','+popupGeometry)&&
      paintVisible(n,30,16);
    // Existing unlabelled header anchors are still valid if a menu/backdrop
    // stops elementsFromPoint reaching them. Recheck real bounds every time;
    // this is not a freeze and never carries an old root or hidden bar forward.
    for(const n of new Set([...app.querySelectorAll(toolbar),...barAnchors])){
      if(!headerCandidate(n))continue;
      const r=n.getBoundingClientRect();
      if(r.width<width*.45||r.height<18||r.height>80||r.left<left-6||
         r.top<top-(barAnchors.has(n)?6:3)||r.top>top+16)continue;
      bars.push(n);barH=Math.max(barH,Math.round(r.bottom-top));bar(n);
    }
    // Include unlabelled rows and split toolbar containers, including the action rail.
    const rowY=top+Math.min(20,(barH||46)/2);
    const points=[left+4,left+width*.4,left+width*.78,w-3];
    const rowNodes=new Set();
    for(const x of points)for(const n of doc.elementsFromPoint(x,rowY)){
      if(n===app||!n.matches('div,section,header,nav,aside')||n.closest(exclusive)||!headerCandidate(n))continue;
      const r=n.getBoundingClientRect();
      if(r.left>=left-5&&Math.abs(r.top-top)<=6&&r.height>=24&&r.height<=75&&r.width>=60){
        if(r.width>=width*.45){barH=Math.max(barH,Math.round(r.bottom-top));bars.push(n);}
        rowNodes.add(n);
      }
    }
    barAnchors=new Set(bars);
    if(barH){
      for(const n of rowNodes)bar(n);
      for(const n of new Set(bars)){
        for(const child of n.querySelectorAll('div,section,nav,aside,span')){
          if(child.closest(exclusive+','+popupGeometry))continue;
          const r=child.getBoundingClientRect();
          if(r.width>30&&r.height>=barH*.72&&r.top>=top-2&&r.bottom<=top+barH+3&&
             (r.right>=w-14||r.left<=left+14||r.width>=width*.6||child.matches('[aria-hidden=true]')))bar(child);
        }
      }
    }
    // Split panes intentionally fail the normal full-width geometry check.
    // Clear only named native dock chrome and the adjoining chat shell.
    const nextDockTabs=new Map();
    for(const dock of app.querySelectorAll(fileDock)){
      if(!paintVisible(dock,85,120)||protectedNode(dock))continue;
      const oldTab=dockTabsByPane.get(dock);
      const tab=Array.from(dock.querySelectorAll(dockTabs+' '+activeDockTab))
        .find(n=>n.closest(fileDock)===dock&&paintVisible(n,70,90)&&!protectedNode(n))||
        (oldTab?.closest(fileDock)===dock&&oldTab.matches('[role=tabpanel][data-app-shell-tab-panel-controller][data-tab-id]')&&
         !!dock.closest('[aria-hidden="true"],[inert]')&&paintVisible(oldTab,70,90)&&!protectedNode(oldTab)?oldTab:null);
      if(!tab)continue;
      nextDockTabs.set(dock,tab);
      const d=dock.getBoundingClientRect();
      let split=dock.parentElement,chat=null;
      for(let i=0;i<5&&split&&split!==app&&!chat;i++,split=split.parentElement){
        chat=Array.from(split.querySelectorAll(splitChat)).find(n=>{
          if(n.contains(dock)||dock.contains(n)||protectedNode(n)||!paintVisible(n,85,120)||
             !n.querySelector('.messaging-root,[data-thread-composer-backdrop]'))return false;
          const c=n.getBoundingClientRect();
          return c.right<=d.left+12&&Math.min(c.bottom,d.bottom)-Math.max(c.top,d.top)>=100;
        });
      }
      if(!chat)continue;
      for(const layer of [dock,chat,...dock.querySelectorAll(paneViewport),
        ...chat.querySelectorAll(paneViewport+',.messaging-root')]){
        if(!protectedNode(layer)&&paintVisible(layer,85,100))mark(layer);
      }
    }
    dockTabsByPane.clear();
    for(const [pane,tab] of nextDockTabs)dockTabsByPane.set(pane,tab);
    const chatH=h-top-barH;
    // Look for full-pane containers regardless of their positioning or element type.
    // Fixed work panes and non-interactive decoration layers are common in desktop builds.
    
    const candidates=new Set(),queue=[[app,0]];
    const skip=exclusive+','+popupGeometry+',[data-mist-input],[data-mist-liner],form,'+'.app-shell-left-panel,.monaco-editor,[role=alert],iframe,img,video,canvas,svg,object,embed,picture';
    const inspect=n=>{
      if(!n||n===app||n===menu||!app.contains(n)||candidates.has(n)||n.closest(skip))return;
      candidates.add(n);
      const r=n.getBoundingClientRect();
      if(r.width<width*.73||r.height<chatH*.55||r.bottom<top+barH+chatH*.65||
         r.top>top+barH+chatH*.28||r.left>left+width*.16||r.right<w-width*.18)return;
      const cs=getComputedStyle(n);
      if(cs.display==='none'||cs.visibility==='hidden'||cs.opacity==='0')return;
      const panel=Math.abs(r.left-left)<12 && Math.abs(r.right-w)<12 && Math.abs(r.bottom-h)<15;
      const structural=n.matches(main+',main,[role=main],[role=application]')||n.contains(trackedMain)||!!n.closest(main)||
         (globalSurfaces&&!!n.closest('[data-mist-surface-role="page"]'));
      if(cs.position==='fixed'&&!structural&&!panel)return;
      if(!structural&&!panel&&cs.pointerEvents!=='none')return;
      if(n.querySelector(':scope > iframe')&&!n.matches(main))return;
      mark(n);
    };
    // Prune small subtrees, avoiding per-message and per-character walks.
    for(let index=0;index<queue.length&&index<220;index++){
      const [parent,depth]=queue[index];
      if(depth>22)continue;
      for(const child of Array.from(parent.children).slice(0,40)){
        if(child.matches(skip))continue;
        const r=child.getBoundingClientRect();
        if(r.width>=width*.68&&r.height>=chatH*.5){
          inspect(child);
          queue.push([child,depth+1]);
        }else if(getComputedStyle(child).display==='contents')queue.push([child,depth+1]);
      }
    }
    for(const n of app.querySelectorAll(main+',main,[role=main]')){
      for(let a=n;a&&a!==app;a=a.parentElement)inspect(a);
    }
    for(const x of [left+6,left+width*.5,w-7]){
      for(const y of [top+barH+13,top+barH+chatH*.53,h-12]){
        for(const n of doc.elementsFromPoint(x,y))inspect(n);
      }
    }
    for(const n of paintedBars)if(!nextBars.has(n)){n.removeAttribute('data-mist-toolbar');release(n);}
    for(const n of nextBars){
      if(!n.hasAttribute('data-mist-toolbar'))n.setAttribute('data-mist-toolbar','');
      if(n.style.getPropertyPriority('box-shadow'))override(n,'box-shadow','none');
      if(n.style.getPropertyPriority('backdrop-filter'))override(n,'backdrop-filter','none');
    }
    paintedBars=nextBars;
    for(const n of cleared)if(!fresh.has(n)){n.removeAttribute('data-mist-clear');release(n);}
    for(const n of fresh){
      if(!n.hasAttribute('data-mist-clear'))n.setAttribute('data-mist-clear','');

      // Author inline !important declarations outrank our stylesheet. Only
      // override these where the normal stylesheet was insufficient.
      const cs=getComputedStyle(n);
      if(cs.backgroundColor!=='rgba(0, 0, 0, 0)'&&cs.backgroundColor!=='transparent'){
        override(n,'background-color','transparent');

      }
      if(cs.backgroundImage!=='none')override(n,'background-image','none');
    }
    for(const n of app.querySelectorAll('[data-mist-clear]'))if(!fresh.has(n))n.removeAttribute('data-mist-clear');
    cleared=fresh;
    return {w,h,left,top,barH};
  }
  // Draw the entire image, including its hidden margins, into a clipped pane.
  // A single transform is shared by toolbar and body; no nested background offsets.
  function pane(image,l,t,w,h,z,fit,a,px,py,tint,blur,band=0){
    if(w<=0||h<=0)return;
    const b=crop(w,h,image.naturalWidth/image.naturalHeight,z,fit,a,px,py);
    const x=l+b.x,y=t+b.y;
    ctx.save();ctx.beginPath();ctx.rect(l,t,w,h);ctx.clip();
    ctx.drawImage(image,x,y,b.width,b.height);
    if(blur>0){
      const p=Math.ceil(blur*3);
      const height=band||h;
      // Copy only the required wallpaper pixels. Extend boundary colors for the blur.
      const tmp=doc.createElement('canvas');tmp.width=w+p*2;tmp.height=height+p*2;
      const c=tmp.getContext('2d');
      const u=Math.min(h,height+p);
      c.drawImage(back,l*back.width/innerWidth,t*back.height/innerHeight,w*back.width/innerWidth,u*back.height/innerHeight,p,p,w,u);
      c.drawImage(tmp,p,p,w,1,p,0,w,p);
      if(u<height+p)c.drawImage(tmp,p,p+u-1,w,1,p,p+u,w,height+p-u);
      c.drawImage(tmp,p,0,1,tmp.height,0,0,p,tmp.height);
      c.drawImage(tmp,p+w-1,0,1,tmp.height,p+w,0,p,tmp.height);
      ctx.save();ctx.beginPath();ctx.rect(l,t,w,height);ctx.clip();
      ctx.filter='blur('+blur*scale+'px) saturate(125%)';
      ctx.drawImage(tmp,l-p,t-p);ctx.restore();tmp.width=0;
    }
    ctx.globalAlpha=tint/100;ctx.fillRect(l,t,w,h);ctx.restore();
  }
  // A monitor change can alter the pixel ratio without changing the CSS viewport.
  let resolution;
  function watchResolution(){
    resolution?.removeEventListener('change',onResolution);
    resolution=matchMedia(`(resolution: ${devicePixelRatio||1}dppx)`);
    resolution.addEventListener('change',onResolution);
  }
  function onResolution(){watchResolution();schedule()}
  let scale=1,paintedPixelRatio=0;
  const syncFailures=new Map();
  const syncCooldownUntil=new Map();
  function guard(name,fn){
    const failures=syncFailures.get(name)||0;
    if(failures>=5){
      // Cooldown instead of permanent disable: one probe every 30 s.
      if(Date.now()<(syncCooldownUntil.get(name)||0))return;
      syncCooldownUntil.set(name,Date.now()+30000);
    }
    try { fn(); syncFailures.delete(name); syncCooldownUntil.delete(name); }
    catch(e){ syncFailures.set(name,failures+1);
      style.mistLastError=name+': '+(e&&e.message||e); }
  }
  style.mistDegraded=()=>Array.from(syncFailures.values()).some(n=>n>=5);
  function update(){
    if(dead)return;
    const owner=doc[registry];
    if(owner && owner!==token){ try{style.mistDispose();}catch(e){} return; }
    if(!style.isConnected){
      // Head/body replacement can orphan the style element while canvas
      // self-heals. Re-attach instead of becoming a zombie that still
      // reports ok.
      if(doc.head) doc.head.append(style);
      else return;
    }
    if(!back.isConnected && doc.body)doc.body.append(back);
    let sensitivePaused=false;
    try { sensitivePaused=syncSensitivePause(); }
    catch(e){ sensitivePaused=true;
      doc.documentElement.setAttribute('data-mist-paused','');
      style.mistLastError='sensitivePause: '+(e&&e.message||e); }
    if(sensitivePaused)clearInputs();
    guard('track',track);
    guard('stage',()=>stageView(waiting()));
    guard('visualMasks',syncVisualMasks);
    if(!sensitivePaused)guard('settingsPlates',syncSettingsPlates);
    if(!stage){
      // Retain only existing decoration on a still-visible masked editor.
      // The interactive selector and focus handling remain unchanged.
      const held=visualMasks.size&&boxes.size&&Array.from(boxes).every(n=>
        paintVisible(n,90,20)&&app.contains(n)&&!n.closest(cardExcluded)&&
        Array.from(visualMasks).some(mask=>mask.contains(n)));
      if(!held&&!sensitivePaused)guard('composers',findComposers);
    }else if(boxes.size||liners.size||visibleComposers.size)clearInputs();
    guard('surfaces',syncSurfaces);
    if(sensitivePaused){
      // After stageView/syncSurfaces so new cover/layer members are
      // included and unmark cannot undo it (R12-01/02).
      for(const n of busyPanels) if(n.hasAttribute('data-mist-cover')){
        override(n,'background-image','none');
        override(n,'background-color','var(--mist-shell-base)');
      }
      for(const [n,entry] of layers){
        override(n,'background-color',
          entry.role==='page'||entry.role==='scrim'?'transparent':'var(--mist-shell-base)');
        override(n,'background-image','none');
        override(n,'backdrop-filter','none');
        entry.inline=true;
      }
    }
    let dims=stage?{w:innerWidth,h:innerHeight,left:0,top:0,barH:0}:null;
    if(!dims)guard('shell',()=>{dims=shell()});
    if(!dims)return;
    const {w,h,left,top,barH}=dims;
    if(w<2||h<2)return;
    if(!sensitivePaused)guard('surfaceStyles',applySurfaceStyles);
    guard('threadEdges',syncThreadEdges);
    guard('dotBubbles',syncDotBubbles);
    guard('dotFit',syncDotFit);
    const tone=getComputedStyle(stage?doc.documentElement:(trackedSide||app||doc.documentElement)).colorScheme;
    const dark=tone==='dark'||(tone!=='light'&&(doc.documentElement.classList.contains('dark')||scheme.matches));
    const toneName=dark?'dark':'light';
    if(doc.documentElement.getAttribute('data-mist-tone')!==toneName)doc.documentElement.setAttribute('data-mist-tone',toneName);
    if(!stage){
      const el=[...visibleComposers].sort((a,b)=>(b.contains(doc.activeElement)?1:0)-(a.contains(doc.activeElement)?1:0)||
        (b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight))[0];
      const rect=el?.getBoundingClientRect();
      lastMeasure=[w,h,left,top,barH,rect?.x||0,rect?.y||0,rect?.width||0,rect?.height||0,dark?0:1].map(Math.round);
    }else lastMeasure=null;
    if(stage)paintSplash(w,h,dark);
    paintedPixelRatio=devicePixelRatio;
    scale=Math.min(paintedPixelRatio||1,2,Math.sqrt(18000000/(w*h)));
    const clearCatalogTop=catalogSurfaces&&!stage&&
      Array.from(app?.querySelectorAll(catalogHeader)||[]).some(n=>!n.closest(popupGeometry)&&paintVisible(n,160,24));
    const topBlur=theme.TopGlass&&barH&&!clearCatalogTop&&!reducedTransparency.matches?Math.min(6,theme.Blur):0;
    const stamp=[w,h,left,top,barH,scale,dark,stage,reducedTransparency.matches,topBlur].join('/');
    if(last===stamp)return;
    const cw=Math.ceil(w*scale),ch=Math.ceil(h*scale);
    if(back.width!==cw)back.width=cw;
    if(back.height!==ch)back.height=ch;
    ctx.setTransform(cw/w,0,0,ch/h,0,0);
    ctx.fillStyle=dark?'#18191b':'#fafafa';ctx.fillRect(0,0,w+1,h+1);
    if(stage){
      pane(img,0,0,w,h,theme.Zoom,theme.Fit,theme.Fit===2?.5:theme.Position/2,theme.PanX,theme.PanY,theme.Veil,0);
      last=stamp;return;
    }
    pane(img,left,top,w-left,h-top,theme.Zoom,theme.Fit,theme.Fit===2?.5:theme.Position/2,theme.PanX,theme.PanY,theme.Veil,
      topBlur,barH);
    if(left&&theme.Mode!==2)pane(sidebar?.img||img,0,top,left,h-top,theme.SideZoom??100,0,.5,
      theme.SidePanX??0,theme.SidePanY??0,reducedTransparency.matches&&sideGlass?100:sideOpacity,sideGlass&&!reducedTransparency.matches?theme.SideBlurRadius:0);
    last=stamp;
  }
  function moved(e){
    const n=e.target;
    if(n===trackedSide||n===trackedMain||n.contains?.(trackedSide)||
       n.matches?.('.app-shell-left-panel,'+actualSide+', [data-app-shell-main-pane]'))schedule();
  }
  function schedule(){if(!frame&&!dead)frame=requestAnimationFrame(()=>{frame=0;guard('update',update)})}
  const mutations=new MutationObserver(list=>{
    try { handleMutations(list); } catch(e){ style.mistLastError='mutations: '+(e&&e.message||e); }
  });
  function handleMutations(list){
    if(dead)return;
    // Reconcile accessibility masks in a microtask, before the next paint.
    // Do not wait one animation frame with native colours peeking through.
    try { syncSensitivePause(); }
    catch(e){ doc.documentElement.setAttribute('data-mist-paused','');
      style.mistLastError='sensitivePause: '+(e&&e.message||e); }
    if(visualMasks.size||list.some(m=>m.type==='attributes'&&
       (m.attributeName==='aria-hidden'||m.attributeName==='inert')))
      guard('visualMasks',syncVisualMasks);
    for(const m of list){
      const host=m.target.closest?.('.messaging-root');
      const moved=[...m.addedNodes,...m.removedNodes].some(n=>n.nodeType===1&&
         (n.matches('.messaging-root,.message-row,'+dotBubble+','+dotRich)||
          n.querySelector('.messaging-root,.message-row,'+dotBubble+','+dotRich)));
      if(moved||(m.type==='attributes'&&(host||m.attributeName==='inert'||m.attributeName==='aria-hidden'))){dotDirty=true;break;}
    }
    const critical=!app?.isConnected||!trackedMain?.isConnected||!back.isConnected||stage||
      list.some(m=>[...m.addedNodes].some(n=>n.nodeType===1&&n.matches(splashSelector)));
    if(critical){update();return;}
    for(const m of list){
      if(m.target.closest?.('.messaging-root .message-row')&&
        (m.type==='attributes'||[...m.addedNodes,...m.removedNodes].some(n=>n.nodeType===1&&
         (n.matches(dotBubble+','+dotRich)||n.querySelector(dotBubble+','+dotRich))))){schedule();break;}
      if(m.target.closest?.('article,[data-message-id],[data-response-annotation-conversation],pre,code'))continue;
      if(m.type==='attributes'){schedule();break;}
      if(m.target.closest?.('[contenteditable=true]'))continue;
      if([...m.addedNodes,...m.removedNodes].some(n=>n.nodeType===1)){schedule();break;}
    }
  }
  function forcedChanged(){if(systemColors.matches){try{style.mistDispose();}catch(e){} style.remove();}}
  back.addEventListener('contextrestored',()=>{last='';schedule()});
  style.mistCanvas=back;
  token.dispose=()=>{ try{style.mistDispose();}catch(e){} style.remove(); };
  style.mistDispose=()=>{
    if(doc[registry]===token)delete doc[registry];
    resolution?.removeEventListener('change',onResolution);
    dead=true;clearInputs();clearSurfaceRoles();clearThreadEdges();clearDotBubbles();clearDotFit();clearSettingsPlates();setVisualMasks(new Set());stageView(false);cancelAnimationFrame(frame);resize.disconnect();mutations.disconnect();
    systemColors.removeEventListener('change',forcedChanged);
    if(globalSurfaces)trackedSide?.removeAttribute('data-mist-shell-sidebar');
    doc.documentElement.removeAttribute('data-mist-tone');for(const a of ['data-mist-paused','data-mist-loading','data-mist-tone','data-mist-dot-edge-active'])doc.documentElement.removeAttribute(a);
    doc.removeEventListener('transitionend',moved);doc.removeEventListener('focusin',schedule);doc.removeEventListener('focusout',schedule);window.removeEventListener('resize',schedule);scheme.removeEventListener('change',schedule);reducedTransparency.removeEventListener('change',schedule);
    menu?.removeAttribute('data-mist-menu');for(const n of cleared)n.removeAttribute('data-mist-clear');
    for(const n of paintedBars)n.removeAttribute('data-mist-toolbar');
    for(const n of Array.from(owned.keys()))release(n);
    back.remove();back.width=0;
  };
  const prior=doc[registry];
  if(prior && prior!==token){ try{prior.dispose();}catch(e){} }
  for(const n of doc.querySelectorAll('body > canvas[data-mist-canvas]')) if(n!==back)n.remove();
  for(const n of doc.querySelectorAll('style[data-mist-startup]')) n.remove();
  if(old){try{old.mistDispose?.();}catch(e){}old.mistResize?.disconnect();old.remove();}
  doc[registry]=token;
  doc.head.append(style);
  doc.body.append(back);
  try{
    watchResolution();systemColors.addEventListener('change',forcedChanged);
    update();
    if(!style.sheet||!last||getComputedStyle(back).position!=='fixed')throw Error('paint blocked');
    const attrs=new Set(['class','hidden','data-state','open','aria-modal','aria-hidden','contenteditable','data-app-loading','data-app-splash','data-app-shell-fade','data-thread-footer-opaque','data-thread-scroll-footer','data-app-shell-focus-area','data-app-shell-tabs','data-app-shell-tab-panel-controller','data-tab-id','inert','role','data-app-shell-pane-content-viewport','data-app-shell-main-pane','data-composer-body','data-composer-surface-variant','data-dot-composer','data-codex-composer-root','data-quick-chat-host','data-floating-chat-surface','data-floating-chat-fit-compact']);
    attrs.add('data-popcorn-context-menu');
    // Sensitive-relevant attributes are always observed, regardless of
    // GlobalSurfaces, so an element turning sensitive triggers a recheck.
    for(const attr of ['type','autocomplete','id','name','aria-label','data-auth-dialog','data-checkout','data-approval','data-permission-prompt','data-security-prompt','data-stripe-checkout-dialog'])attrs.add(attr);
    if(globalSurfaces)for(const attr of ['aria-busy','open','role','data-settings-panel','data-settings-search-entry','data-density','aria-controls','aria-expanded','aria-labelledby','data-radix-menu-content','data-testid','data-page','data-route','data-view','id','type','autocomplete','aria-label','aria-modal','inert','data-auth-dialog','data-checkout','data-approval','data-permission-prompt','data-security-prompt','data-chatgpt-file-drop-overlay','data-app-shell-floating-left-panel','data-browser-sidebar-toolbar','data-app-action-sidebar-thread-selected','data-stripe-checkout-dialog','data-popcorn-context-menu','data-mcp-app-portal-target','data-codex-terminal','data-codex-xterm','data-sticky','data-library-item','data-library-column','data-library-share','data-file-preview'])attrs.add(attr);
    mutations.observe(doc.body,{childList:true,subtree:true,attributes:true,attributeFilter:[...attrs]});
    mutations.observe(doc.documentElement,{attributes:true,attributeFilter:['class','data-theme','style']});
    doc.addEventListener('transitionend',moved);doc.addEventListener('focusin',schedule);doc.addEventListener('focusout',schedule);window.addEventListener('resize',schedule);scheme.addEventListener('change',schedule);reducedTransparency.addEventListener('change',schedule);
  }catch(e){try{style.mistDispose();}catch(e){} style.remove();return 'blocked';}
  return style.mistCheck();
}
