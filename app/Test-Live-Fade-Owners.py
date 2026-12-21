"""Regression from the two actual Dot paint owners found in the live inspection."""
import io,sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
old='--baseline-check' in sys.argv or '--baseline-2168' in sys.argv
html='''<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:240px;flex:none}.main-surface{flex:1;position:relative;height:100%;min-width:0}
#native-title{position:absolute;left:0;top:36px;width:100%;height:46px;color:white}
#native-top{position:absolute;inset:82px 0 auto;height:144px;pointer-events:none;background:linear-gradient(#302d3e,transparent);z-index:20}
.messaging-root{height:100%;padding-top:170px;}
.conversation-footer{position:absolute;inset:auto 0 16px;}
.composer-ebIxkP{position:relative;min-height:98px;display:flex;align-items:end}
.transcriptBackdrop-I_4iC6{position:absolute;inset:auto 0 0;height:81px;pointer-events:none;}
.background-uNUrfY{position:absolute;inset:0;background-image:linear-gradient(transparent,#302d3e 45%);pointer-events:none;}
[data-composer-surface-variant]{margin:auto auto 0;position:relative;width:min(736px,80%);height:44px}
.ComposerSurface-kBJVbE{position:absolute;inset:0;pointer-events:none;border-radius:12px;background:#52465d;}
[data-composer-body]{position:relative;height:44px;z-index:10;display:flex;gap:8px;align-items:center;}
.ProseMirror{flex:1;height:17px;color:white}
#other{position:absolute;inset:auto auto 260px 12px;background:#572041;width:190px;height:50px;z-index:30;}
</style><body><div id=root><aside class=app-shell-left-panel></aside>
<main class="main-surface thread-pane">
<div id=native-title>凉</div><div id=native-top aria-hidden=true class="bg-[image:var(--app-shell-content-fade)]"></div>
<div class="messaging-root messaging-embedded"><article data-message-id=a>还有历史消息</article></div>
<div class=conversation-footer FRAME_STATE><div class=reply-chain-host id=reply-wrapper><div id=outer data-codex-composer-root data-dot-composer class="relative composer-ebIxkP">
<div class=transcriptBackdrop-I_4iC6><div id=native-bottom class=background-uNUrfY aria-hidden=true></div></div>
<div data-composer-surface-variant=default><div class=ComposerSurface-kBJVbE id=real-paint></div>
<div data-composer-body id=actual-body><button id=plus>+</button><div class=ProseMirror contenteditable=true role=textbox tabindex=0></div><button id=send>发送</button></div>
</div></div></div></div><div role=alertdialog data-approval id=other><button>确认</button></div></main></div></body></html>'''
setup='''src=>{
 const c=document.createElement('canvas');c.width=1165;c.height=785;const g=c.getContext('2d');g.fillStyle='#e8aa62';g.fillRect(0,0,c.width,c.height);
 const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,
   Accent:0,Radius:18,Blur:13,GlassOpacity:17,InputGlass:true,TopGlass:false,GlobalSurfaces:true};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...theme,...opts},'apply','live-test','test');
 window.clear=()=>skin(theme,'clear','','test');
 window.s=(q,p)=>getComputedStyle(document.querySelector(q),p);
}'''
def colors(page):
    return page.evaluate("""()=>[s('#native-top').backgroundImage,s('#native-bottom').backgroundImage,
        s('#outer').backdropFilter,s('#real-paint').backdropFilter,s('#other').backgroundColor]""")
def setup_page(page,frame=''):
    page.goto('about:blank');page.set_content(html.replace('FRAME_STATE',frame));page.evaluate(setup,source)
def sample(page):
    im=Image.open(io.BytesIO(page.screenshot())).convert('RGB')
    w,h=im.size;d=page.evaluate('devicePixelRatio')
    return [[im.getpixel((int(x*d),int(y*d))) for y in (64,84,108,138,164,550,690,711,730,773)] for x in (260,1138)]
