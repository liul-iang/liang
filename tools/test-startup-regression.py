"""Compare the startup placeholder to the in-flight renderer using the same draft."""
import io, json, sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
src=Path(sys.argv[1])
start=(src/'app/start.js').read_text(encoding='utf-8')
skin=(src/'app/skin.js').read_text(encoding='utf-8')
with sync_playwright() as p:
 browser=p.chromium.launch(executable_path=sys.argv[2],args=['--no-sandbox'])
 page=browser.new_page(viewport={'width':900,'height':600})
 page.set_content('<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><body style="margin:0"><div id=root></div></body></html>')
 result=page.evaluate("""([start,skin])=>{
  const c=document.createElement('canvas');c.width=1200;c.height=600;
  const g=c.getContext('2d');g.fillStyle='#e25c50';g.fillRect(0,0,600,600);g.fillStyle='#357cca';g.fillRect(600,0,600,600);
  const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Position:0,Zoom:155,PanX:0,PanY:0,Veil:65,Mode:2,Fit:0,Accent:0};
  const loc={href:'app://-/index.html'};
  const launch=new Function('location','return ('+start+')')(loc);
  const render=new Function('location','return ('+skin+')')(loc);
  let finish;
  launch((...args)=>new Promise(r=>{finish=()=>render(...args).then(r)}),theme,'r1','test');
  window.launchLatest=finish;
  return !!document.querySelector('[data-mist-startup]');
 }""",[start,skin])
 assert result
 sample=lambda:Image.open(io.BytesIO(page.screenshot())).convert('RGB').getpixel((720,300))
 page.wait_for_function("getComputedStyle(document.documentElement).backgroundImage.includes('data:image/jpeg')")
 old=sample()
 page.evaluate('launchLatest()')
 page.wait_for_function("!document.querySelector('[data-mist-startup]') && !!document.getElementById('test')")
 transition=sample()
 assert max(abs(a-b) for a,b in zip(old,transition))<=2,(old,transition)
 print(json.dumps({'sameDraft':True,'pixel':[720,300],'placeholder':old,'configuredLoading':transition,
                   'state':page.evaluate("document.getElementById('test').mistCheck()")}))
 browser.close()
