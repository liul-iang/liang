"""Offline surface-matrix fixture; never navigates to ChatGPT or an external site."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import sys

SKIN=Path(__file__).with_name('skin.js').read_text(encoding='utf8')
BASE="""<!doctype html><html data-codex-window-type="electron" STYLE><meta charset=utf-8><style>
*{box-sizing:border-box}html,body{height:100%;margin:0}
#root {display:flex;width:100%;height:100%;background:#252331}
.app-shell-left-panel {width:220px;flex:none}
.main-surface {position:relative;flex:1;height:100%;background:#302d3e}
.page {position:absolute;inset:0;background:#302d3e;padding:16px}
.protected {background:rgb(19,30,61);border:1px solid #8bafcf}
.overlay {position:absolute;left:30%;top:25%;width:360px;height:176px;background:#221b31;z-index:4}
.panel {position:absolute;right:0;top:60px;width:290px;height:380px;background:#312b3d;}
[data-testid="modal-backdrop"] {position:fixed;inset:0;background:#0008;z-index:3;}
[role="tooltip"] {position:absolute;top:18px;right:20px;background:#29243a}
[role="menu"] {position:absolute;top:64px;right:20px;background:#29243a}
button {background:rgb(32,98,141);color:white;min-width:104px;height:32px}
</style><body><div id="root"><aside class="app-shell-left-panel"><button>新建</button></aside>
<main class="main-surface" role="main"><section id="screen" class="page" SCREEN><h1>Screen</h1><button id="tap">操作</button><article>Ready</article></section></main></div></body></html>"""
SETUP="""src=>{
window.fn=new Function('location','return ('+src+')')({href:'app://-/index.html'});
const c=document.createElement('canvas');c.width=520;c.height=340; const g=c.getContext('2d');
g.fillStyle='#aa5360';g.fillRect(0,0,260,340);g.fillStyle='#397a99';g.fillRect(260,0,260,340);
window.theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:0,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:10,Side:20,TopGlass:true,InputGlass:false,SideGlass:false,Blur:12,GlassOpacity:43,Radius:18,Accent:1};
window.apply=(enabled=true,version='test')=>fn({...theme,GlobalSurfaces:enabled},'apply',version,'test');
window.clear=()=>fn(null,'clear','','test');
window.clicks=0;document.querySelector('#tap').onclick=()=>window.clicks++;
}"""
PAGES='settings library projects project search work onboarding welcome empty error plugins apps gpts resources archive history workspace help notifications space spaces dots skills scheduled inbox sites pull-requests remote-connections diff plan-summary'.split()
ROLE='data-mist-surface-role'
def settle(page):
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
def role(page,selector):
    return page.locator(selector).get_attribute(ROLE)
def bg(page,selector):
    return page.locator(selector).evaluate("e=>getComputedStyle(e).backgroundColor")
def load(page,screen,light=False):
    page.goto('about:blank')
    page.set_content(BASE.replace('STYLE','style="color-scheme:'+('light' if light else 'dark')+'"').replace('SCREEN',screen))
    page.evaluate(SETUP,SKIN)
def assert_roles(page,want):
    for sel,expected in want.items():
        got=role(page,sel)
        assert got==expected,(sel,got,expected)
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=b.new_page(viewport={'width':1180,'height':760})
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    for i,name in enumerate(PAGES):
        load(page,f'data-testid="{name}-page"',i%2==1)
        before=page.locator('#tap').bounding_box()
        page.evaluate('apply()');settle(page)
        assert role(page,'#screen')=='page',(name,role(page,'#screen'))
        assert page.locator('#tap').bounding_box()==before,(name,'layout changed')
        assert bg(page,'#tap')=='rgb(32, 98, 141)',(name,'controls changed')
        page.locator('#tap').click()
        assert page.evaluate('window.clicks')==1
        page.evaluate('clear()')
        assert page.locator('['+ROLE+']').count()==0
        assert bg(page,'#screen')=='rgb(48, 45, 62)'
    print(f'PASS {len(PAGES)} named page fixtures: light/dark, geometry, hit targets and undo')

    load(page,'data-app-shell-page-surface=""')
    page.evaluate("""()=>{const s=document.querySelector('#screen');
      s.insertAdjacentHTML('beforeend','<aside id="secondary" class="panel" data-app-shell-page-sidebar><p>项目资料</p></aside>');}""")
    page.evaluate('apply()');settle(page)
    assert_roles(page,{'#screen':'page','#secondary':'panel'})
    page.evaluate("""()=>{const old=document.querySelector('#screen');
       const fresh=old.cloneNode(true); fresh.removeAttribute('data-app-shell-page-surface'); fresh.removeAttribute('data-mist-surface-role');
       fresh.setAttribute('data-testid','archive-page');old.replaceWith(fresh);}""")
    settle(page)
    assert role(page,'#screen')=='page'
    print('PASS installed semantic shell hooks and root page replacement')

    load(page,'data-testid="projects-page"')
    page.evaluate("""()=>{const root=document.querySelector('#root');
      root.insertAdjacentHTML('beforeend',\u0060<div id="scrim" aria-hidden="true" data-testid="modal-backdrop"></div>
      <div class="overlay" role="dialog" aria-modal="true" id="dlg"><button id="keep">关闭</button>
       <div role="menu" id="menu"><button>菜单</button></div><div role="tooltip" id="tip">帮助</div></div>\u0060);
      document.querySelector('#keep').onclick=e=>e.currentTarget.dataset.clicked='yes';}""")
    page.evaluate('apply()');settle(page)
    assert_roles(page,{'#dlg':'dialog','#menu':'popover','#tip':'popover','#scrim':'scrim'})
    assert bg(page,'#keep')=='rgb(32, 98, 141)'
    page.locator('#keep').click()
    assert page.locator('#keep').get_attribute('data-clicked')=='yes'
    page.evaluate("apply(false,'global-disabled')");settle(page)
    assert page.locator('['+ROLE+']').count()==0
    assert page.locator('canvas[data-mist-canvas]').count()==1
    assert bg(page,'#dlg')=='rgb(34, 27, 49)'
    print('PASS scrim, dialog, menu, tooltip, and reversible off switch')

    load(page,'data-testid="work-page"')
    page.evaluate("""()=>{document.querySelector('#screen').insertAdjacentHTML('beforeend',\u0060
      <section id="editor" class="protected monaco-editor" data-testid="editor-panel"><pre>code</pre></section>
      <iframe id="site" class="protected" title="website" srcdoc="<p>embedded site</p>"></iframe>
      <div id="permission" class="protected" role="dialog" data-testid="permission-dialog">授权或拒绝</div>
      <div id="sample" class="protected" data-message-id="test"><button>Message button</button></div>\u0060);}""")
    page.evaluate('apply()');settle(page)
    for sel in ['#editor','#site','#permission','#sample']:
        assert not role(page,sel),(sel,role(page,sel))
        assert bg(page,sel)=='rgb(19, 30, 61)',(sel,bg(page,sel))
    load(page,'data-testid="settings-page"')
    page.evaluate("""()=>document.body.insertAdjacentHTML('beforeend',
      '<div data-radix-portal><div id="pdlg" role="dialog" class="overlay"><button>普通弹窗</button></div></div>'+
      '<div id="pay" data-testid="checkout-dialog" role="dialog" class="overlay protected">模拟付款层</div>')""")
    payment_bg=bg(page,'#pay')
    page.evaluate('apply()');settle(page)
    assert role(page,'#pdlg')=='dialog'
    assert not role(page,'#pay') and bg(page,'#pay')==payment_bg,(role(page,'#pay'),bg(page,'#pay'),payment_bg)
    page.emulate_media(forced_colors='active')
    page.wait_for_function("!document.querySelector('canvas[data-mist-canvas]') && !document.querySelector('[data-mist-surface-role]')")
    assert page.evaluate('apply()')=='system-colors'
    page.emulate_media(forced_colors='none')
    page.evaluate('apply()');settle(page)
    assert role(page,'#screen')=='page'
    print('PASS guarded app portal, untouched checkout and system high contrast')
    assert not errors,errors
    print('PASS protects editor, iframe, permission UI and message content')
    b.close()
