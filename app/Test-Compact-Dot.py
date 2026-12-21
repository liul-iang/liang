"""Empty one-line Dot, including absent feedbackRoom marker, and unrelated routes."""
import io, sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
here=Path(__file__).parent
source=Path(sys.argv[2] if len(sys.argv)>2 else here/'skin.js').read_text(encoding='utf8')
old='--baseline-check' in sys.argv
base='''<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:190px;flex:none}.main-surface{flex:1;min-width:0;height:100%;position:relative}
.messaging-root,.thread-pane{height:100%}
.conversation-footer{position:absolute;inset:auto 0 15px}
#composer{width:100%;position:relative;}
.transcriptBackdrop-I_4iC6{position:absolute;inset:50% 0 0;pointer-events:none}
.combined-vZM0uN{position:absolute;inset:auto 0 0;height:60px;pointer-events:none;background-image:linear-gradient(to top,#2d283a 40%,transparent)}
[data-composer-surface-variant]{position:relative;margin:auto;width:min(calc(100% - 100px),730px)}
.ComposerSurface-kBJVbE{position:absolute;inset:0;pointer-events:none;background:#51495d;border-radius:19px}
[data-composer-body]{position:relative;height:52px;padding:6px 12px}
textarea{width:76%;height:38px;background:transparent;color:white}
[data-composer-input]{display:inline-flex;vertical-align:middle;contain:size layout;width:76%;height:36px}
.ProseMirror{min-width:100%;height:4px;line-height:20px;outline-offset:3px;}
[data-composer-expanded=true]{height:108px;}
button{height:32px}
.thread-scroll-container{position:absolute;inset:0;mask-image:linear-gradient(black,black)}
.footer-A8ZvKV{position:absolute;inset:auto 0 14px;height:60px}
.footer-A8ZvKV:has([data-thread-composer-backdrop] [data-composer-body])::before{content:'';position:absolute;inset:0;pointer-events:none;background-image:linear-gradient(transparent,#2d283a)}
</style><body><div id=root><aside class=app-shell-left-panel></aside><main class="main-surface thread-pane" SCOPE>
DOT
</main></div></body></html>'''
dot='''<div class="messaging-root messaging-embedded"><article data-message-id=a>Dot 对话</article></div>
<div class=conversation-footer><div id=composer class="relative composer-ebIxkP" data-codex-composer-root MARKER>
<div class="pointer-events-none transcriptBackdrop-I_4iC6"><div aria-hidden=true class="background-uNUrfY combined-vZM0uN" id=band></div></div>
<div class=relative><div data-composer-surface-variant=default role=presentation><div class=ComposerSurface-kBJVbE id=art></div>
<div data-composer-body data-composer-layout=single-line id=body><button id=plus>+</button><div data-composer-input><div class=ProseMirror role=textbox aria-multiline=true contenteditable=true tabindex=0><p><br></p></div></div><button id=send>发送</button></div></div></div>
</div></div>'''
work='''<div class=thread-scroll-container><article data-message-id=a>普通工作对话</article></div>
<footer class=footer-A8ZvKV id=work-end><div data-thread-scroll-footer=true>
<div data-thread-composer-backdrop style="position:absolute;bottom:0;left:20%;width:60%">
<div data-composer-body class=composer-surface-chrome id=work><textarea id=prompt-textarea></textarea><button>发送</button></div></div></div></footer>'''
setup='''src=>{
  const c=document.createElement('canvas');c.width=200;c.height=130;const g=c.getContext('2d');g.fillStyle='#e3ac5a';g.fillRect(0,0,200,130);
  const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,
  Side:100,Accent:1,Radius:18,Blur:12,GlassOpacity:35,InputGlass:true,TopGlass:false,GlobalSurfaces:true};
  const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
  window.apply=(opts)=>skin({...t,...opts},'apply','compact','test');
  window.clear=()=>skin(t,'clear','','test');
  window.s=(sel,part)=>getComputedStyle(document.querySelector(sel),part);
  window.frames=async(n)=>{for(let i=0;i<n;i++)await new Promise(r=>requestAnimationFrame(r));};
}'''
def load(page, scope='', marker=False, body=None):
    page.goto('about:blank')
    page.set_content(base.replace('SCOPE',scope).replace('DOT', (body or dot).replace('MARKER','data-dot-composer=room' if marker else '')))
    page.evaluate(setup,source)
