"""Visual regressions using inspected native attachment and navigation structures."""
import io,sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
old='--negative-control' in sys.argv
BASE='''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:200px;flex:none}.main-surface{flex:1;position:relative;height:100%;min-width:0}
#plugin-scroll{height:100%;overflow:auto}
.shell-yWQKe6[data-sticky]{isolation:isolate;position:sticky;top:0;min-height:130px;padding:18px}
.shell-yWQKe6[data-sticky]::before{content:'';position:absolute;inset:0;z-index:-1;pointer-events:none;background-color:#2e293b}
#outside-header{width:200px;position:absolute;left:0;top:190px}
[role=menu]{position:fixed;left:210px;top:140px;z-index:8;width:200px;min-height:150px;background:#3a3348;border-radius:14px;padding:12px}
[role=menuitem]{display:block;margin:3px;padding:5px;color:white}
#foreign{left:450px;top:140px;background:#512244!important}
.transcriptBackdrop-I_4iC6{position:absolute;inset:50% 0 0;pointer-events:none;}
.combined-vZM0uN{position:absolute;inset:auto 0 0;height:132px;pointer-events:none;background:linear-gradient(to top,#2e293b 55%,transparent);}
[data-dot-composer]{position:absolute;left:200px;right:0;bottom:17px}
.ComposerLayoutRoot-XCKS7O{margin:auto;width:min(calc(100% - 140px),736px);position:relative;}
.ComposerSurface-kBJVbE{position:absolute;inset:0;background:#51495f;border-radius:19px;pointer-events:none;}
[data-composer-body]{position:relative;padding:12px}
textarea{display:block;width:100%;height:54px;outline-offset:3px;background:transparent;color:white;}
.composer-uploads{height:112px}
[data-composer-attachments-scroll-container]{overflow-x:auto;max-width:100%}
[data-composer-attachments-row]{display:flex;gap:10px;min-width:max-content}
.attach{height:100px;width:100px;border-radius:8px;background:#6c4780;color:white;}
#rows{height:900px}
STYLE</style><body><div id=root><aside class=app-shell-left-panel><button id=menu-trigger aria-expanded=true aria-haspopup=menu aria-controls=more>更多</button></aside>
<main class=main-surface>MAIN</main></div>EXTRA</body></html>'''
menu='''<div data-radix-portal><div id=menu-portal-wrapper>
<div role=menu id=more aria-labelledby=menu-trigger>
<button role=menuitem data-sidebar-destination=image class="group/explore-row">图像</button>
<button role=menuitem data-sidebar-destination=tasks class="group/explore-row">定时任务</button>
<button role=menuitem>自定义边栏</button></div></div></div>
<div role=menu id=foreign data-approval><button role=menuitem data-sidebar-destination=image class="group/explore-row">审批原样</button></div>'''
plugin='''<div id=plugin-scroll data-page=plugins><div class="shell-yWQKe6" data-sticky id=plugin-head>
<div class=content-ymUHGU><div class=headerRow-4OaZM9>插件 <input id=plugins-store-page-search aria-label=搜索插件>
<button id=add>添加</button></div><div class=navigation-AqGYXP>插件　技能</div></div></div>
<div id=rows>商品列表
<div id=card class="relative flex flex-col gap-2.5 border rounded-2xl p-2"><a class="absolute inset-0" href="/plugins/example" aria-labelledby=card-title></a>
<div id=card-title>示例插件</div><div class="text-secondary text-codex-description">不透明亮壁纸上的说明</div><button id=card-action style="position:relative">查看</button></div>
<div id=disabled-card class="relative flex flex-col border rounded-2xl" data-disabled><a class="absolute inset-0" href="/plugins/locked" aria-labelledby=locked-title></a><div id=locked-title>不可用</div></div></div></div>'''
compose='''<div class="relative composer-ebIxkP" data-dot-composer=room data-codex-composer-root>
<div class="pointer-events-none transcriptBackdrop-I_4iC6"><div class="background-uNUrfY combined-vZM0uN" id=plate aria-hidden=true></div></div>
<div class=relative><div class=ComposerLayoutRoot-XCKS7O data-composer-surface-variant=default role=presentation>
<div class=ComposerSurface-kBJVbE id=surface></div>
<div id=body data-composer-body data-composer-expandable data-visible-attachments data-composer-layout=multiline>
<div class=composer-uploads><div data-composer-attachments-scroll-container>
<div data-composer-attachments-row><button class=attach data-attachment aria-busy=true>上传中</button><button class=attach data-attachment>附件图</button><button class=attach data-attachment>第三张</button></div></div></div>
<textarea id=prompt-textarea></textarea><button id=send>发送</button></div></div></div></div>'''
setup='''src=>{
 const c=document.createElement('canvas');c.width=210;c.height=140;const g=c.getContext('2d');g.fillStyle='#e8a94f';g.fillRect(0,0,210,140);
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Accent:1,
 Radius:18,Blur:12,GlassOpacity:32,InputGlass:true,TopGlass:false,GlobalSurfaces:true};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...t,...opts},'apply','cross','test');
 window.clear=()=>skin(t,'clear','','test');
 window.styleFor=(sel,part)=>getComputedStyle(document.querySelector(sel),part);
 window.frames=async(n)=>{for(let i=0;i<n;i++)await new Promise(r=>requestAnimationFrame(r));};
}'''
def page_fixture(page,main='',extra='',style=''):
    page.goto('about:blank');page.set_content(BASE.replace('STYLE',style).replace('MAIN',main).replace('EXTRA',extra));page.evaluate(setup,source)
