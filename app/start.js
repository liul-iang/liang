// Applies only to the desktop client's main document while Mist is connected.
(start,theme,revision,key)=>{
  if(window!==window.top||location.href!=='app://-/index.html')return;
  const systemColors=matchMedia('(forced-colors: active)');
  if(systemColors.matches)return;
  const d=document, image=new Image();
  const source='data:image/jpeg;base64,'+theme.Picture;
  const scheme=matchMedia('(prefers-color-scheme: dark)');
  let sheet=null,started=false,timer,decoded=false;
  const observer=new MutationObserver(ready);
  function stop(){
    observer.disconnect();clearTimeout(timer);
    removeEventListener('resize',paint);scheme.removeEventListener('change',paint);
    systemColors.removeEventListener('change',onSystemColors);
    sheet?.remove();sheet=null;
  }
  function onSystemColors(){if(systemColors.matches)stop();}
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
      const fit=theme.Fit,zoom=Math.max(100,Number(theme.Zoom)||100)/100;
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
    if(systemColors.matches){stop();return;}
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
    started=true;observer.disconnect();
    if(d.getElementById(key)){stop();return;}
    start(theme,'apply',revision,key).then(stop,stop);
  }
  timer=setTimeout(stop,15000);
  systemColors.addEventListener('change',onSystemColors);
  observer.observe(d,{childList:true,subtree:true,attributeFilter:['data-codex-window-type'],attributes:true});
  ready();
}
