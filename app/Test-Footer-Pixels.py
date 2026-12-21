"""Render edge paints and measure screenshot pixels, not Mist's marker count."""
import io, sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
here=Path(__file__).parent
source=Path(sys.argv[2] if len(sys.argv)>2 else here/'skin.js').read_text(encoding='utf8')
base='''<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:200px;flex:none}
.main-surface{position:relative;min-width:0;flex:1;height:100%}
.messaging-root,.thread-pane{position:relative;height:100%}
.message-list{height:calc(100% - 120px);overflow:auto;mask-image:linear-gradient(black,black)}
.conversation-footer{position:absolute;inset:auto 0 17px}
.composer-wrap{position:relative;width:100%;isolation:isolate}
#outer{position:relative}
[data-composer-surface-variant]{position:relative;margin:auto;width:min(690px,100%);height:82px}
.ComposerSurface-kBJVbE{position:absolute;inset:0;background:#384455;pointer-events:none;border-radius:20px}
[data-composer-body]{position:relative;margin:auto;width:100%;height:82px;padding:10px 16px}
textarea{width:72%;height:48px}button{height:39px}
#unknown{position:absolute;bottom:12px;left:0;right:0;height:100px;pointer-events:none;z-index:3;background:linear-gradient(transparent,#2d223a 52%); }
#protect{position:absolute;left:4px;bottom:17px;width:90px;height:70px;background:#6a2d67;color:white;z-index:10}
STYLE
</style><body><div id=root><aside class=app-shell-left-panel></aside><main class="main-surface thread-pane">
<div class="messaging-root messaging-embedded"><div class=message-list><article data-message-id=a>历史消息</article></div></div>
<footer class=conversation-footer><div class=composer-wrap id=wrap>
<div data-codex-composer-root data-dot-composer=room id=outer>PLATE<div data-composer-surface-variant=default role=presentation>
<div class=ComposerSurface-kBJVbE></div><div data-composer-body id=inner><textarea id=prompt-textarea></textarea><button id=send>发送</button></div>
</div></div></div></footer>OTHER
</main></div></body></html>'''
setup='''src=>{
 const c=document.createElement('canvas');c.width=200;c.height=120;const g=c.getContext('2d');g.fillStyle='#e8a94f';g.fillRect(0,0,200,120);
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Accent:1,
 Radius:18,Blur:12,GlassOpacity:35,InputGlass:true,TopGlass:false,GlobalSurfaces:true};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...t,...opts},'apply','footer','test');
 window.clear=()=>skin(t,'clear','','test');
 window.statusCheck=()=>document.getElementById('test').mistCheck();
 window.s=(sel,part)=>getComputedStyle(document.querySelector(sel),part);
 window.frames=async(n)=>{for(let i=0;i<n;i++)await new Promise(r=>requestAnimationFrame(r));};
}'''
def paint_pixels(page):
    shot=Image.open(io.BytesIO(page.screenshot())).convert('RGB')
    w,h=shot.size
    dpr=page.evaluate('devicePixelRatio')
    return [[shot.getpixel((int(x*dpr),h-int(y*dpr))) for y in [155,113,95,63,29,10]] for x in [218,int(w/dpr)-22]]
def good(samples):
    for line in samples:
        anchor=line[-1]
        assert anchor[0]>210 and 145<anchor[1]<185 and 60<anchor[2]<100, samples
        assert all(max(abs(a-b) for a,b in zip(anchor,p))<5 for p in line), samples
plate='<div class="pointer-events-none absolute inset-x-0 top-1/2 bottom-0 transcriptBackdrop-I_4iC6"><div aria-hidden=true class="background-uNUrfY combined-vZM0uN" id=nativePlate></div></div>'
style=''' .transcriptBackdrop-I_4iC6{position:absolute;inset:50% 0 0;pointer-events:none}
.transcriptBackdrop-I_4iC6 > .combined-vZM0uN{position:absolute;inset:auto 0 0;height:113px;pointer-events:none;
background-image:linear-gradient(to top,#2c2638 0%,#2c2638 55%,rgba(44,38,56,.93) 70%,transparent 100%);}
'''
def install(page, extra='', layer=plate):
    page.goto('about:blank')
    page.set_content(base.replace('STYLE',style).replace('PLATE',layer).replace('OTHER',extra))
    page.evaluate(setup,source)
def rects(page):
    return [page.locator(q).bounding_box() for q in ('textarea','#send','#inner','.message-list','#outer')]