def paint(page,sel,prop='backgroundColor',pseudo=None):
    return page.evaluate('([s,k,p])=>styleFor(s,p)[k]',[sel,prop,pseudo])
def pixels(page):
    im=Image.open(io.BytesIO(page.screenshot())).convert('RGB');w,h=im.size
    return [im.getpixel((w-24,h-y)) for y in (6,58,108)]
def no_band(page):
    line=pixels(page)
    assert line[0][0]>210 and all(max(abs(a-b) for a,b in zip(line[0],p))<=4 for p in line),line
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page=b.new_page(viewport=dict(width=1160,height=760))
    page_fixture(page,plugin,menu)
    startup=paint(page,'#plugin-head',pseudo='::before')
    protected=paint(page,'#foreign')
    native=paint(page,'#more')
    native_card=paint(page,'#card');disabled=paint(page,'#disabled-card');card_rect=page.locator('#card-action').evaluate('e=>[e.offsetLeft,e.offsetTop,e.offsetWidth,e.offsetHeight]')
    page.evaluate('apply({})')
    if old:
        assert paint(page,'#plugin-head',pseudo='::before')==startup
        opaque=paint(page,'#more')
        assert not opaque.startswith('rgba(') and ' / 0.' not in opaque,opaque
    else:
        assert paint(page,'#plugin-head',pseudo='::before')!=startup
        assert paint(page,'#plugin-head','backdropFilter','::before')=='none'
        assert 'blur(' in paint(page,'#more','backdropFilter')
        assert ' / 0.78' in paint(page,'#more') or paint(page,'#more').endswith('0.78)'),paint(page,'#more')
        assert paint(page,'#foreign')==protected
        page.locator('#plugins-store-page-search').focus()
        page.locator('#plugin-scroll').evaluate("e=>{e.scrollTop=250;e.querySelector('#plugin-head').setAttribute('data-scrolled','')}")
        page.locator('#plugins-store-page-search').evaluate("e=>e.remove()")
        page.locator('#plugin-scroll').evaluate("e=>e.removeAttribute('data-page')")
        assert paint(page,'#card')!=native_card
        assert paint(page,'#disabled-card')==disabled
        assert page.locator('#card-action').evaluate('e=>[e.offsetLeft,e.offsetTop,e.offsetWidth,e.offsetHeight]')==card_rect
        assert paint(page,'#plugin-head','backdropFilter','::before')=='none'
        page.locator('#more').evaluate("e=>e.replaceWith(e.cloneNode(true))")
        assert 'blur(' in paint(page,'#more','backdropFilter')
        assert page.evaluate('clear()')=='clean'
        assert paint(page,'#plugin-head',pseudo='::before')==startup
        assert paint(page,'#more')==native
        assert paint(page,'#card')==native_card
        page.evaluate('apply({GlobalSurfaces:false})')
        assert paint(page,'#plugin-head',pseudo='::before')==startup
        assert paint(page,'#more')==native
        print('PASS sticky plugin header when search is hidden, anchored More portal, guarded menu, global toggle and rollback')

    for width,height in [(1160,745),(935,280),(620,305)]:
        page.set_viewport_size(dict(width=width,height=height))
        page_fixture(page,'<article>已有记录</article>',compose)
        # Standalone attachment overlays are represented as a body-level native paint fixture;
        # here labels test exact scoping, not where Electron necessarily portals the normal composer.
        oldplate=paint(page,'#plate','backgroundImage')
        ready=paint(page,'.attach')
        frame=page.locator('#body').bounding_box()
        assert oldplate.startswith('linear-gradient')
        page.evaluate('apply({})')
        if old:
            assert paint(page,'#plate','backgroundImage')==oldplate
            assert paint(page,'#surface')=='rgb(81, 73, 95)'
            continue
        assert paint(page,'#plate','backgroundImage')=='none'
        assert 'blur(' in paint(page,'#surface','backdropFilter')
        assert paint(page,'#surface')!='rgb(81, 73, 95)'
        assert page.locator('#body').bounding_box()==frame
        assert paint(page,'.attach')==ready
        no_band(page)
        page.locator('textarea').fill('不要丢的带附件草稿')
        page.locator('.attach').first.evaluate("e=>{e.removeAttribute('aria-busy');e.textContent='上传完成'}")
        page.locator('#body').evaluate("e=>{e.setAttribute('data-composer-expanded','true');e.style.minHeight='235px'}")
        assert paint(page,'#plate','backgroundImage')=='none'
        no_band(page)
        assert 'blur(' in paint(page,'#surface','backdropFilter')
        assert page.locator('#send').is_enabled()
        assert page.locator('textarea').input_value()=='不要丢的带附件草稿'
        assert page.evaluate('clear()')=='clean'
        assert paint(page,'#plate','backgroundImage')==oldplate
        assert paint(page,'#surface')=='rgb(81, 73, 95)'
        assert page.locator('textarea').input_value()=='不要丢的带附件草稿'
    print('CONFIRMED 2164 fails menu/header and unrecognized tall attachment paint' if old else 'PASS attachment upload→ready→expanded at three sizes; wallpaper pixels, thumbnail paint, send, draft and rollback')
    b.close()
