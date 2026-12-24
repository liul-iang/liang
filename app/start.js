// Applies only to the desktop client's main document while Mist is connected.
(start,theme,revision,key)=>{
  if(window!==window.top||location.href!=='app://-/index.html')return;
  const ticket=Symbol.for(key+'.startup');
  const generation={};
  const previous=document[ticket];
  if(previous&&previous.stop)previous.stop();
  document[ticket]=generation;
  generation.stop=()=>{if(document[ticket]===generation)delete document[ticket];};
  const systemColors=matchMedia('(forced-colors: active)');
  const sensitiveStrong='input[type=password],input[autocomplete="one-time-code"],'+
    'input[autocomplete="current-password"],input[autocomplete="new-password"],'+
    'input[autocomplete^="cc-"],input[name*="cc-number" i],input[id*="cc-number" i],' +
    'input[name*="card-number" i],input[id*="card-number" i],' +
    '[data-auth-dialog],[data-checkout],[data-stripe-checkout-dialog]';
  const sensitivePresent=()=>!!document.querySelector(sensitiveStrong);
  const d=document, image=new Image();
  if(!theme||typeof theme.Picture!=='string'||!/^[A-Za-z0-9+/=]+$/.test(theme.Picture))return;
  const clamp=(v,lo,hi,d)=>Number.isFinite(v)?Math.max(lo,Math.min(hi,v)):d;
  theme.Zoom=clamp(theme.Zoom,10,500,100); theme.Veil=clamp(theme.Veil,0,100,55);
  theme.PanX=clamp(theme.PanX,-1,1,0); theme.PanY=clamp(theme.PanY,-1,1,0);
  theme.Fit=[0,1,2].includes(theme.Fit)?theme.Fit:0;
  theme.Position=[0,1,2].includes(theme.Position)?theme.Position:1;
  const source='data:image/jpeg;base64,'+theme.Picture;
  const scheme=matchMedia('(prefers-color-scheme: dark)');
  let sheet=null,started=false,timer,decoded=false;
  const observer=new MutationObserver(ready);
  function stop(){
    if(document[ticket]===generation)delete document[ticket];
    observer.disconnect();clearTimeout(timer);
    removeEventListener('resize',paint);scheme.removeEventListener('change',paint);
    systemColors.removeEventListener('change',onSystemColors);
    sheet?.remove();sheet=null;
  }
  generation.stop=stop;
  function onSystemColors(){if(systemColors.matches)stop();else ready();}
  function paint(){
    if(!sheet)return;
    const root=d.documentElement,tone=getComputedStyle(root).colorScheme;
    const dark=tone==='dark'||(tone!=='light'&&(root.classList.contains('dark')||scheme.matches));
    const rgb=dark?'24,25,27':'250,250,250';
    const alpha=Math.min(100,Math.max(0,Number(theme.Veil)||0))/100;
    let wallpaper='';
    if(decoded&&innerWidth>0&&innerHeight>0){
      // The same full-viewport crop and tint as skin.js during loading.
      const w=innerWidth,h=innerHeight,ratio=image.naturalWidth/image.naturalHeight;
      const fit=theme.Fit,zoom=Math.max(100,theme.Zoom)/100;
      const bw=fit===2?w:(fit===1?Math.min:Math.max)(w,h*ratio),bh=fit===2?h:bw/ratio;
      const wi=Math.ceil(Math.max(w,bw*zoom)),hi=Math.ceil(Math.max(h,bh*zoom));
      const at=(span,size,anchor,pan)=>Math.min(0,Math.max(span-size,Math.round((span-size)*anchor+(Number(pan)||0)*size)));
      const x=at(w,wi,fit===2?.5:theme.Position/2,theme.PanX),y=at(h,hi,.5,theme.PanY);
      wallpaper='background-image:linear-gradient(rgba('+rgb+','+alpha+'),rgba('+rgb+','+alpha+')),url("'+source+'")!important;'+
        'background-size:100% 100%,'+wi+'px '+hi+'px!important;background-position:0 0,'+x+'px '+y+'px!important;'+
        'background-repeat:no-repeat!important;background-attachment:fixed!important;';
    }
    sheet.textContent='html:root{background-color:rgb('+rgb+')!important;'+wallpaper+'}'+
      'html:root body,html:root body #root,html:root body #root>:first-child,'+
      'html:root body #root :is([data-app-loading],[data-app-splash],[data-testid="loading-screen"],.loading-screen,.splash-screen,.splash){background:transparent!important}';
  }
  function ready(){
    if(systemColors.matches){sheet?.remove();sheet=null;return;}
    if(sensitivePresent()){stop();return;}
    if(started||!d.documentElement)return;
    const type=d.documentElement.dataset.codexWindowType;
    if(type&&type!=='electron'){stop();return;}
    if(!sheet){
      sheet=d.createElement('style');
      sheet.setAttribute('data-mist-startup','');
      (d.head||d.documentElement).append(sheet);paint();
      addEventListener('resize',paint);scheme.addEventListener('change',paint);
      image.src=source;
      image.decode().then(()=>{decoded=true;paint();},()=>{});
    }
    if(!d.body||!d.head||type!=='electron')return;
    if(started)return;
    started=true;
    // Keep observing until skin installs: a sensitive surface appearing
    // during decode must still stop the startup wallpaper.
    if(d.getElementById(key)){stop();return;}
    const gen=generation;
    start(theme,'apply',revision,key).then(()=>{if(document[ticket]===gen)stop();},stop);
  }
  timer=setTimeout(stop,15000);
  systemColors.addEventListener('change',onSystemColors);
  observer.observe(d,{childList:true,subtree:true,attributeFilter:['data-codex-window-type','type','autocomplete','data-auth-dialog','data-checkout','data-stripe-checkout-dialog','name','id'],attributes:true});
  ready();
}
