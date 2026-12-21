"""Assert scan behavior on a synthetic long Dot transcript (no real app)."""
from pathlib import Path
import sys
from playwright.sync_api import sync_playwright
source=Path(__file__).with_name('skin.js').read_text(encoding='utf8')
count=750
rows=''.join(f'<article class="message-row self" data-message-id="{i}"><div class="message-bubble-surface"><div class="message-bubble"><span>Text</span></div></div></article>' for i in range(count))
html='''<!doctype html><html data-codex-window-type=electron><style>html,body,#root,.main-surface,.messaging-root,.thread-pane{height:100%;margin:0}
.message-list{height:100%;overflow:auto}article{height:26px}</style><div id=root><main class=main-surface><div class=messaging-root><div class=thread-pane><div class=message-list>'''+rows+'</div></div></div></main></div>'
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1100,'height':760})
 page.set_content(html)
 result=page.evaluate(r"""async source=>{
 const skin=new Function('location','return ('+source+')')({href:'app://-/index.html'});
 const native=Element.prototype.querySelectorAll;
 let scans=0;
 Element.prototype.querySelectorAll=function(sel){if(/^\.messaging-root \.message-list (?:> )?\.message-row/.test(sel))scans++;return native.call(this,sel)};
 const c=document.createElement('canvas');c.width=70;c.height=100;c.getContext('2d').fillRect(0,0,70,100);
 const ctx={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Fit:0,Zoom:100,Position:1,PanX:0,PanY:0,Accent:1,TintBubble:true,Radius:20,Reading:8,Veil:25,InputGlass:false,GlobalSurfaces:true};
 const start=performance.now();const status=await skin(ctx,'apply','perf','perf');const applyMs=performance.now()-start;
 const initialRows=document.querySelectorAll('[data-mist-dot-bubble]').length;
 const initialScans=scans;const leaf=document.querySelector('.message-bubble span');
 const frames=()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
 for(let n=0;n<75;n++){leaf.textContent='stream text '+n;await new Promise(r=>setTimeout(r,0));}
 await frames();
 const onText=scans-initialScans;
 leaf.parentElement.insertAdjacentHTML('beforeend','<span data-attachment>File</span>');
 await frames();
 const richScans=scans-initialScans-onText;
 const richFollowed=!leaf.parentElement.hasAttribute('data-mist-dot-bubble');
 await skin(null,'clear','','perf');
 Element.prototype.querySelectorAll=native;
 return {status,initialRows,initialScans,onText,richScans,richFollowed,applyMs,clear:document.querySelectorAll('[data-mist-dot-bubble]').length};
 }""",source)
 assert result['status']=='ok' and result['initialRows']==count
 assert result['initialScans']>0 and result['onText']==0,result
 assert result['richScans']>0 and result['richFollowed'] and result['clear']==0,result
 print('PASS 750 synthetic messages, no full bubble scan for 75 text-only mutations, structural rich mutation reclassifies, clear leaves 0 markers')
 print('Observation (not device/profile benchmark):',result)
 b.close()
