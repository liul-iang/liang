"""Synthetic repro for the installed docked-thread paint layers; no account or network."""
import io
import sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright

source = Path(__file__).with_name('skin.js').read_text(encoding='utf8')
if len(sys.argv)>2:
    source = Path(sys.argv[2]).read_text(encoding='utf8')
fixture = '''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box} html,body{margin:0;height:100%;color:white}
#root{height:100%;display:flex;background:#262132}
aside{width:210px;flex:none}
.main-surface{position:relative;flex:1;overflow:hidden;background:#252131}
.thread-scroll-container{position:absolute;inset:0;overflow:auto;mask-image:linear-gradient(#000,#000);}
[data-app-shell-fade]{position:absolute;top:0;left:0;right:0;height:60px;pointer-events:none;z-index:2;
  background-image:linear-gradient(#491a6a,#391954 60%,transparent)!important;}
[data-app-shell-fade]::before{content:'';position:absolute;inset:0;background:linear-gradient(#491a6a,transparent)}
.footer-A8ZvKV{position:absolute;left:0;right:0;bottom:0;height:150px;z-index:2}
.footer-A8ZvKV:has([data-thread-composer-backdrop] [data-composer-body])::before{content:'';position:absolute;inset:0 0 50px;background-image:linear-gradient(transparent,#431358);pointer-events:none}
.footer-A8ZvKV:has([data-thread-composer-backdrop] [data-composer-body])::after{content:'';position:absolute;inset:auto 0 0;height:56px;background:#431358;pointer-events:none}
[data-thread-composer-backdrop]{position:absolute;z-index:3;left:80px;right:80px;bottom:24px;background:#49275f}
[data-composer-body]{background:#385163;border-radius:14px;padding:8px;height:56px}
textarea{width:76%;height:35px;vertical-align:middle}
button{height:32px;background:#26728e;color:white}
.background-uNUrfY{position:absolute;inset:auto 0 0;height:125px;background-image:linear-gradient(transparent,#491a6a);pointer-events:none}
.altDock{top:36%;bottom:auto!important}
[data-message-id]{padding:16px;margin:130px 50px 60px}
.inside-overlay{position:absolute;right:9px;top:220px;width:175px;height:86px;background:#6d1b60!important}
</style>
<div id=root><aside class=app-shell-left-panel></aside><main class=main-surface>
<div class="group/thread-scroll-layout" id=layout style="height:100%;position:relative">
 <div id=fade data-app-shell-fade aria-hidden=true style="background-image:linear-gradient(#491a6a,transparent)!important"></div>
 <div class=thread-scroll-container data-mcp-app-scroll-host=true id=scroll>
  <article data-message-id=old>有内容的会话</article>
  <div class=background-uNUrfY id=paint aria-hidden=true></div>
 </div>
 <footer class=footer-A8ZvKV data-thread-footer-opaque id=bottom>
  <div data-thread-scroll-footer=true><div data-thread-composer-backdrop data-pip-obstacle=thread-footer id=dock>
   <div class=composer-surface-chrome data-composer-body id=body><textarea id=prompt-textarea></textarea><button id=send>发送</button></div>
  </div></div>
 </footer>
 <div class=inside-overlay id=alert role=alertdialog data-approval>保留原色</div>
</div></main></div>'''
setup = """src=>{
 window.skin=new Function('location','return ('+src+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=340;c.height=240;const g=c.getContext('2d');
 g.fillStyle='#818373';g.fillRect(0,0,c.width,c.height);
 window.theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Accent:1,Radius:19,GlassOpacity:35,Blur:12,TopGlass:false};
 window.apply=(inputGlass,global)=>skin({...theme,InputGlass:inputGlass,GlobalSurfaces:global},'apply',String(inputGlass)+String(global),'test');
 window.clear=()=>skin(null,'clear','','test');
 window.clicked=0;document.querySelector('#send').onclick=()=>window.clicked++;
}"""
def settle(page):
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
def inspect(page):
    return page.evaluate("""()=>{const get=(s,prop,pseudo)=>getComputedStyle(document.querySelector(s),pseudo)[prop];return {
       edge:get('#fade','backgroundImage'),edgePseudo:get('#fade','backgroundImage','::before'),
       foot:get('#bottom','backgroundImage','::before'),footAfter:get('#bottom','backgroundColor','::after'),
       paint:get('#paint','backgroundImage'),mask:get('#scroll','maskImage'),button:get('#send','backgroundColor'),
       approval:get('#alert','backgroundColor'),composer:get('#body','backdropFilter')
    }}""")
def shot_pixel(page,x,y):
    return Image.open(io.BytesIO(page.screenshot())).convert('RGB').getpixel((x,y))
with sync_playwright() as ctx:
    browser=ctx.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=browser.new_page(viewport={'width':1120,'height':720})
    errors=[]
    page.on('pageerror',lambda e:errors.append(str(e)))
    for glass,global_layer in [(False,False),(True,True),(False,True),(True,False)]:
        page.set_content(fixture);page.evaluate(setup,source)
        before=inspect(page)
        assert 'linear-gradient' in before['edge'] and 'linear-gradient' in before['foot'] and 'linear-gradient' in before['paint']
        rects=[page.locator(s).bounding_box() for s in ['#body','#bottom','#send','#scroll']]
        page.evaluate('([a,b])=>apply(a,b)',[glass,global_layer]);settle(page)
        after=inspect(page)
        for key in ['edge','edgePseudo','foot','paint']:
            assert after[key]=='none',(glass,global_layer,key,after)
        assert after['footAfter']=='rgba(0, 0, 0, 0)',after
        for key in ['mask','button','approval']:
            assert before[key]==after[key],(key,before,after)
        assert [page.locator(s).bounding_box() for s in ['#body','#bottom','#send','#scroll']]==rects
        assert (after['composer']!='none')==glass,after
        p_top,p_end=shot_pixel(page,250,18),shot_pixel(page,250,685)
        assert max(abs(a-b) for a,b in zip(p_top,p_end))<=5,(p_top,p_end)
        page.locator('textarea').fill('draft')
        page.locator('#send').click()
        assert page.evaluate('window.clicked')==1
        assert page.locator('textarea').input_value()=='draft'
        assert page.evaluate('clear()')=='clean'
        assert page.locator('[data-mist-thread-edge]').count()==0
        assert inspect(page)==before
    print('PASS docked edge paint for four glass/global combinations, pixel parity, mask, controls and undo')
    page.set_content(fixture);page.evaluate(setup,source)
    page.evaluate("""()=>{const d=document.querySelector('#dock');d.style.bottom='auto';d.style.top='-400px';}""")
    page.evaluate('apply(false,true)');settle(page)
    assert page.locator('[data-mist-thread-edge]').count()==0
    assert inspect(page)['edge'].startswith('linear-gradient')
    print('PASS no false positive on centered/new-chat composer')
    assert not errors, errors
    browser.close()
