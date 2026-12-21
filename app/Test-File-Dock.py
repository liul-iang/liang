"""File-dock wallpaper regression. Synthetic renderer; never opens an attached executable."""
import io, sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright

source = Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
css = '''
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}
#root{display:flex;color:white}
.app-shell-left-panel{width:240px;background:#44354e}
#shell{flex:1;display:flex;min-width:0}
[data-app-shell-main-pane]{position:relative;flex:1;min-width:0;background:#292639}
[data-app-shell-pane-content-viewport]{position:relative;height:100%;background:#292639}
#rightwrap{flex:0 0 70%;min-width:0}
[data-app-shell-focus-area="right-panel"]{height:100%;background:#292639}
.messaging-root,.thread-pane{height:100%;background:#292639}
[data-app-shell-tabs],[role=tabpanel],#preview{height:100%}
#retained,#preview{background-color:var(--app-shell-panel-background,#292639)}
#content{position:absolute;top:20%;left:35%;background:#152534;width:140px;height:45px}
#chatbox{position:absolute;left:6%;bottom:7%;width:82%;height:55px;background:#514765}
[role=dialog]{position:absolute;left:80px;top:100px;height:130px;width:210px;background:#292639}
'''
chat='''<section data-app-shell-main-pane id=chat><div data-app-shell-pane-content-viewport id=viewport>
<div class=messaging-root><div class=thread-pane><button style="position:absolute;top:20px">对话</button>
<div id=chatbox data-codex-composer-root data-dot-composer="dot" data-composer-body><textarea></textarea><button>发送</button></div>
</div></div></div></section>'''
preview='''<div id=rightwrap><aside data-app-shell-focus-area="right-panel" id=dock>
<div data-app-shell-pane-content-viewport id=previewport><div data-app-shell-tabs="true">
<div id=retained style="height:100%"><div role=tabpanel data-app-shell-tab-panel-controller data-tab-id=file>
<div id=preview>CONTENTS</div></div></div></div></div></aside></div>'''
binary='<div id=empty><button>打开</button><p>暂不支持预览二进制文件</p></div>'
rich='<div data-editor-root id=content><iframe srcdoc="<body style=background:#1c2934>外部内容</body>"></iframe></div>'
apply='''(source) => {
 const c=document.createElement('canvas');c.width=200;c.height=150;
 const g=c.getContext('2d');g.fillStyle='#d25724';g.fillRect(0,0,200,150);
 window.skin=Function('location','return ('+source+')')({href:'app://-/index.html'});
 window.t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:0,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:0,Accent:0,Radius:20,Blur:13,GlassOpacity:37,TopGlass:false,InputGlass:true,GlobalSurfaces:true};
 window.apply=(cfg={})=>skin({...t,...cfg},'apply','file-dock','test');
 window.clear=()=>skin(t,'clear','file-dock','test');
}'''
def scene(page,right=''):
    page.goto('about:blank')
    page.set_content(f'<html data-codex-window-type="electron" style="color-scheme:dark"><style>{css}</style><body><div id=root><aside class=app-shell-left-panel></aside><div id=shell>{chat}{right}</div></div></body></html>')
    page.evaluate(apply, source)
def color(page,sel):
    return page.locator(sel).evaluate('e=>getComputedStyle(e).backgroundColor')
def wall(page):
    img=Image.open(io.BytesIO(page.screenshot())).convert('RGB')
    for x,y in [(270,520),(840,520)]:
        r,g,b=img.getpixel((x,y))
        assert r>165 and 45<g<130 and b<85,(x,y,r,g,b)
def mounted(page):
    page.wait_for_function("getComputedStyle(document.querySelector('#dock')).backgroundColor==='rgba(0, 0, 0, 0)'",timeout=2600)
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=b.new_page(viewport=dict(width=1240,height=760))
    scene(page)
    assert page.evaluate('apply()')=='ok'
    page.locator('textarea').fill('草稿保留')
    page.locator('textarea').focus()
    page.locator('#shell').evaluate('(e,h)=>e.insertAdjacentHTML("beforeend",h)', preview.replace('CONTENTS',binary))
    mounted(page);wall(page)
    assert page.evaluate("document.getElementById('test').mistCheck()")=='ok'
    assert page.locator('#empty button').is_enabled()
    assert page.locator('textarea').input_value()=='草稿保留'
    assert page.evaluate("document.activeElement.tagName==='TEXTAREA'")
    print('PASS live binary preview wallpaper pixels in both panes; focus, draft and Open preserved')
    page.evaluate("""() => {
      document.body.insertAdjacentHTML('beforeend','<aside role="menu" id="temp-menu"><button>Dismiss</button></aside>');
      document.querySelector('#root').inert=true;
      document.querySelector('#dock [role=tabpanel]').setAttribute('aria-hidden','true');
    }""")
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
    wall(page)
    assert color(page,'#dock')=='rgba(0, 0, 0, 0)' and color(page,'#previewport')=='rgba(0, 0, 0, 0)'
    assert page.evaluate("document.querySelector('#root').inert && document.querySelector('#dock [role=tabpanel]').getAttribute('aria-hidden')==='true'")
    page.evaluate("""() => {
      document.getElementById('temp-menu').remove();
      document.querySelector('#root').inert=false;
      document.querySelector('#dock [role=tabpanel]').removeAttribute('aria-hidden');
    }""")
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
    wall(page)
    assert page.locator('textarea').input_value()=='草稿保留' and page.locator('#empty button').is_enabled()
    print('PASS actual split shell and both wallpaper panes survive modal masking; native attributes untouched')
    page.locator('#rightwrap').evaluate("e=>e.style.flexBasis='52%'")
    page.wait_for_function("document.querySelector('#rightwrap').getBoundingClientRect().width>510")
    wall(page)
    page.locator('#rightwrap').evaluate('e=>e.remove()')
    assert page.locator('#chatbox').is_visible()
    wall(page)
    print('PASS split resizing and closing; underlying wall and composer preserved')
    scene(page,preview.replace('CONTENTS',rich))
    page.locator('#previewport').evaluate("e=>e.style.setProperty('background-color','#292639','important')")
    before=page.locator('#content iframe').get_attribute('srcdoc')
    page.evaluate('apply({GlobalSurfaces:false})')
    mounted(page);wall(page)
    assert color(page,'#content')=='rgb(21, 37, 52)'
    assert before==page.locator('#content iframe').get_attribute('srcdoc')
    assert page.locator('#content iframe').content_frame.locator('body').inner_text()=='外部内容'
    page.evaluate('clear()')
    assert color(page,'#previewport')=='rgb(41, 38, 57)'
    assert color(page,'#dock')=='rgb(41, 38, 57)'
    print('PASS wallpaper-only switch, inline important backdrop restored, editor and iframe untouched')
    page.locator('#rightwrap').evaluate("e=>e.setAttribute('data-auth-dialog','')")
    page.evaluate('apply()')
    assert color(page,'#dock')=='rgb(41, 38, 57)'
    assert color(page,'#previewport')=='rgb(41, 38, 57)'
    print('PASS authentication shell not changed')
    b.close()
