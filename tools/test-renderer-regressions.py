"""Offline audit against synthetic client documents. No account, network, or app access."""
import hashlib, io, json, sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright

workspace=Path(sys.argv[1])
browser=sys.argv[2]
skin=(workspace/'app/skin.js').read_text(encoding='utf-8')
shell="""<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
html,body{margin:0;height:100%;color:white}*{box-sizing:border-box}
#root{display:flex;width:100vw;height:100vh;background:#24242c}
aside{width:235px;flex:none}.main-surface{position:relative;flex:1;background:#24242c}
.fixture{position:absolute;left:40px;right:40px;bottom:24px;height:84px;background:#626275;border-radius:18px;padding:12px}
textarea{width:85%;height:36px;background:#626275;color:white}
button{background:#166e83;color:white}
.carpet{position:fixed;inset:0;background:rgb(34,40,56);z-index:2;pointer-events:none}
</style><body><div id=root><aside class=app-shell-left-panel></aside><main class=main-surface>BODY</main></div></body></html>"""
hydrate="""source=>{
 window.skin=new Function('location','return ('+source+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=480;c.height=360;
 const x=c.getContext('2d');x.fillStyle='#daad81';x.fillRect(0,0,480,360);
 x.fillStyle='#216c94';x.fillRect(0,120,190,240);
 x.fillStyle='#cb7eaa';x.fillRect(230,180,250,180);
 window.t={Picture:c.toDataURL('image/jpeg').split(',')[1],TopGlass:true,
  InputGlass:true,Blur:14,GlassOpacity:35,Radius:22,Zoom:100,PanX:0,PanY:0,
  Mode:0,Side:20,SideGlass:false,Veil:5,Accent:1,Position:1,Fit:0};
 window.apply=(opts={})=>skin({...t,...opts},'apply','audit','audit');
 window.auditStatus=()=>document.getElementById('audit').mistCheck();
}"""
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=browser,args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1160,'height':750})
 errors=[]
 page.on('pageerror',lambda e: errors.append(str(e)))
 def load(body):
  page.goto('about:blank');page.set_content(shell.replace('BODY',body));page.evaluate(hydrate,skin)
 def stat():
  page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
  return page.evaluate("""()=>({status:window.auditStatus(),picked:[...document.querySelectorAll('[data-mist-input]')].map(n=>[n.id,n.offsetHeight,getComputedStyle(n).visibility,getComputedStyle(n).backdropFilter]), liners:[...document.querySelectorAll('[data-mist-liner]')].map(n=>n.id)})""")
 def emit(n,d): print(json.dumps(dict(case=n,**d),ensure_ascii=False))
 load('<form id="chat" class="fixture composer-surface-chrome"><textarea id="prompt-textarea"></textarea><button type="button">发送</button></form>')
 page.evaluate("apply()")
 result=stat()
 assert result['status']=='ok' and result['picked'][0][0]=='chat',result
 assert page.locator('textarea').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgba(0, 0, 0, 0)'
 page.locator('textarea').fill('draft')
 page.evaluate("()=>window.auditStatus()")
 assert page.locator('textarea').input_value()=='draft' and page.locator('textarea').evaluate('e=>e===document.activeElement')
 assert page.evaluate("skin(null,'clear','','audit')")=='clean'
 assert page.locator('[data-mist-input], [data-mist-canvas]').count()==0
 assert page.locator('textarea').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(98, 98, 117)'
 emit('legitimate composer, focus, clear',{**result,'restored':True})
 load('<form class="fixture" id="feedback"><textarea aria-label="反馈说明"></textarea><button type="button">提交反馈</button></form>')
 page.evaluate("apply()");result=stat()
 assert result['status']=='noinput' and not result['picked'],result
 emit('unrelated bottom feedback form is not counted as composer',result)
 load('<article>当前对话</article><div id="offscreen" class="fixture composer-surface-chrome" style="visibility:hidden;transform:translateY(200vh)"><button>发送</button></div>')
 page.evaluate("apply()");result=stat()
 assert result['status']=='noinput' and not result['picked'],result
 emit('hidden offscreen composer is not counted as visible',result)
 load('<form id="chat" class="fixture composer-surface-chrome"><textarea id="prompt-textarea"></textarea><button type="button">发送</button></form>')
 page.evaluate("()=>document.body.insertAdjacentHTML('beforeend','<div class=carpet></div>')")
 page.evaluate("apply()");result=stat()
 image=Image.open(io.BytesIO(page.screenshot())).convert('RGB')
 actual=image.getpixel((550,300))
 canvas=page.locator('canvas[data-mist-canvas]').evaluate('el=>[...el.getContext("2d").getImageData(550,300,1,1).data]')
 assert result['status']=='obscured' and actual==(34,40,56) and tuple(canvas[:3])!=actual,(result,actual,canvas)
 emit('out-of-root opaque cover is detected without removal',{**result,'screen':actual,'canvas':canvas})
 load('<article>现有消息</article><form id="chat" class="fixture composer-surface-chrome"><textarea id="prompt-textarea"></textarea><button type="button">发送</button></form>')
 page.evaluate("apply()")
 result=page.evaluate("""async()=>{
  const orig=HTMLImageElement.prototype.decode; let release;
  HTMLImageElement.prototype.decode=function(){return orig.call(this).then(()=>new Promise(r=>release=r));};
  const pending=skin(t,'apply','late','audit');
  HTMLImageElement.prototype.decode=orig;
  await new Promise(r=>{const i=setInterval(()=>{if(release){clearInterval(i);r();}},1)});
  const cleared=await skin(null,'clear','', 'audit');
  release();
  return {cleared,late:await pending,canvas:!!document.querySelector('canvas[data-mist-canvas]')};
 }""")
 assert result=={'cleared':'clean','late':'skip','canvas':False},result
 emit('async clear prevents an outdated decode from reinstalling wallpaper',result)
 load('<div style="height:100%;display:grid;place-items:center"><p>纯文本帮助页</p></div>')
 page.evaluate("apply()");result=stat()
 assert result['status']=='noinput',result
 emit('ready text-only page is not marked loading',result)
 for attrs in ('id="bar" role="toolbar"', 'id="bar" data-app-shell-main-titlebar'):
  load('<header '+attrs+' style="position:absolute;inset:0 0 auto;height:46px;z-index:1;background:#302d3e;box-shadow:0 20px 20px #221633 !important">工具栏</header><article>对话</article>')
  page.evaluate("apply({InputGlass:false})")
  result=page.locator('#bar').evaluate('e=>[getComputedStyle(e).backgroundColor,getComputedStyle(e).boxShadow,e.hasAttribute("data-mist-clear")]')
  assert result[0]=='rgba(0, 0, 0, 0)' and result[1]=='none' and result[2],(attrs,result)
  emit('generic and named toolbar shadows cleared',{'variant':attrs,'computed':result})
 load('<footer style="position:absolute;inset:auto 0 0;height:110px"><div id="decor" style="position:absolute;inset:0;background:linear-gradient(transparent,#302d3e);pointer-events:none"><span></span></div><form id="chat" class="fixture composer-surface-chrome" style="bottom:6px"><textarea id="prompt-textarea"></textarea><button type="button">发送</button></form></footer>')
 page.evaluate("apply()")
 result=page.locator('#decor').evaluate('e=>[getComputedStyle(e).backgroundImage,e.hasAttribute("data-mist-liner")]')
 assert result==['none',True],result
 emit('nested inert composer gradient cleared',{'computed':result,**stat()})
 page.evaluate("skin(null,'clear','','audit')")
 assert page.locator('#decor').evaluate('e=>getComputedStyle(e).backgroundImage').startswith('linear-gradient')
 for look in ('visibility:hidden','opacity:0','transform:translateY(120vh)'):
  load('<main></main><form id="chat" class="fixture composer-surface-chrome" style="'+look+'"><textarea id="prompt-textarea"></textarea><button type="button">Send</button></form>')
  page.evaluate("apply()");result=stat()
  assert result['status']=='noinput' and not result['picked'],(look,result)
  emit('hidden composer with real editable not styled',{'variant':look,**result})
 load('<footer style="position:absolute;inset:auto 0 0;height:110px"><div id="protected" style="position:absolute;inset:0;background:linear-gradient(transparent,#302d3e);pointer-events:none"><input type="checkbox" aria-label="Preserve control" style="pointer-events:auto"></div><form id="chat" class="fixture composer-surface-chrome" style="bottom:6px"><textarea id="prompt-textarea"></textarea><button type="button">Send</button></form></footer>')
 page.evaluate("apply()")
 assert page.locator('#protected').evaluate("e=>!e.hasAttribute('data-mist-liner')&&getComputedStyle(e).backgroundImage.startsWith('linear-gradient')")
 emit('footer branch with a real control is preserved',{'preserved':True})
 load('<header role=toolbar style="position:absolute;inset:0 0 auto;height:46px;z-index:1;box-shadow:0 20px 20px #221633 !important">工具栏</header><form id="chat" class="fixture composer-surface-chrome"><textarea id="prompt-textarea"></textarea><button type="button">发送</button></form>')
 page.evaluate("apply()")
 geom=page.evaluate("document.getElementById('audit').mistMeasure().split(',').map(Number)")
 assert len(geom)==10 and geom[:5]==[1160,750,235,0,46] and geom[7]>500 and geom[9]==0,geom
 page.evaluate("skin(null,'clear','','audit')")
 assert page.locator('header').evaluate("e=>getComputedStyle(e).boxShadow")!='none'
 emit('runtime measurement and inline restoration',{'geometry':geom})
 assert not errors,errors
 b.close()
