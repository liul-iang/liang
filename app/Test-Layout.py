"""Local Chromium shell simulation. Run with Python Playwright and a Chromium path."""
import sys,io
from PIL import Image
from pathlib import Path
from playwright.sync_api import sync_playwright
source=Path(__file__).with_name('skin.js').read_text(encoding='utf-8')
html="""<!DOCTYPE html><html data-codex-window-type="electron"><meta charset="utf-8"><style>
:root{color-scheme:dark;font:16px 'Noto Sans CJK SC',sans-serif;color:white}
*{box-sizing:border-box}body{margin:0}#root{height:100vh;display:grid;grid-template-columns:260px 1fr;padding-top:36px;background:white}
[data-app-shell-titlebar]{position:fixed;top:0;left:0;width:100%;height:36px;background:white;z-index:3;padding:7px 16px;font-size:14px}
span{float:right}aside{position:relative;z-index:2;padding:14px}aside div{padding:9px 12px;margin-bottom:4px;border-radius:10px}aside div:first-child{font-size:20px;font-weight:bold;padding-top:0}
.active{background:#ffffff21}.muted{opacity:.65;font-size:14px;margin-top:24px}
.main-surface{position:relative;background:#222}main{height:100%;background:#222;display:grid;place-items:center}
[data-app-shell-main-titlebar]{background:rgb(12,17,32);height:46px;position:absolute;inset:0 0 auto;text-align:right;padding:10px 18px;font-weight:bold;z-index:1}
.pair{position:absolute;display:flex;top:4px;z-index:3;left:50%;transform:translateX(-50%);padding:3px;border-radius:30px;background:#ffffff40}
button{border:none;background:none;border-radius:20px;width:101px;height:33px;color:white;font:inherit}button:first-child{background:#ffffff30}
.center{text-align:center;width:min(670px,86%);transform:translateY(-21px)}h2{font-size:30px;font-weight:500}
.composer-surface-chrome{padding:19px;text-align:left;height:68px;border:1px solid #ffffff44}
.rail{position:absolute;right:0;top:60px;bottom:12px;width:6px;background:#ffffff30;border-radius:4px;padding:0}
.grip{position:absolute;right:-4px;top:0;height:100%;width:8px;cursor:col-resize;padding:0}
[data-app-shell-main-titlebar]{text-align:left}
.right{position:absolute;right:0;top:0;height:46px;width:385px;background:#18191b}
.dark{background:#18191b;text-align:right;padding:11px 16px;height:100%}
.dark::before{content:"";position:absolute;inset:0;background:#18191b;z-index:-1}
.nested{position:absolute;inset:46px 0 0;background:#302e40}
.sheet{height:100%;background:#302e40;display:grid;place-items:center}
.sheet::before{content:"";position:absolute;inset:0;background:#302e40}
</style><body><div id="root"><aside class="app-shell-left-panel"><div>ChatGPT ﹀</div><div class="active">＋　新聊天</div><div>◎　搜索</div><div>◇　资料空间</div><div>⊞　插件</div><div class="muted">最近</div><div>旅行灵感</div><div>周末计划</div><div>读书笔记</div><div class="rail"></div><div class="grip"></div></aside><section class="main-surface"><main>
<div data-app-shell-titlebar><div id="strip" style="position:absolute;top:14px;left:19%;width:81%;height:22px;background:white"></div><span>─　　 □　　 ×</span>◫　　‹　　›　　 文件　 编辑　 视图　 帮助</div>
<div data-app-shell-main-titlebar>修复云电脑布局　﹀<div class="right"><div class="dark">◉　☷　···　◫</div></div></div><div class="pair"><button>聊天</button><button>工作</button></div>
<div class="center"><h2>今天有什么安排？</h2><div class="composer-surface-chrome"><span>高　　◎　　↑</span><textarea id="prompt-textarea" aria-label="询问任何问题" style="height:24px;width:60%;border:0;background:transparent;color:inherit"></textarea></div></div></main></section></div></body></html>"""
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1165,'height':753})
 errors=[];page.on("pageerror",lambda err: errors.append(err))
 page.set_content(html)
 page.evaluate("""()=>{
 const grip=document.querySelector('.grip');
 grip.onpointerdown=e=>grip.setPointerCapture(e.pointerId);
 grip.onpointermove=e=>{if(grip.hasPointerCapture(e.pointerId))document.querySelector('#root').style.gridTemplateColumns=e.clientX+'px 1fr'};
 }""")
 page.evaluate("""src=>{
 window.skin=new Function('location','return ('+src+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=1182;c.height=847;
 const ctx=c.getContext('2d'),g=ctx.createLinearGradient(0,0,0,847);
 ['#384e86','#8d91c6','#ffbf9f','#435689'].forEach((color,i)=>g.addColorStop(i/3,color));ctx.fillStyle=g;ctx.fillRect(0,0,1182,847);
 ctx.fillStyle='#ffe7bc';ctx.beginPath();ctx.arc(910,290,75,0,7);ctx.fill();
 for(let k=0;k<5;k++){ctx.beginPath();ctx.moveTo(0,847);for(let x=0;x<=1182;x++){
 const y=440+k*81+Math.sin(x/153+k*3)*82+Math.sin(x/44+k)*22+Math.sin(x/13)*4;
 ctx.lineTo(x,y)}ctx.lineTo(1182,847);ctx.fillStyle=['#977fa7','#666599','#444879','#282f52','#1b213d'][k];ctx.fill()}
 window.theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:0,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:22,Side:24,SideGlass:true,SideBlurRadius:18,SideGlassOpacity:20,TopGlass:true,InputGlass:true,Radius:22,Accent:1,Blur:18,GlassOpacity:43,Divider:true,CenterModes:true};
 window.apply=(w)=>skin({...theme,SideWidth:w},'apply','layout','test');
 }""",source)
 def geom():
  return page.evaluate("""()=>['aside','.active','.rail','.grip','main','.pair','.pair button','.pair button:last-child','.center','.composer-surface-chrome','[data-app-shell-main-titlebar]'].map(s=>{let r=(document.querySelector(s)||document.body).getBoundingClientRect();return [r.x,r.y,r.width,r.height]})""")
 def drag(w):
  x=geom()[0][2]
  page.mouse.move(x,350);page.mouse.down();page.mouse.move(w,350,steps=5);page.mouse.up()
  page.wait_for_timeout(65)
  assert geom()[0][2]==w

 def shot():
  page.wait_for_timeout(90)
  return Image.open(io.BytesIO(page.screenshot())).convert('RGB')
 def verify():
  assert not errors,errors
  assert page.locator('canvas[data-mist-canvas]').count()==1
  assert page.locator('.pair').count()==1
  assert geom()[5][0]+geom()[5][2]/2==(geom()[0][2]+page.viewport_size['width'])/2
  a=shot()
  for x in [int(geom()[0][2])+18,a.width-9,a.width-105]:
   for y in [39,79,87,a.height-10]:
    rgb=a.getpixel((x,y))
    assert rgb not in [(24,25,27),(48,46,64),(34,34,34),(12,17,32),(255,255,255)],(rgb,x,y)
  return a
 widths=[260,400,210,330,260]
 native=[]
 for w in widths:drag(w);native.append(geom())
 assert page.evaluate('apply(0)')=='ok'
 for i,w in enumerate(widths):
  drag(w);a=verify();assert geom()==native[i]
 print('PASS 11 native control rectangles across 5 splitter positions')
 a.save('home.png')
 page.evaluate('''()=>{document.querySelector('.center').remove();document.querySelector('main').insertAdjacentHTML('beforeend','<div class="nested"><div class="sheet"><div style="position:relative"><button style="background:#127aaa">会话</button></div></div></div>')}''')
 bshot=verify();bshot.save('nested.png')
 assert bshot.getpixel((1111,444))==a.getpixel((1111,444))
 assert bshot.getpixel((1111,732))==a.getpixel((1111,732))
 assert page.locator('.sheet button').evaluate('e=>getComputedStyle(e).backgroundColor')=='rgb(18, 122, 170)'
 assert page.evaluate('''()=>{document.querySelector('.right').remove();return true}''')
 c=verify()
 assert bshot.crop((800,37,930,81)).tobytes()==c.crop((800,37,930,81)).tobytes()
 print('PASS toolbar right group identical pixels; opaque conversation shell and pseudo-layer')
 page.evaluate('''()=>{document.querySelector('#root').append(document.querySelector('[data-app-shell-titlebar]'));let prev=document.querySelector('.main-surface');let n=prev.cloneNode(true);prev.replaceWith(n);prev=n;n.style.transform='translateZ(0)';n.querySelector('main').insertAdjacentHTML('beforeend','<section class="main-surface" style="position:absolute;left:0;top:0;width:780px;height:432px;pointer-events:none"></section>')}''')
 verify()
 for w,h in [(960,680),(720,600),(1640,810),(1950,1100)]:
  page.set_viewport_size({'width':w,'height':h});verify()
 # At the same final dimensions, a resize and a fresh apply must render identically.
 # Cover main/independent sidebar crops, each fit mode, and nonzero pan/zoom.
 def wallpaper():
  page.wait_for_timeout(100)
  return page.locator('canvas[data-mist-canvas]').evaluate("el=>el.toDataURL()")
 for fit in range(3):
  page.set_viewport_size({'width':965,'height':686})
  drag(240)
  custom="""fit=>skin({...theme,Mode:1,Panel:theme.Picture,Fit:fit,Zoom:133,
      PanX:.13,PanY:.07,SideZoom:154,SidePanY:-.16},'apply','crop'+fit,'test')"""
  assert page.evaluate(custom,fit)=='noinput'
  page.set_viewport_size({'width':1434,'height':885})
  drag(345)
  resized=wallpaper()
  assert page.evaluate(custom,fit)=='noinput'
  fresh=wallpaper()
  assert resized==fresh,('same final dimensions, different wallpaper pixels',fit)
 print('PASS live resize vs fresh apply: byte-identical wallpaper in all 3 fit modes')
 for fit in range(3):
  assert page.evaluate('fit=>skin({...theme,Fit:fit,Zoom:10,PanX:100,PanY:-100,SideZoom:10,SidePanX:-100,SidePanY:100},"apply","edge","test")',fit)=='noinput'
  verify()
 assert page.evaluate("skin(null,'clear','','test')")=='clean'
 assert page.locator('[data-mist-clear],[data-mist-menu],[data-mist-canvas]').count()==0
 print('PASS remount, resize, multiple surfaces, extreme pan, all fit modes, restore')
 b.close()
