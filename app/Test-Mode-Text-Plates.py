"""Compare legacy layout to ordinary chat plus Work while a sidebar menu is open."""
from pathlib import Path
import sys
from playwright.sync_api import sync_playwright

fixture="""<!doctype html><html data-codex-window-type=electron><meta charset=utf-8>
<style>
body{height:100vh;margin:0}#root{display:flex;height:100%}
aside.app-shell-left-panel{width:190px}main{width:calc(100% - 190px)}
.plate{min-height:28px;margin:5px;background:rgb(111,86,133)}
[data-neutral-popover]{background:#333;position:fixed;top:8px;left:40px;width:150px;height:78px}
</style>
<div id=root><aside class=app-shell-left-panel><button id=recent>Recent chat</button></aside>
<main class=main-surface data-app-shell-main-pane>
<div class=conversation-viewport id=reader>
<article data-turn=assistant data-testid=conversation-turn-1><div data-message-author-role=assistant data-message-id=a>
  <div class="plate markdown" id=ordinary-reply><p>Response with <a href="#">link</a></p><pre id=nested-code>code</pre></div>
  <button id=reply-action>Copy</button>
</div></article>
<article data-turn=user data-testid=conversation-turn-2><div data-message-author-role=user data-message-id=b>
  <div class="plate user-message-bubble" id=ordinary-own><div class=whitespace-pre-wrap id=nested-own>Prompt</div></div>
</div></article>
<article data-turn=assistant id=virtual aria-hidden=true><div data-message-author-role=assistant><div class="plate markdown" id=hidden>Virtualized row</div></div></article>
<article data-turn=assistant hidden><div data-message-author-role=assistant><div class="plate markdown" id=display-none>Hidden row</div></div></article>
<article data-turn=assistant data-file-preview><div data-message-author-role=assistant><div class="plate markdown" id=preview>File contents</div></div></article>
</div>
<div class=thread-scroll-container><div data-message-id=w><div data-message-author-role=assistant>
  <div class=plate data-message-content id=work-reply>Work answer</div>
</div></div></div>
<div class=messaging-root><div class=message-list><div data-virtual-row-host><div data-message-id=d class=message-row>
 <div class=message-bubble-surface><div class="message-bubble plate" id=dot-text>Dot text</div></div>
 <div class=plate data-dot-file-card id=dot-file><div><div class="group/resource-card">File</div></div></div>
</div></div></div></div>
<div role=dialog aria-modal=true data-security-prompt><article data-turn=assistant><div data-message-author-role=assistant><div class="plate markdown" id=credential>Native text</div></div></article></div>
<div data-testid=settings-dialog><section><h2 class=plate id=settings-title>Appearance</h2><p class=plate id=settings-desc>Settings help</p></section>
 <fieldset><legend>Security</legend><div class=plate data-settings-search-entry role=group aria-label=Choice id=secure-choice>Protected choice</div></fieldset></div>
</main></div>"""
setup="""src=>{
 const c=document.createElement('canvas');c.width=c.height=40;c.getContext('2d').fillRect(0,0,40,40);
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,Veil:0,Side:100,
  Accent:1,Radius:12,Blur:8,GlassOpacity:30,Reading:65,TintBubble:true,OutgoingStrength:100,GlobalSurfaces:true};
 window.apply=(o={})=>skin({...t,...o},'apply','mode','test');
 window.clear=()=>skin(t,'clear','','test');
 window.colors=q=>q.map(id=>getComputedStyle(document.getElementById(id)).backgroundColor);
 window.frames=async()=>{for(let i=0;i<6;i++)await new Promise(r=>requestAnimationFrame(r));};
 window.onPick=false;
 const recent=document.getElementById('recent');
 recent.addEventListener('contextmenu',e=>{
  e.preventDefault();
  document.querySelector('main').setAttribute('inert','');
  document.querySelector('#reader').setAttribute('aria-hidden','true');
  const wrap=document.createElement('div');wrap.setAttribute('data-neutral-popover','');
  wrap.innerHTML='<button id="leave">Dismiss</button>';document.body.append(wrap);
  wrap.firstChild.addEventListener('click',()=>{
   onPick=true;wrap.remove();document.querySelector('main').removeAttribute('inert');
   document.getElementById('reader').removeAttribute('aria-hidden');recent.focus();
  });wrap.firstChild.focus();
 });
}"""
base=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text()
negative=len(sys.argv)>2
positive=['ordinary-reply','ordinary-own','work-reply','dot-text','dot-file','settings-title','settings-desc']
untouched=['nested-code','nested-own','reply-action','hidden','display-none','preview','credential','secure-choice']
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
 for dpr,mode in ((1,'dark'),(1.25,'light')):
  ctx=b.new_context(viewport={'width':1200,'height':850},device_scale_factor=dpr,color_scheme=mode)
  pg=ctx.new_page();pg.set_content(fixture);pg.evaluate(setup,base)
  def read(keys=positive):return pg.evaluate('colors',keys)
  native=read(); protected=read(untouched)
  pg.evaluate('apply()')
  paint=read()
  if negative:
   assert paint[:4]==native[:4],(paint,native)
   assert paint[4]!=native[4]
   pg.locator('#recent').click(button='right');pg.evaluate('frames()')
   assert read()[4]==native[4]
   print('CONFIRMED 2175 misses ordinary Chat/Work text and drops Dot file with unclassified menu')
   ctx.close();continue
  assert all(x!=y for x,y in zip(paint,native)),(paint,native)
  assert len({paint[i] for i in (0,2,3,4,5,6)})==1 and paint[1]!=paint[0],paint
  assert read(untouched)==protected
  wall=pg.evaluate("document.querySelector('canvas').toDataURL()")
  pg.locator('#recent').click(button='right');pg.evaluate('frames()')
  assert read()[:5]==paint[:5] and read(untouched)==protected,(read(),paint)
  assert pg.evaluate("document.querySelector('main').inert && document.getElementById('reader').getAttribute('aria-hidden')==='true'")
  assert pg.evaluate("document.querySelector('canvas').toDataURL()")==wall
  pg.locator('#leave').click();pg.evaluate('frames()')
  assert read()==paint and pg.evaluate("onPick&&document.activeElement.id==='recent'")
  # Simulate a fresh turn mounted after new-chat creation and later streamed text.
  pg.evaluate("""()=>{const n=document.querySelector('[data-turn=assistant]').cloneNode(true);
    n.querySelector('.markdown').id='next-turn';document.getElementById('reader').append(n);
    n.querySelector('p').textContent='Fresh answer';}""")
  assert read(['next-turn'])==[paint[0]]
  # Isolate a regular-only chat; no Dot or Work marker can keep its paint alive.
  pg.evaluate('''()=>{
    document.querySelectorAll('.messaging-root,.thread-scroll-container').forEach(n=>n.remove());
  }''')
  pg.locator('#recent').click(button='right');pg.evaluate('frames()')
  assert read(['ordinary-reply','ordinary-own','next-turn'])==[paint[0],paint[1],paint[0]]
  pg.locator('#leave').click()
  pg.evaluate('apply({Reading:0,TintBubble:false})')
  assert read(['ordinary-reply','ordinary-own','next-turn'])==[native[0],native[1],native[0]]
  assert pg.evaluate('clear()')=='clean'
  print(f'PASS ordinary Chat, Work, Dot and settings text; uncategorized sidebar menu, new turns, no repaint or hidden/security tint at {dpr} {mode}')
  ctx.close()
 b.close()
