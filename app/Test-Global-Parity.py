"""Targeted regressions for parity details independently found in the packaged app."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright
source=Path(__file__).with_name('skin.js').read_text(encoding='utf8')
base='''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body{margin:0;height:100%}
#root{height:100%;width:100vw;display:flex}
aside{width:200px;background:#2d2235}
.main-surface{flex:1;position:relative;height:100%;background:#2d2235}
.page{position:absolute;inset:0;padding:12px;background:#453046}
[data-app-shell-surface-backing]{position:absolute;inset:0;background:#342840;pointer-events:none}
[data-app-shell-surface-backing]::after{content:"";position:absolute;inset:0;box-shadow:inset 0 0 0 1px #676165}
[data-app-shell-floating-left-panel]{position:absolute;top:90px;height:320px;left:0;background:#352740;z-index:2}
.floatButton{height:42px;width:134px;background:#352740;color:white}
[data-browser-sidebar-toolbar]{position:absolute;left:40px;right:40px;height:36px;top:160px;background:#49344e}
.frame{height:55px;width:355px;position:absolute;background:#776d7e;border-radius:18px;padding:8px}
textarea{width:75%;height:30px}
[role="dialog"]{position:absolute;z-index:5;top:132px;left:270px;width:240px;height:120px;background:rgb(55,43,78)}
</style><body><div id=root><aside SIDE class=app-shell-left-panel></aside><main class=main-surface>CONTENT</main></div></body></html>'''
hydrate="""source=>{
 window.skin=new Function('location','return ('+source+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=390;c.height=290;const g=c.getContext('2d');
 g.fillStyle='#9b8579';g.fillRect(0,0,390,290);
 window.t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:0,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:25,Side:60,
  Accent:0,Radius:20,Blur:13,GlassOpacity:37,Highlight:true,Hover:true,SideGlass:true,SideBlurRadius:8,SideGlassOpacity:10,TopGlass:true,InputGlass:true};
 window.apply=(opts={})=>skin({...t,...opts},'apply','parity','test');
 window.mist=()=>document.getElementById('test');
}"""
def init(page,content,hidden=False):
    page.goto('about:blank')
    page.set_content(base.replace('SIDE','hidden' if hidden else '').replace('CONTENT',content))
    page.evaluate(hydrate,source)
def wait(page):
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")
def css(page,sel,prop,pseudo=None):
    return page.locator(sel).evaluate("(e,a)=>getComputedStyle(e,a[1])[a[0]]",[prop,pseudo])
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=browser.new_page(viewport={'width':1100,'height':760})
    init(page,'<div class=page data-testid="settings-page">设置<br><button>选项</button></div>')
    assert page.evaluate('apply()')=='no-composer'
    init(page,'<div class=page data-testid="work-page">工作<br><button>选项</button></div>')
    assert page.evaluate('apply()')=='noinput'
    print('PASS settings need no composer, work missing composer still reported')

    init(page,'''<div data-app-shell-surface-backing aria-hidden=true id=back></div>
       <div class=page data-testid="library-page"><article>资料</article>
       <aside data-app-shell-floating-left-panel id=float><button class=floatButton id=active data-app-action-sidebar-thread-selected=true>选中记录</button></aside>
       <div data-browser-sidebar-toolbar=true id=nav><button>地址栏</button></div></div>''',True)
    before=css(page,'#back','boxShadow','::after')
    assert page.evaluate('apply()')=='no-composer'
    assert page.locator('#back').get_attribute('data-mist-surface-role')=='page'
    assert css(page,'#back','boxShadow','::after')==before and before!='none'
    assert page.evaluate("mist().mistMeasure().split(',')[2]")=='0'
    assert page.locator('#float').get_attribute('data-mist-surface-role')=='panel'
    assert page.locator('#nav').get_attribute('data-mist-surface-role')=='panel'
    assert css(page,'#active','boxShadow')!='none'
    print('PASS decorative backing hairline, floating sidebar width, selected thread, browser framing')

    init(page,'<article>会话</article><div data-codex-composer-root data-dot-composer="id" data-composer-body class=frame style="left:55px;top:170px"><textarea></textarea><button>发送</button></div>')
    assert page.evaluate('apply()')=='ok'
    assert 'blur(13px)' in css(page,'[data-codex-composer-root]','backdropFilter')
    c=page.context.new_cdp_session(page)
    c.send('Emulation.setEmulatedMedia',{'features':[{'name':'prefers-reduced-transparency','value':'reduce'}]})
    page.wait_for_function("matchMedia('(prefers-reduced-transparency: reduce)').matches && getComputedStyle(document.querySelector('[data-codex-composer-root]')).backdropFilter==='none'")
    assert page.evaluate("mist().mistCheck()")=='ok'
    c.send('Emulation.setEmulatedMedia',{'features':[]})
    page.wait_for_function("getComputedStyle(document.querySelector('[data-codex-composer-root]')).backdropFilter.includes('blur(')")
    c.detach()
    print('PASS respects reduced transparency dynamically without false composer errors')

    init(page,'<article>主页面</article><div role=dialog id=modal>普通弹窗</div>')
    initial=css(page,'#modal','backgroundColor')
    page.evaluate('apply()')
    assert page.locator('#modal').get_attribute('data-mist-surface-role')=='dialog'
    page.locator('#modal').evaluate("e=>e.setAttribute('data-stripe-checkout-dialog','')")
    page.wait_for_function("!document.querySelector('#modal').hasAttribute('data-mist-surface-role')")
    assert css(page,'#modal','backgroundColor')==initial
    print('PASS recycled dialog switches back to native when marked checkout')

    init(page,'''<article>会话</article>
      <div class="frame composer-surface-chrome" id=left style="left:30px;top:170px"><textarea></textarea><button>发送</button></div>
      <div class="frame composer-surface-chrome" id=right style="left:445px;top:360px"><textarea></textarea><button>发送</button></div>''')
    page.evaluate('apply()');wait(page)
    page.locator('#left textarea').focus();wait(page)
    x1=page.evaluate("Number(mist().mistMeasure().split(',')[5])")
    page.locator('#right textarea').focus();wait(page)
    x2=page.evaluate("Number(mist().mistMeasure().split(',')[5])")
    assert x2>x1+100,(x1,x2)
    print('PASS focused composer geometry updates on focus-only changes')
    browser.close()
