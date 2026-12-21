"""Run the renderer against opaque shell fixtures, not a signed-in Windows client."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile

browser = sys.argv[1]
root = Path(__file__).resolve().parent
fixture = """<!doctype html><html data-codex-window-type="electron"><head><meta charset=utf-8>
<style>
*{box-sizing:border-box}body{margin:0}#root{height:100vh;display:grid;grid-template-columns:25% 75%;background:#24242c}
.app-shell-left-panel{position:relative}
.main-surface,[data-app-shell-main-surface="default"]{position:relative;background:#25242c!important}
.main-surface::before,[data-app-shell-main-surface="default"]::before{content:"";position:absolute;inset:0;background:#25242c!important}
main{position:relative;height:100%;background:#25242c!important}
</style></head><body><div id=root><aside class=app-shell-left-panel><button data-app-action-sidebar-thread-active=true>New chat</button></aside>
<section class=main-surface><main role=main><article>Fixture</article></main></section></div><script>
const skin = new Function("location", "return (" + SOURCE + ")")({href:"app://-/index.html"});
function image(color, second) {
 const c=document.createElement('canvas'); c.width=800;c.height=500;
 const ctx=c.getContext('2d');ctx.fillStyle=color;ctx.fillRect(0,0,800,500);
 if(second){ctx.fillStyle=second;ctx.fillRect(400,0,400,500);}
 return c.toDataURL('image/jpeg').split(',')[1];
}
const theme={Picture:image('#e72b26','#2544db'),Panel:image('#36c776','#f1e944'),Mode:0,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:8,SideGlass:true,SideBlurRadius:13,SideGlassOpacity:15,SideZoom:100,SidePanX:0,SidePanY:0,Accent:1,Blur:18,GlassOpacity:43,Divider:true,Highlight:true,Hover:true};
const key='test-skin';
const main=()=>document.querySelector('.main-surface,[data-app-shell-main-surface]');
const sidebar=document.querySelector('aside');
function check(value,label){if(!value)throw Error(label);}
(async()=>{
 let decodes=0;
 const decode=HTMLImageElement.prototype.decode;
 HTMLImageElement.prototype.decode=function(){decodes++;return decode.call(this)};
 try {
   check(await skin({...theme,Mode:1,Panel:theme.Picture},'apply','same-photo',key)==='ok','same photo');
   check(decodes===1,'identical photos decoded once');
 } finally {HTMLImageElement.prototype.decode=decode}
 check(await skin(theme,'apply','shared',key)==='ok','shared mode');
 const pixel=(x,y)=>document.querySelector('canvas[data-mist-canvas]').getContext('2d').getImageData(x,y,1,1).data;
 check(pixel(780,475)[2]>150 && pixel(205,470)[0]>150,'main wallpaper edges');
 check(getComputedStyle(main(),'::before').backgroundColor==='rgba(0, 0, 0, 0)','opaque pseudo-layer cleared');
 check(getComputedStyle(document.querySelector('main')).backgroundColor==='rgba(0, 0, 0, 0)','direct main wrapper cleared');
 check(!getComputedStyle(sidebar).backgroundImage.includes(theme.Picture) && getComputedStyle(sidebar).filter==='none','shared sidebar frost');
 check(getComputedStyle(sidebar.querySelector('button')).boxShadow!=='none','existing highlight preserved');
 const original=main();original.className='';original.dataset.appShellMainSurface='default';
 check(await skin({...theme,Mode:1,SideZoom:130,SidePanX:.1},'apply','independent',key)==='ok','replacement shell variant');
 check(pixel(20,300)[1]>100 && getComputedStyle(sidebar).filter==='none','independent green sidebar');
 document.getElementById('root').style.gridTemplateColumns='360px 1fr';
 await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(r))));
 check(pixel(340,300)[1]>100,'independent image follows resize');
 check(await skin({...theme,Mode:1,SideGlass:false},'apply','unblurred',key)==='ok','independent frost switch');
 check(pixel(150,300)[1]>120,'unblurred sidebar');
 check(await skin({...theme,Mode:2},'apply','solid',key)==='ok','solid mode');
 check(getComputedStyle(sidebar).backdropFilter==='none','solid has no pointless blur');
 check(await skin(null,'clear','',key)==='clean'&&!document.getElementById(key),'cleanup');
 check(await skin({...theme,Mode:1},'apply','final',key)==='ok','final fixture');
 document.body.dataset.result='pass';
})().catch(e=>{document.body.dataset.result='fail';document.body.dataset.error=e.message;});
</script></body></html>"""

with tempfile.TemporaryDirectory() as tmp:
    html = Path(tmp) / "test.html"
    html.write_text(fixture.replace("SOURCE", json.dumps((root / "skin.js").read_text(encoding='utf-8'))), encoding="utf-8")
    subprocess.run(["node", str(root / "Test-Renderer-Driver.cjs"), browser, html.as_uri(), *sys.argv[2:]], check=True)
print("PASS: main wallpaper, shared and independent sidebar frost, crop on resize, switches and cleanup")
