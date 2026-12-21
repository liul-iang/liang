"""Compare smooth catalog headers, real edge pixels, and route isolation."""
import io,sys
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright
source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
old='--baseline-check' in sys.argv
base='''<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:225px;flex:none}.main-surface{position:relative;flex:1;height:100%;min-width:0}
[data-app-shell-inline-page-header]{height:100%;overflow:auto;position:relative;}
.shell-yWQKe6{position:sticky;top:0;isolation:isolate;min-height:126px;padding:12px 42px;}
.shell-yWQKe6::before{content:"";inset:0;position:absolute;z-index:-1;background:#302a40;pointer-events:none;}
#app-toolbar{position:absolute;inset:0 0 auto;height:44px;pointer-events:none}
#body{height:1120px;padding:6px;position:relative}
[data-library-item],#plugin-card{margin:16px 40px;width:440px;min-height:70px;}
.image-black{width:190px;height:60px;background:#151515;margin:15px 40px}
</style><body><div id=root><aside class=app-shell-left-panel></aside><main class=main-surface>
<div id=app-toolbar data-app-shell-header-toolbar aria-hidden=true></div>
<div data-app-shell-inline-page-header id=catalog SCENE>
<div class=shell-yWQKe6 data-sticky id=head><div class=headerRow-4OaZM9><input id=SEARCH aria-label=搜索><button id=action>操作</button></div><div class=navigation-AqGYXP>全部 · 页面</div></div>
<div id=body>CONTENT</div></div></main></div></body></html>'''
plugin='<div id=plugin-card class="relative flex flex-col border rounded-2xl"><a class="absolute inset-0" aria-labelledby=title href="/plugins/sample"></a><span id=title>插件</span></div>'
library='<div data-library-item><button>打开资料</button></div><div class=image-black id=thumbnail>模板原图</div>'
setup='''src=>{
 const c=document.createElement('canvas');c.width=1170;c.height=740;const g=c.getContext('2d');
 g.fillStyle='#fafafa';g.fillRect(0,0,c.width,c.height);
 g.fillStyle='#30265a';for(let x=0;x<c.width;x+=20){g.fillRect(x,0,7,c.height)}
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:2,Position:1,PanX:0,PanY:0,Veil:0,
 Side:100,Accent:1,Radius:18,Blur:18,GlassOpacity:38,InputGlass:false,TopGlass:true,GlobalSurfaces:true};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...t,...opts},'apply','catalog','test');window.clear=()=>skin(t,'clear','','test');
 window.s=(sel,part)=>getComputedStyle(document.querySelector(sel),part);
}'''
def px(page):
    im=Image.open(io.BytesIO(page.screenshot())).convert('RGB');w,h=im.size;dpr=page.evaluate('devicePixelRatio')
    return [im.getpixel((round(x*dpr),round(y*dpr))) for y in (15,70,110) for x in range(850,965,2)]
def install(page,kind,guard=''):
    document=base.replace('SCENE',guard).replace('SEARCH','plugins-store-page-search' if kind=='plugin' else 'library-search-r47')
    document=document.replace('CONTENT',plugin if kind=='plugin' else library)
    page.goto('about:blank');page.set_content(document);page.evaluate(setup,source)
def values(page):
    return page.evaluate("['#head','#thumbnail'].map(q=>document.querySelector(q)?[s(q).backgroundColor,s(q,'::before').backgroundColor,s(q,'::before').backdropFilter]:null)")
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for dpr in (1,1.25,1.5,2):
        ctx=b.new_context(viewport=dict(width=1170,height=740),device_scale_factor=dpr)
        page=ctx.new_page()
        for kind in ('plugin','library'):
            install(page,kind)
            native=values(page)
            action=page.locator('#action').bounding_box()
            page.evaluate('apply({TopGlass:false})')
            without=px(page)
            tinted=values(page)
            page.evaluate('apply({TopGlass:true})')
            with_top=px(page)
            if old:
                if kind=='plugin':assert tinted[0][2]=='blur(12px)' and with_top!=without
                if kind=='library':assert tinted[0][1]==native[0][1]
                continue
            assert tinted[0][1]!=native[0][1] and ' / 0.6' in tinted[0][1] and tinted[0][2]=='none',tinted
            assert with_top==without,(dpr,kind)
            assert page.locator('#action').bounding_box()==action and page.locator('#action').is_enabled()
            if kind=='library':assert values(page)[1]==native[1]
            page.locator('input').evaluate('e=>e.remove()')
            page.locator('#catalog').evaluate("e=>e.scrollTop=120")
            assert values(page)[0][1]==tinted[0][1]
            page.evaluate('clear()');assert values(page)==native
            page.evaluate('apply({GlobalSurfaces:false})');assert values(page)==native
        ctx.close()
    if old:
        print('CONFIRMED 2166 Library header stays solid; Plugins combines authored blur and canvas toolbar blur')
    else:
        page=b.new_page(viewport=dict(width=1170,height=740))
        for scope in ['data-library-share','data-file-preview','role=dialog']:
            install(page,'library',scope)
            before=values(page)
            page.evaluate('apply({})')
            assert values(page)==before
        # A Space starts with the same header component, but it is not sticky.
        install(page,'library')
        page.locator('#head').evaluate("e=>e.removeAttribute('data-sticky')")
        page.locator('#catalog').evaluate("e=>e.setAttribute('data-space-home-shell','')")
        before=values(page)
        page.evaluate('apply({})')
        assert values(page)==before
        # Same window dimensions: dropping the directory identity must restore
        # ordinary TopGlass, and revisiting must redraw the crisp catalog band.
        install(page,'plugin')
        page.evaluate('apply({TopGlass:true})')
        crisp=px(page)
        page.locator('#head').evaluate("e=>e.removeAttribute('data-sticky')")
        page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(r))))")
        trimmed=px(page)
        assert trimmed!=crisp
        page.locator('#head').evaluate("e=>e.setAttribute('data-sticky','')")
        page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(r))))")
        assert px(page)==crisp
        print('PASS four DPI: Plugins and Library sharp aligned pixels, stable scroll/missing search, controls, native dark artwork, share/file guards and undo')
    b.close()
