"""Live-derived Windows Dot outer card vs its transparent resource, offline."""
import io
from pathlib import Path
import sys
from PIL import Image
from playwright.sync_api import sync_playwright

here=Path(__file__).resolve().parent
source=Path(sys.argv[2] if len(sys.argv)>2 else here/'skin.js').read_text()
old='--baseline-2170' in sys.argv
markup="""<!doctype html><html data-codex-window-type=electron><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:CanvasText}
.app-shell-left-panel{width:200px;flex:none}.main-surface{flex:1;min-width:0;}
.messaging-root{padding:24px;min-height:70vh}.message-row{display:block}
.group-file{padding:0 10px}.fileplate{width:256px;height:56px;margin:8px 0;padding:8px;border-radius:18px;background:oklab(0.945784 0.0115904 -0.00475669 / .08);}
.resource{display:flex;align-items:center;justify-content:space-between;width:200px;height:40px;background:none;}
#unrelated{width:256px;height:56px;margin:8px 0;background:#64777b}
</style><body><div id=root><aside class=app-shell-left-panel></aside><main class="main-surface thread-pane">
<div class="messaging-root messaging-embedded"><div class="LIST_CLASS">
  <article class=message-row data-message-id=test><div><div><div><div><div><div>
    <div class=group-file id=stack>
      <div id=card class=fileplate data-dot-file-card><div>
        <div id=resource class="resource group/resource-card">
          <button id=open>Candidate.exe</button><button id=download>Download</button>
        </div>
      </div></div>
      <div id=next class=fileplate data-dot-file-card><div>
        <div class="resource group/resource-card"><button>Second file</button></div>
      </div></div>
      <div id=unrelated class="group/resource-card"><button>Not a Dot file</button></div>
      <section data-file-preview><div id=preview class=fileplate data-dot-file-card><div>
        <div class="resource group/resource-card"><button>File viewer</button></div>
      </div></div></section>
    </div>
  </div></div></div></div></div></div></article>
</div></div>
</main></div></body></html>"""
setup="""src=>{
 const c=document.createElement('canvas');c.width=120;c.height=80;
 const g=c.getContext('2d');g.fillStyle='#be805c';g.fillRect(0,0,120,80);
 const cfg={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,
   Accent:0,Radius:18,Blur:13,GlassOpacity:17,InputGlass:false,TopGlass:false,GlobalSurfaces:true,Reading:79};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...cfg,...opts},'apply','file-card-2171','test');
 window.clear=()=>skin(cfg,'clear','','test');
 window.color=(q)=>getComputedStyle(document.querySelector(q)).backgroundColor;
 window.events=[];for(const id of ['open','download'])document.getElementById(id).onclick=()=>events.push(id);
}"""
targets=['#card','#next','#resource','#preview','#unrelated','#open','#download']
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for tone,dpr in [('dark',1),('light',1.25),('dark',1.5)]:
      for lane in ('message-list','virtualized-list','dot-pane-sibling'):
        ctx=b.new_context(viewport={'width':1080,'height':760},device_scale_factor=dpr,color_scheme=tone)
        page=ctx.new_page()
        h=markup.replace('LIST_CLASS',lane)
        if lane=='dot-pane-sibling':
            h=h.replace('<div class="messaging-root messaging-embedded">','<div class="messaging-root messaging-embedded" style="min-height:0;height:12px;padding:0"></div><div class=portal>')
        page.set_content(h)
        page.evaluate('v=>document.documentElement.style.colorScheme=v',tone)
        page.evaluate(setup,source)
        colors=lambda:page.evaluate('qs=>qs.map(color)',targets)
        rects=lambda:[page.locator(q).bounding_box() for q in targets]
        def sample():
            r=page.locator('#card').bounding_box()
            im=Image.open(io.BytesIO(page.screenshot())).convert('RGB')
            return im.getpixel((round((r['x']+235)*dpr),round((r['y']+28)*dpr)))
        before=colors();sizes=rects()
        page.evaluate('apply({})')
        if old:
            assert colors()==before,(lane,tone,colors(),before)
            assert ' / 0.08)' in before[0],before
            print(f'CONFIRMED 2.1.7.0 live-shaped outer card remains at native 8% ({lane}, {tone}, {dpr})')
            ctx.close()
            continue
        after=colors()
        assert all('/ 0.79)' in c for c in after[:2]),after
        assert after[2:]==before[2:] and sizes==rects(),(after,before)
        pixel=sample()
        assert (max(pixel)<82 if tone=='dark' else min(pixel)>205),(tone,pixel)
        for q in ('#open','#download'):page.locator(q).click()
        assert page.evaluate('events')==['open','download']
        # Changing a mounted card's structure or replacing it after scroll
        # must not cause widget paint to become stale.
        page.locator('#next').evaluate('e=>e.replaceWith(e.cloneNode(true))')
        assert colors()==after
        page.evaluate('apply({GlobalSurfaces:false})')
        assert colors()==after
        page.evaluate('apply({ReplyFileCards:false})')
        assert colors()==before
        assert page.evaluate('clear()')=='clean' and colors()==before
        print(f'PASS measured outer-card pixels, untouched child/preview, controls and undo ({lane}, {tone}, {dpr}, RGB={pixel})')
        ctx.close()
    b.close()
