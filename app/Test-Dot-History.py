"""A Dot transcript larger than the old bounded scan; in-memory synthetic only."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import sys
source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
rows=''.join('<article class="message-row self" data-message-id="%s"><div class="message-bubble-surface"><div class="message-bubble" id="m%s">%s</div></div></article>'%(i,i,'' if i==241 else 'Text') for i in range(242))
html='''<!doctype html><html data-codex-window-type="electron"><style>
html,body{margin:0;height:100%;color-scheme:dark}
#root,.main-surface,.messaging-root,.thread-pane{height:100%}
.message-list{height:100%;overflow:auto}
article{height:32px;margin:4px 20px}
.message-bubble{width:14em;min-height:22px;background:rgb(71,41,91)}
</style><div id="root"><main class=main-surface><div class=messaging-root><div class=thread-pane><div class=message-list>'''+rows+'</div></div></div></main></div></html>'
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1050,'height':720})
 page.set_content(html)
 page.evaluate("""source=>{
  const f=new Function('location','return ('+source+')')({href:'app://-/index.html'});
  const c=document.createElement('canvas');c.width=80;c.height=80;c.getContext('2d').fillRect(0,0,80,80);
  const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Fit:0,Position:1,Zoom:100,Veil:15,Side:70,Accent:1,
   TintBubble:true,Reading:25,Radius:20,GlobalSurfaces:false,InputGlass:false};
  window.apply=()=>f(t,'apply','history','test');window.clear=()=>f(null,'clear','','test');
 }""",source)
 assert page.evaluate('apply()')=='ok'
 assert page.locator('[data-mist-dot-bubble=outgoing]').count()==242
 assert page.locator('#m0').get_attribute('data-mist-dot-bubble')=='outgoing'
 assert page.locator('#m241').get_attribute('data-mist-dot-bubble')=='outgoing'
 page.locator('#m241').evaluate("e=>e.append('First streamed text')")
 page.locator('[data-message-id="0"]').evaluate("e=>e.classList.remove('self')")
 page.wait_for_function("document.querySelector('#m0').getAttribute('data-mist-dot-bubble')==='incoming'")
 page.locator('#m1').evaluate("e=>e.insertAdjacentHTML('beforeend','<span data-attachment>File card</span>')")
 page.wait_for_function("!document.querySelector('#m1').hasAttribute('data-mist-dot-bubble')")
 page.locator('#m1 [data-attachment]').evaluate("e=>e.remove()")
 page.wait_for_function("document.querySelector('#m1').getAttribute('data-mist-dot-bubble')==='outgoing'")
 assert page.evaluate('clear()')=='clean'
 assert page.locator('[data-mist-dot-bubble]').count()==0
 print('PASS all 242 Dot rows, lazy first text, role changes, rich card insertion/removal and rollback')
 b.close()