def remount(page):
    return page.evaluate("""()=>{const e=document.querySelector('#nativePlate');e.replaceWith(e.cloneNode(true));
        document.querySelector('textarea').focus();return s('#nativePlate').backgroundImage;}""")
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    if '--baseline-check' in sys.argv:
        page=b.new_page(viewport={'width':1170,'height':720})
        install(page);page.evaluate('apply({})')
        assert page.evaluate("s('#nativePlate').backgroundImage").startswith('linear-gradient')
        rows=paint_pixels(page)
        assert all(x[-1][0]>210 and x[-2][0]<70 for x in rows),rows
        print('CONFIRMED 2163: embedded footer paints a full-width dark band with wallpaper below')
        b.close();sys.exit(0)
    for dpr in (1,1.25,1.5,2):
        ctx=b.new_context(device_scale_factor=dpr,viewport=dict(width=1170,height=720))
        page=ctx.new_page()
        for glass,glob in [(True,True),(False,False),(True,False),(False,True)]:
            install(page)
            geometry=rects(page)
            mask=page.evaluate("s('.message-list').maskImage")
            native=page.evaluate("s('#nativePlate').backgroundImage")
            assert native.startswith('linear-gradient')
            assert page.evaluate('opts=>apply(opts)',dict(InputGlass=glass,GlobalSurfaces=glob))=='ok'
            assert rects(page)==geometry
            assert page.evaluate("s('.message-list').maskImage")==mask
            assert page.evaluate("s('#nativePlate').backgroundImage")=='none'
            good(paint_pixels(page))
            assert remount(page)=='none'
            assert page.evaluate("s('.ComposerSurface-kBJVbE').backdropFilter!=='none'")==glass
            good(paint_pixels(page))
            page.locator('textarea').fill('草稿不动')
            assert page.evaluate('clear()')=='clean'
            assert page.locator('textarea').input_value()=='草稿不动'
            assert page.evaluate("s('#nativePlate').backgroundImage")==native
        ctx.close()
    print('PASS 16 paint combinations × initial/remounted: measured wallpaper outside the composer, no purple; preserves focus, rects and mask')
    page=b.new_page(viewport=dict(width=1170,height=720))
    # A newer build can introduce an unknown opaque decorative sheet. Warn, never delete it.
    install(page, '<div aria-hidden=true id=unknown></div>')
    before=page.evaluate("s('#unknown').backgroundImage")
    assert page.evaluate('apply({})')=='obscured'
    assert page.evaluate("statusCheck()")=='obscured'
    assert page.evaluate("s('#unknown').backgroundImage")==before
    page.locator('#unknown').evaluate('e=>e.remove()')
    assert page.evaluate('statusCheck()')=='ok'
    # Similarly named colors in protected content and non-Dot routes must not be treated as wallpaper paint.
    install(page,'<div id=protect role=alertdialog data-approval><button>审批</button></div>')
    c=page.evaluate("s('#protect').backgroundColor")
    assert page.evaluate('apply({})')=='ok'
    assert page.evaluate("s('#protect').backgroundColor")==c
    assert page.locator('#protect button').is_enabled()
    print('PASS unknown full-width paint triggers warning, stays native; approval stays unchanged')
    # Alternate composer wrapper still uses the exact native anchor. Reply overlays do not inherit the change.
    page.set_viewport_size(dict(width=840,height=460))
    page.goto('about:blank')
    page.set_content(base.replace('STYLE',style).replace('PLATE',plate).replace('OTHER','')
                     .replace('<footer class=conversation-footer>', '<footer class=relative style="position:absolute;inset:auto 0 17px">'))
    page.evaluate(setup,source); assert page.evaluate('apply({})')=='ok'
    assert page.evaluate("s('#nativePlate').backgroundImage")=='none'
    page.locator('footer').evaluate("e=>e.classList.add('reply-chain-composer')")
    page.evaluate('frames(3)')
    assert page.evaluate("s('#nativePlate').backgroundImage").startswith('linear-gradient')
    assert page.evaluate('statusCheck()')=='no-composer'
    assert page.locator('[data-mist-input],[data-mist-liner]').count()==0
    page.evaluate('clear()')
    print('PASS alternate compact composer topology and reply-chain paint protection')
    # Independent Work sidebar preview uses two different paint layers in a scroll portal.
    work_style=""" .root-YiOr12{position:absolute;inset:100px 0 0}
       .thread-scroll-container{height:100%;position:relative;overflow:auto;}
       .clearance-S2v1c2{position:absolute;inset:auto 0 50px;height:95px;pointer-events:none;}
       .fade-AcMqqj{position:absolute;inset:0;background:linear-gradient(transparent,#2b243c);pointer-events:none;}
       .footer-GAkOsO{position:absolute;inset:auto 0 18px;height:42px;}
       .surface-nr8PSS{position:absolute;inset:0;background:#2b243c;pointer-events:none;}
       #foreignSurface{position:absolute;left:0;top:10px;width:50px;height:30px;background:#2b243c;}"""
    work="""<div class=root-YiOr12><div class=thread-scroll-container>
       <div class=clearance-S2v1c2 aria-hidden=true><div class="background-uNUrfY fade-AcMqqj" aria-hidden=true id=agentFade></div></div>
       <div data-thread-scroll-footer=true class="footer-GAkOsO bottom-wZaAMO">
       <div class="background-uNUrfY surface-nr8PSS" aria-hidden=true id=agentFill></div>
       <div data-pip-obstacle=thread-footer style="position:relative"><button id=agentStop>停止</button></div></div>
       </div></div>
       <div id=foreignSurface class="background-uNUrfY surface-nr8PSS" aria-hidden=true></div>"""
    page.goto('about:blank');page.set_viewport_size(dict(width=1170,height=720))
    shell=base.split('<div class="messaging-root messaging-embedded">')[0]
    page.set_content(shell.replace('STYLE',work_style)+work+'</main></div></body></html>')
    page.evaluate(setup,source)
    stop=page.locator('#agentStop').bounding_box()
    initial=page.evaluate("[s('#agentFade').backgroundImage,s('#agentFill').backgroundColor,s('#foreignSurface').backgroundColor]")
    assert initial[0].startswith('linear-gradient')
    page.evaluate('apply({InputGlass:false,GlobalSurfaces:false})')
    assert page.evaluate("[s('#agentFade').backgroundImage,s('#agentFill').backgroundColor,s('#foreignSurface').backgroundColor]")==['none','rgba(0, 0, 0, 0)',initial[2]]
    assert page.locator('#agentStop').bounding_box()==stop and page.locator('#agentStop').is_enabled()
    assert page.evaluate('clear()')=='clean'
    assert page.evaluate("[s('#agentFade').backgroundImage,s('#agentFill').backgroundColor,s('#foreignSurface').backgroundColor]")==initial
    print('PASS adjacent Work agent preview fade and solid bands; stop, geometry, foreign lookalike and undo preserved')
    b.close()
