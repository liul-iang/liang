"""Reproduce native Dot file-pane lifecycle, anchored header and composer paint."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright
source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
html='''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:220px;flex:none}
#layout{display:flex;flex:1;min-width:0;height:100%}
[data-app-shell-main-pane]{position:relative;min-width:0;flex:1}
.messaging-root,.thread-pane{height:100%}
.message-list{height:calc(100% - 100px);overflow:auto;padding:62px 16px 0}
.message-row{display:grid;grid-template-columns:minmax(0,88%);justify-items:start}
.message-body,.message-text{max-width:100%;min-width:0;white-space:pre-wrap}
.message-bubble,.message-body{width:fit-content;max-width:100%}
.message-bubble{background:#3d3356}
[data-fitted-message-text]{max-width:100%}
#right{flex:0 0 68%;background:#222;height:100%}
#right>aside,[data-app-shell-tabs],[role=tabpanel]{height:100%}
.conversation-footer{position:absolute;inset:auto 0 0}
.composer-wrap{border-bottom:12px solid rgb(65,34,86)}
#outer{background:#443251;border-radius:23px}
[data-composer-surface-variant]{position:relative;margin:auto;width:min(690px,100%);height:80px;border-radius:14px}
.ComposerSurface-kBJVbE{position:absolute;inset:0;background:#384455;border-radius:14px;pointer-events:none;transition:background-color .3s}
[data-composer-body]{position:relative;margin:auto;width:100%;height:80px;padding:10px 16px}
.composer-disclaimer-above{position:absolute;bottom:100%;left:0;right:0;height:22px;pointer-events:none}
.composer-disclaimer-above .background-uNUrfY{height:100%;background-image:linear-gradient(transparent,#462853);pointer-events:none}
textarea{width:72%;height:48px}button{height:39px}
.h-36{position:fixed;z-index:2;top:40px;left:220px;width:calc(100% - 220px);height:85px;background:linear-gradient(#3c254f,transparent);pointer-events:none}
</style><body><div id=root><aside class=app-shell-left-panel></aside>
<div id=layout><section data-app-shell-main-pane><div class=messaging-root><div class=thread-pane>
<div class=message-list>ROWS</div>
<footer class=conversation-footer><div class=composer-wrap id=wrap>
<div data-codex-composer-root data-dot-composer="room" id=outer>
 <div data-composer-surface-variant=default role=presentation><div class=ComposerSurface-kBJVbE id=art></div>
 <div data-composer-body id=inner><textarea id=prompt-textarea></textarea><button>发送</button></div></div>
</div></div><div class=composer-disclaimer-above><div class=background-uNUrfY aria-hidden=true id=above></div></div></footer>
</div></div></section></div></div>
<div aria-hidden=true class="pointer-events-none h-36 left-[anchor(left)] w-[anchor-size(width)] bg-[image:var(--app-shell-content-fade,linear-gradient(to_bottom,currentColor,transparent))] text-surface" id=anchored></div>
<div aria-hidden=true class="pointer-events-none h-36" id=unrelated></div></body></html>'''
long='这是一段用来复现文件预览关闭后排版的问题的纯文字，没有外部内容。'*10
def row(id,text=long,dot=True,rich=False,file=False):
    return (f'<article class=message-row data-message-id={id} '+('data-dot-message=true' if dot else 'class=self')+
            f'><div class=message-body><div class="message-surface message-bubble-surface"><div class=message-bubble><div class=message-text '+('data-orbit-message-parts' if rich else '')+
            f'><div id={id} data-fitted-message-text><span data-fit-line>{text}</span></div></div></div></div>'+
            ('<div class=attachment-list><button data-dot-file-card>文件一</button><button data-dot-file-card>文件二</button></div>' if file else '')+'</div></article>')
dock='''<div id=right><aside data-app-shell-focus-area=right-panel><div data-app-shell-tabs=true>
<div role=tabpanel data-app-shell-tab-panel-controller data-tab-id=file>二进制文件</div></div></aside></div>'''
setup='''source=>{
 const c=document.createElement('canvas');c.width=180;c.height=100;const g=c.getContext('2d');g.fillStyle='#c86635';g.fillRect(0,0,180,100);
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Accent:1,
 Radius:15,Blur:12,GlassOpacity:35,InputGlass:true,TopGlass:false,Reading:20,GlobalSurfaces:true};
 const skin=Function('location','return ('+source+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...t,...opts},'apply','focus','test');
 window.clear=()=>skin(t,'clear','','test');
 window.r=(sel)=>{const e=document.querySelector(sel),r=e.getBoundingClientRect(),s=getComputedStyle(e);
 return [r.x,r.y,r.width,r.height,s.maxWidth,s.borderBottomWidth]};
 window.fit=(sel)=>document.querySelector(sel).style.width;
 window.paint=(sel)=>{const s=getComputedStyle(document.querySelector(sel));return [s.backgroundImage,s.backgroundColor,s.backdropFilter,s.borderBottomColor]};
 window.frames=async(n)=>{for(let i=0;i<n;i++)await new Promise(r=>requestAnimationFrame(r));};
}'''
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=b.new_page(viewport=dict(width=1500,height=870))
    page.set_content(html.replace('ROWS',row('fitted',file=True)+row('short','很短的消息')+row('rich',rich=True)+row('other',dot=False)))
    page.evaluate(setup,source)
    geometry=page.evaluate("['#outer','#inner','textarea','#wrap','.attachment-list','#fitted'].map(r)")
    assert geometry[0][2]>1.6*geometry[1][2]
    # Simulated native inline cache: when the wide column returns, the old width survives.
    page.evaluate('apply({})')
    if '--baseline-check' in sys.argv:
        assert page.locator('#outer').get_attribute('data-mist-input') is not None
        assert page.evaluate("paint('#anchored')[0]").startswith('linear-gradient')
        assert page.evaluate("paint('#wrap')[3]")=='rgb(65, 34, 86)'
        page.locator('#layout').evaluate('(e,h)=>e.insertAdjacentHTML("beforeend",h)',dock)
        page.evaluate('frames(5)')
        page.locator('#fitted').evaluate("e=>e.style.width='220px'")
        page.locator('#right').evaluate('e=>e.remove()')
        page.evaluate('frames(5)')
        assert page.evaluate("r('#fitted')[2]")==220
        print('CONFIRMED old skin paints outer frame, misses native top/bottom, and leaves stale width')
        b.close()
        sys.exit(0)
    assert page.locator('#outer').get_attribute('data-mist-input') is None, 'outer glass was painted'
    assert page.locator('#art').get_attribute('data-mist-input') is not None, 'inner glass was not painted'
    assert 'blur(' in page.evaluate("paint('#art')[2]")
    assert page.evaluate("['#outer','#inner','textarea','#wrap','.attachment-list','#fitted'].map(r)")==geometry
    assert page.evaluate("paint('#anchored')[0]")=='none'
    assert page.evaluate("paint('#unrelated')[0]").startswith('linear-gradient')
    assert page.evaluate("paint('#wrap')[3]")=='rgba(0, 0, 0, 0)'
    assert page.evaluate("paint('#above')[0]")=='none'
    print('PASS separate Dot portal fade and bottom border; glass targets exact frame; control and child rects unchanged')
    page.locator('textarea').fill('草稿')
    page.locator('#layout').evaluate('(e,h)=>e.insertAdjacentHTML("beforeend",h)',dock)
    page.evaluate('frames(4)')
    for ident,px in [('fitted',220),('short',115),('rich',220),('other',220)]:
        page.locator('#'+ident).evaluate('(e,v)=>e.style.width=v',str(px)+'px')
    assert page.evaluate("r('#fitted')[2]")==220
    assert page.locator('[data-mist-fit-after-dock]').count()==0
    page.locator('#right').evaluate('e=>e.remove()')
    # Recreated anchored header must be clean at the first style/layout read.
    assert page.evaluate("""()=>{const h=document.getElementById('anchored'); h.replaceWith(h.cloneNode(true));return paint('#anchored')[0]}""")=='none'
    assert page.evaluate("""()=>{const a=document.getElementById('above');a.replaceWith(a.cloneNode(true));document.querySelector('textarea').focus();return [paint('#wrap')[3],paint('#above')[0]]}""")==['rgba(0, 0, 0, 0)','none']
    page.wait_for_function("document.getElementById('fitted').hasAttribute('data-mist-fit-after-dock')",timeout=2600)
    fixed=page.evaluate("r('#fitted')[2]")
    assert fixed>350,(fixed,page.evaluate("r('.message-list')[2]"))
    assert page.locator('[data-mist-fit-after-dock]').count()==1
    assert page.evaluate("fit('#fitted')")=='220px'
    assert page.locator('textarea').input_value()=='草稿'
    assert page.evaluate("document.activeElement===document.querySelector('textarea')")
    assert page.evaluate("paint('#outer')[2]")=='none'
    print('PASS close-file reflow is limited to stale native plain width, attachment controls and draft preserved')
    page.locator('#layout').evaluate('(e,h)=>e.insertAdjacentHTML("beforeend",h)',dock)
    page.evaluate('frames(4)')
    assert page.locator('[data-mist-fit-after-dock]').count()==0
    assert page.evaluate('clear()')=='clean'
    assert page.evaluate("fit('#fitted')")=='220px'
    assert page.evaluate("paint('#anchored')[0]").startswith('linear-gradient')
    assert page.evaluate("paint('#wrap')[3]")=='rgb(65, 34, 86)'
    assert page.evaluate("paint('#above')[0]").startswith('linear-gradient')
    assert page.locator('[data-mist-input],[data-mist-fit-after-dock]').count()==0
    page.locator('#right').evaluate('e=>e.remove()')
    for i in range(5):
        page.evaluate('apply({GlobalSurfaces:false})')
        page.locator('#layout').evaluate('(e,h)=>e.insertAdjacentHTML("beforeend",h)',dock)
        page.evaluate('frames(3)')
        page.locator('#right').evaluate('e=>e.remove()')
        page.evaluate('frames(6)')
        assert page.evaluate("paint('#anchored')[0]")=='none'
        assert page.evaluate("paint('#wrap')[3]")=='rgba(0, 0, 0, 0)'
        assert page.evaluate("paint('#outer')[2]")=='none'
        assert 'blur(' in page.evaluate("paint('#art')[2]")
        assert page.evaluate('clear()')=='clean'
    print('PASS reopening and cancellation return all adjusted plates and fitting to native')
    b.close()