def pixels(page):
    im=Image.open(io.BytesIO(page.screenshot())).convert('RGB'); w,h=im.size; dpr=page.evaluate('devicePixelRatio')
    return [[im.getpixel((x,h-int(y*dpr))) for y in (7,21,45,78)] for x in (int(207*dpr),w-int(15*dpr))]
def uniform(page):
    shown=pixels(page)
    assert all(row[0][0]>200 and all(max(abs(a-b) for a,b in zip(row[0],p))<=4 for p in row[1:]) for row in shown),shown
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    pg=b.new_page(viewport=dict(width=1110,height=640))
    if old:
        load(pg)
        actual=pg.evaluate('apply({})')
        assert actual=='noinput',actual
        assert pg.evaluate("s('#band').backgroundImage").startswith('linear-gradient')
        assert all(r[0][0]>200 and r[1][0]<90 for r in pixels(pg))
        print('CONFIRMED 2165 misses compact Dot alpha when optional feedbackRoom tag is absent')
        b.close();sys.exit(0)
    n=0
    for scale in (1,1.25,1.5,2):
        ctx=b.new_context(device_scale_factor=scale,viewport=dict(width=1110,height=640))
        page=ctx.new_page()
        for marker in (False,True):
            for opts in ({},{'InputGlass':False},{'GlobalSurfaces':False}):
                load(page,marker=marker)
                before=page.locator('#body').bounding_box()
                original=page.evaluate("s('#band').backgroundImage")
                assert page.evaluate("opts=>apply(opts)",opts)=='ok'
                assert page.evaluate("s('#band').backgroundImage")=='none'
                assert page.locator('#body').bounding_box()==before
                if opts.get('InputGlass',True):assert page.locator('#art').get_attribute('data-mist-input') is not None
                page.locator('.ProseMirror').focus();uniform(page)
                assert page.evaluate("document.activeElement===document.querySelector('.ProseMirror')")
                page.locator('#body').evaluate("e=>e.setAttribute('data-composer-expanded','true')")
                uniform(page)
                page.locator('#body').evaluate("e=>e.removeAttribute('data-composer-expanded')")
                assert page.evaluate("""()=>{const band=document.querySelector('#band');band.replaceWith(band.cloneNode(true));return s('#band').backgroundImage;}""")=='none'
                uniform(page)
                assert page.evaluate('clear()')=='clean' and page.evaluate("s('#band').backgroundImage")==original
                n+=1
        ctx.close()
    for protective_scope in ('data-quick-chat-host','data-floating-chat-surface','inert aria-hidden=true','role=dialog data-approval'):
        load(pg,scope=protective_scope,marker=True)
        initial=pg.evaluate("s('#band').backgroundImage")
        pg.evaluate('apply({})')
        assert pg.evaluate("s('#band').backgroundImage")==initial
        assert pg.locator('#art').get_attribute('data-mist-input') is None
        pg.evaluate('clear()')
    load(pg,body=dot.replace('composer-ebIxkP','other-editor').replace('messaging-root messaging-embedded','normal-regular-chat'))
    pg.evaluate('apply({})')
    assert pg.evaluate("s('#band').backgroundImage").startswith('linear-gradient')
    pg.evaluate('clear()')
    load(pg,body=work)
    pg.evaluate('apply({})')
    assert pg.evaluate("s('#work-end','::before').backgroundImage")=='none'
    assert pg.evaluate("s('.thread-scroll-container').maskImage").startswith('linear-gradient')
    assert pg.evaluate('clear()')=='clean'
    print(f'PASS {n} compact Dot matrices plus Quick Chat, inactive clone, approval, regular chat and Work protection')
    b.close()