def uniform(p):
    for row in sample(p):
        assert row[0][0]>210 and max(abs(a-b) for v in row for a,b in zip(v,row[0]))<5,row
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for scale in (1,1.25,1.5,2):
      ctx=browser.new_context(viewport={'width':1165,'height':785},device_scale_factor=scale);pg=ctx.new_page()
      if old:
        setup_page(pg);pg.evaluate('apply({})')
        before=colors(pg)
        assert before[0].startswith('linear-gradient') and before[1].startswith('linear-gradient'),before
        assert pg.evaluate("!document.documentElement.hasAttribute('data-mist-dot-edge-active')")
        print('CONFIRMED old selector misses both live-derived gradients under ordinary unopened reply-chain-host')
        break
      for attributes in ('','aria-hidden=true'):
        for opts in ({},{'InputGlass':False},{'GlobalSurfaces':False}):
          setup_page(pg,attributes)
          native=colors(pg)
          bounds=[pg.locator(x).bounding_box() for x in ('#send','#plus','#actual-body','#outer')]
          pg.evaluate('opts=>apply(opts)',opts)
          got=colors(pg)
          assert got[:3]==['none','none','none'],got
          if opts.get('InputGlass',True):assert 'blur(13px)' in got[3],got
          assert got[4]==native[4]
          assert bounds==[pg.locator(x).bounding_box() for x in ('#send','#plus','#actual-body','#outer')]
          uniform(pg)
          # The incorrect legacy marking on the full-width wrapper must not regain blur.
          pg.locator('#outer').evaluate("e=>e.setAttribute('data-mist-input','')")
          assert colors(pg)[2]=='none'
          pg.locator('#outer').evaluate("e=>e.removeAttribute('data-mist-input')")
          assert pg.evaluate('clear()')=='clean'
          assert colors(pg)==native
      ctx.close()
    else:
      pg=browser.new_page(viewport={'width':1165,'height':785});setup_page(pg)
      prior=colors(pg)
      pg.evaluate('apply({})')
      assert colors(pg)[:3]==['none','none','none']
      pg.locator('#reply-wrapper').evaluate("e=>e.classList.add('reply-chain-host-open')")
      pg.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(r))))")
      assert colors(pg)[0:2]==prior[0:2]
      pg.locator('#reply-wrapper').evaluate("e=>e.classList.remove('reply-chain-host-open')")
      pg.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(r))))")
      assert colors(pg)[:3]==['none','none','none']
      assert pg.evaluate('clear()')=='clean'
      assert colors(pg)==prior
      print('PASS same composer in closed -> actual open reply -> closed host, protections and undo')
      pg=browser.new_page(viewport={'width':1165,'height':785});setup_page(pg)
      for sel in ('#native-top','#native-bottom'):
        pg.locator(sel).evaluate("e=>e.style.setProperty('background-image','linear-gradient(transparent,rgb(48, 45, 62))','important')")
      before=colors(pg)
      pg.evaluate('apply({})')
      assert colors(pg)[:3]==['none','none','none']
      assert pg.evaluate('clear()')=='clean'
      assert colors(pg)==before
      assert all(pg.locator(sel).evaluate("e=>e.style.getPropertyPriority('background-image')")=='important' for sel in ('#native-top','#native-bottom'))
      setup_page(pg)
      pg.locator('#native-bottom').evaluate("e=>document.querySelector('.conversation-footer').appendChild(e.parentElement)")
      pg.evaluate('apply({})')
      assert colors(pg)[:3]==['none','none','none']
      uniform(pg)
      assert pg.evaluate('clear()')=='clean'
      assert colors(pg)[1].startswith('linear-gradient')
      setup_page(pg)
      pg.locator('#native-bottom').evaluate("""e=>{
        const p=e.parentElement;document.body.append(p);
        p.setAttribute('inert','');p.style.cssText='position:fixed;left:240px;right:0;bottom:16px;height:81px;pointer-events:none;';}""")
      pg.evaluate('apply({})')
      assert colors(pg)[:3]==['none','none','none']
      uniform(pg)
      assert pg.evaluate('clear()')=='clean'
      assert colors(pg)[1].startswith('linear-gradient')
      print('PASS native inert portal outside root paints only in active known Dot lane, undo restores')
      print('PASS matching pane edges: bottom painter reparented outside composer, undo restores paint')
      print('PASS restores exact inline-priority native paint on cancel')
      print('PASS 24 live-layout checks: both flanks across both edges, no outer blur, centered paint, redraw/undo, controls intact')
    browser.close()
