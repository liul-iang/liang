from pathlib import Path
from playwright.sync_api import sync_playwright
import io,json,sys
from PIL import Image
skin=Path('app/skin.js').read_text(encoding='utf-8')
start=Path('app/start.js').read_text(encoding='utf-8')
f=Path('test215.html').resolve()
html='''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark;background:#302d3e"><head><style>
*{box-sizing:border-box}body{margin:0}#root{height:100vh;display:flex;background:#302d3e}
aside{width:240px;background:#302d3e}.main-surface{position:relative;flex:1;display:grid;place-items:center;background:#302d3e}
.chat{width:640px;background:rgb(99,95,108);border-radius:18px;padding:16px}
.chat::before{content:"";position:absolute;inset:0;border-radius:18px;background:#635f6c;pointer-events:none}
.chat{position:relative} .inner{position:relative;background:#635f6c;padding:4px}
textarea,.ProseMirror{position:relative;font-size:16px;color:white;background:#635f6c;width:100%;height:48px;border:0}
button{position:relative;background:rgb(22,117,161);color:white;width:88px;height:35px}
[role=dialog]{position:fixed;left:10px;top:30px;width:330px;background:#635f6c}
.splash{position:fixed;inset:0;background:#302d3e}
</style></head><body><div id="root"><div class="splash"></div></div></body></html>'''
f.write_text(html,encoding="utf-8")
url=f.as_uri()
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1] if len(sys.argv)>1 else str(Path('chromium').resolve()),args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1165,'height':753},device_scale_factor=1.25)
 errors=[]
 page.on('pageerror',lambda e:errors.append(str(e)))
 c=page.context.new_cdp_session(page)
 page.goto(url)
 img=page.evaluate("""()=>{const c=document.createElement('canvas');c.width=1200;c.height=820;let g=c.getContext('2d');g.fillStyle='#ffbb76';g.fillRect(0,0,1200,820);return c.toDataURL('image/jpeg').split(',')[1]}""")
 t=dict(Picture=img,Zoom=100,Fit=0,Position=1,PanX=0,PanY=0,Veil=0,Mode=2,Side=45,SideGlass=False,TopGlass=True,InputGlass=True,Blur=14,Radius=24,GlassOpacity=35,Accent=1)
 def expression(s):return s.replace('app://-/index.html',url)
 src=expression('('+start+')(('+skin+'),'+json.dumps(t)+',"r1","test")')
 c.send('Page.enable')
 key=c.send('Page.addScriptToEvaluateOnNewDocument',{'source':src})['identifier']
 def shot():
  page.wait_for_timeout(80)
  return Image.open(io.BytesIO(page.screenshot())).convert('RGB')
 def loading():
  page.wait_for_timeout(160)
  assert not errors,errors
  assert page.locator('canvas[data-mist-canvas]').count()==1,page.content()[:230]
  assert page.evaluate("document.getElementById('test').mistCheck()")=='loading'
  a=shot()
  for x in [2,a.width//2,a.width-4]:
   for y in [2,a.height//2,a.height-4]:
    assert a.getpixel((x,y))[0]>236,(x,y,a.getpixel((x,y)))
 def insert(content):
  page.evaluate("""txt=>{let root=document.getElementById('root');const n=document.createElement('div');n.id='root';n.innerHTML='<aside class="app-shell-left-panel"></aside><section class=main-surface>'+txt+'</section>';root?root.replaceWith(n):document.body.append(n)}""",content)
  page.wait_for_timeout(100)
 def testinput():
  assert not errors,errors
  assert page.locator('[data-mist-input]').count()==1,page.locator('.main-surface').inner_html()[:450]
  assert page.evaluate("document.getElementById('test').mistCheck()")=='ok'
  props=page.locator('[data-mist-input]').evaluate('''el=>{let s=getComputedStyle(el);return [s.backgroundColor,s.backdropFilter,s.borderRadius]}''')
  assert '0.35' in props[0] and '14px' in props[1] and props[2]=='24px',props
  assert page.locator('.main-surface button').evaluate('el=>getComputedStyle(el).backgroundColor')=='rgb(22, 117, 161)'
  page.locator('.main-surface button').click(timeout=1600)
  a=shot()
  color=a.getpixel((int(485*1.25),int(354*1.25)))
  assert 145<color[0]<200,color
 def reload():
  page.reload();loading()
 reload()
 print('PASS full document reload with startup wallpaper')
 for i,field in enumerate(['<textarea id="prompt-textarea"></textarea>', '<div class=ProseMirror contenteditable="true"></div>', '<div role=textbox contenteditable="plaintext-only"></div>']):
  insert('<form class="chat"><div class="inner"><div style="background:#635f6c!important">'+field+'</div><button type=button>发送</button></div></form>')
  testinput()
  page.locator('textarea,[contenteditable]').first.fill('abc')
  page.wait_for_timeout(100)
  assert page.locator('[data-mist-input]').count()==1
  page.evaluate("document.getElementById('root').remove()")
  loading()
  print('PASS field variant',i,'then root removed')
 insert('<div class="composer-surface-chrome chat"><div class=inner><textarea></textarea><button type=button>Send</button></div></div><div role=dialog><textarea></textarea></div>')
 testinput()
 assert not page.locator('[role=dialog] textarea').evaluate('el=>el.hasAttribute("data-mist-input")||el.hasAttribute("data-mist-liner")')
 page.evaluate('''()=>document.querySelector('.main-surface').innerHTML='<div class="splash"><div role="progressbar"></div></div>' ''')
 loading()
 print('PASS nested chrome, preserved dialog and SPA loading state')
 insert('<form class=chat><textarea></textarea><button type=button>Send</button></form>')
 testinput()
 page.evaluate('''()=>document.getElementById('root').insertAdjacentHTML('beforeend','<div class="splash" style="z-index:9999;background:#302d3e!important"></div>')''')
 loading()
 page.evaluate("document.querySelector('.splash').remove()")
 testinput()
 print('PASS restart overlay over existing editor')
 insert('<header data-app-shell-main-titlebar style="box-shadow:0 14px 16px black">Title</header><footer style="width:100%;background:#222"><div style="pointer-events:none;position:absolute;inset:0;background:linear-gradient(black,transparent)"></div><form class=chat><textarea></textarea><button type=button>Send</button></form></footer>')
 assert page.locator('footer').evaluate("e=>getComputedStyle(e).backgroundColor")=='rgba(0, 0, 0, 0)'
 assert page.locator('footer > div').evaluate("e=>getComputedStyle(e).backgroundImage")=='none'
 assert page.locator('header').evaluate("e=>getComputedStyle(e).boxShadow")=='none'
 print('PASS native header shadow and full-width composer gradient cleanup')
 # Exercise a monitor move without re-applying the theme or resizing the CSS viewport.
 for scale in [2,1,1.5,1.25]:
  c.send('Emulation.setDeviceMetricsOverride',{'width':1165,'height':753,'deviceScaleFactor':scale,'mobile':False})
  page.evaluate("document.getElementById('test').mistCheck()")
  page.wait_for_function("() => document.querySelector('canvas[data-mist-canvas]').width === Math.ceil(innerWidth * devicePixelRatio)",timeout=3000)
 print('PASS monitor changes at fixed viewport, canvas tracks 4 pixel ratios')
 for i in range(8):
  page.evaluate("document.getElementById('root').innerHTML='<div class=splash></div>'")
  loading()
  insert('<form class=chat><textarea></textarea><button type=button>Send</button></form>')
  testinput()
 print('PASS 8 reset cycles, typing and control hit tests')
 page.evaluate('''()=>{window.c=document.querySelector('canvas[data-mist-canvas]');window.oldInput=document.querySelector('textarea');window.oldInput.focus();window.oldInput.value='draft';}''')
 for i in range(6):
  assert page.evaluate("document.getElementById('test').mistCheck()")=='ok'
  page.wait_for_timeout(1100)
 assert page.evaluate("window.c===document.querySelector('canvas[data-mist-canvas]') && window.oldInput===document.activeElement && window.oldInput.value==='draft'")
 print('PASS stable focus and draft across status checks')

 reload()
 c.send('Page.removeScriptToEvaluateOnNewDocument',{'identifier':key})
 page.reload()
 assert not page.locator('canvas[data-mist-canvas]').count()
 print('PASS detach reload')
 page.evaluate("window.mistRejections=[]; window.addEventListener('unhandledrejection',e=>mistRejections.push(String(e.reason)));")
 broken=expression('('+start+')(('+skin+'),'+json.dumps(dict(t,Picture='invalid'))+',"r1","test")')
 page.evaluate(broken)
 page.wait_for_function("() => !document.querySelector('[data-mist-startup]')")
 page.evaluate('() => new Promise(resolve=>setTimeout(resolve,50))')
 assert page.evaluate('mistRejections')==[] and not errors,(page.evaluate('mistRejections'),errors)
 print('PASS startup cleanup after invalid wallpaper')
 b.close()
