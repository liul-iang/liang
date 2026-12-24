"""Long-run synthetic UI regression. Uses only generated HTML and local Chromium."""
import argparse
import hashlib
import itertools
import json
import random
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from playwright.sync_api import sync_playwright

ap=argparse.ArgumentParser()
ap.add_argument('browser')
ap.add_argument('--seconds',type=int,default=120)
ap.add_argument('--min-cases',type=int,default=60)
ap.add_argument('--seed',type=int,default=2161)
args=ap.parse_args()
source=(Path(__file__).resolve().parents[1]/'app/skin.js').read_text(encoding='utf8')
rng=random.Random(args.seed)
def stamp(): return datetime.now(timezone.utc).isoformat(timespec='seconds')
def emit(event,**fields):
    print(json.dumps(dict(event=event,utc=stamp(),**fields),ensure_ascii=False,sort_keys=True),flush=True)
BASE='''<!doctype html><html data-codex-window-type="electron" style="color-scheme:SCHEME"><meta charset=utf-8><style>
*{box-sizing:border-box} html,body{margin:0;height:100%}
#root{display:flex;height:100%;background:#352c4a}
.app-shell-left-panel{width:SIDEpx;flex:none;background:#302745}
.main-surface{height:100%;flex:1;position:relative;background:#302745}
[data-app-shell-fade]{position:absolute;inset:0 0 auto;height:52px;pointer-events:none;background-image:linear-gradient(#501470,transparent)!important}
.thread-scroll-container{position:absolute;inset:0;overflow:auto;mask-image:linear-gradient(#000,#000)}
.background-uNUrfY{position:absolute;inset:auto 0 0;height:84px;background:linear-gradient(transparent,#41116b);pointer-events:none}
.footer-A8ZvKV{position:absolute;inset:auto 0 0;height:112px}
.footer-A8ZvKV:has([data-composer-body])::before{content:"";position:absolute;inset:0;background-image:linear-gradient(transparent,#49196a);pointer-events:none}
.footer-A8ZvKV:has([data-composer-body])::after{content:"";position:absolute;bottom:0;left:0;right:0;height:22px;background:#49196a;pointer-events:none}
[data-thread-composer-backdrop]{position:absolute;inset:auto 44px 20px;background:#472760;z-index:2}
.composer-surface-chrome{height:48px;background:#595364;border-radius:14px;padding:6px}
textarea{width:76%;height:31px;background:transparent;color:inherit}
button{min-width:70px;height:30px;background:#216a86;color:white}
article{margin:70px 30px 4px}
.thread-pane{position:relative;height:100%;padding:16px;background:#302745}
.message-list{display:grid;gap:10px}
.message-row{margin:4px;min-height:40px}
.message-bubble{display:inline-block;padding:5px 8px;background:rgb(75,61,97)}
.assistant-bubble{background:transparent}
.protected{background:rgb(35,52,68)}
.panel{position:absolute;inset:0;background:#302745;padding:15px}
dialog,[role=dialog],[role=tooltip]{position:absolute;inset:60px auto auto 30px;background:#2a213b}
</style><body><div id=root><aside class=app-shell-left-panel><button id=nav data-app-action-sidebar-thread-selected=true>项目</button></aside>
<main class=main-surface>BODY</main></div></body></html>'''
THREAD='''<div class="group/thread-scroll-layout" style="height:100%;position:relative">
<div id=fade data-app-shell-fade aria-hidden=true></div><div class=thread-scroll-container>
<article data-message-id=sample>有记录的对话</article><div class=background-uNUrfY aria-hidden=true></div></div>
<footer id=footer class=footer-A8ZvKV><div data-thread-scroll-footer=true><div data-thread-composer-backdrop data-pip-obstacle=thread-footer>
<div class=composer-surface-chrome data-composer-body><textarea id=prompt-textarea></textarea><button>发送</button></div></div></div></footer></div>'''
NEW='''<article>新对话</article><div class=composer-surface-chrome style="position:absolute;left:15%;right:15%;top:44%">
<textarea id=prompt-textarea></textarea><button>发送</button></div>'''
DOT='''<div class=messaging-root style="height:100%"><div class=thread-pane><div class=message-list>
<article class="message-row self" data-message-id="u"><div class=message-bubble-wrap><div class=message-bubble-content><div class="message-surface message-bubble-surface"><div class=message-bubble id=user>消息</div></div></div></div></article>
<article class="message-row assistant" data-message-id="a" data-dot-message="true"><div class=message-bubble-wrap><div class=message-bubble-content><div class="message-surface message-bubble-surface"><div class="message-bubble assistant-bubble" id=reply>回复</div></div></div></div></article>
<article class="message-row self" data-message-id="attachment"><div class=message-bubble-wrap><div class=message-bubble-content><div class=message-bubble-surface><div class=message-bubble id=attachment><span data-attachment>附件卡</span></div></div></div></div></article>
</div><div class=composer-disclaimer>状态提示</div></div></div>'''
PAGES=('settings','library','projects','project','search','work','onboarding','welcome','empty','error',
       'plugins','apps','gpts','resources','archive','history','workspace','help','notifications',
       'space','spaces','dots','skills','scheduled','inbox','sites','pull-requests','remote-connections','diff','plan-summary')
OVERLAY='''<article>会话</article><div role=dialog id=ordinary><button>普通弹窗</button></div>
<div role=dialog id=approval data-stripe-checkout-dialog class=protected style="left:85px;top:220px"><button>受保护控件</button></div>
<div id=filedrop data-chatgpt-file-drop-overlay class=protected>文件</div>
<div role=menu data-popcorn-context-menu id=spreadsheet class=protected>表格菜单</div>'''
SETUP="""([source,p])=>{
 window.fn=new Function('location','return ('+source+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=256;c.height=136;
 const g=c.getContext('2d');g.fillStyle=p.image;g.fillRect(0,0,256,136);
 g.fillStyle='#648671';g.fillRect(20,50,110,40);
 window.theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:p.mode,Zoom:p.zoom,Fit:p.fit,Position:p.pos,
  PanX:p.pan,PanY:-p.pan,Veil:p.veil,Side:p.side,SideGlass:p.sideGlass,SideBlurRadius:p.sideBlur,SideGlassOpacity:p.sideAlpha,
  Accent:p.accent,Blur:p.blur,GlassOpacity:p.alpha,InputGlass:p.glass,TopGlass:p.top,TintBubble:p.tint,Reading:p.reading,
  Radius:p.radius,GlobalSurfaces:p.globalLayer,Highlight:p.highlight,Hover:p.hover,Divider:p.divider};
 if(p.mode===1)window.theme.Panel=window.theme.Picture;
 window.run=()=>fn(window.theme,'apply','soak','test');
 window.clear=()=>fn(null,'clear','','test');
 window.bg=(selector,prop='backgroundColor',pseudo=null)=>{const el=document.querySelector(selector);return el?getComputedStyle(el,pseudo)[prop]:null;};
}"""
def capture(page):
    return page.evaluate("""()=>({canvas:document.querySelectorAll('canvas[data-mist-canvas]').length,
      marker:document.querySelectorAll('[data-mist-thread-edge],[data-mist-dot-bubble],[data-mist-surface-role]').length,
      fade:bg('#fade','backgroundImage'),foot:bg('#footer','backgroundImage','::before'),
      mask:bg('.thread-scroll-container','maskImage'),nav:bg('#nav'),dot:bg('#user'),
      reply:bg('#reply'), attachment:bg('#attachment'), checkout:bg('#approval'), filedrop:bg('#filedrop'),
      sheet:bg('#spreadsheet'), pressed:!!document.querySelector('#nav')})""")
def make(n):
    return dict(kind=('thread','dot','page','overlay','new','thread','dot','page')[n%8],
      name=PAGES[(n//8+n)%len(PAGES)],w=rng.randint(780,1690),h=rng.randint(495,1005),width=rng.randrange(175,320),
      dpr=[1,1.25,1.5,2][n//12%4],system=(n%31==30),reduce=n%7==6,
      scheme=['light','dark'][(n//2)%2],image=['#ad8d7b','#345b75','#9e74b8','#a5b59a'][n%4],
      mode=n//3%3,zoom=rng.randrange(100,185),fit=n//5%3,pos=n%3,pan=rng.uniform(-.3,.3),veil=rng.randrange(5,85),
      side=rng.randrange(0,85),sideGlass=bool(n%2),sideBlur=rng.randrange(0,17),sideAlpha=rng.randrange(8,48),
      accent=n%4,blur=rng.randrange(0,16),alpha=rng.randrange(25,80),glass=bool(n//4%2),top=bool(n//3%2),
      tint=bool(n//2%2),reading=[0,8,20,48][n//4%4],radius=rng.randrange(8,27),globalLayer=bool(n//6%2),
      highlight=bool(n//5%2),hover=bool(n//7%2),divider=bool(n//11%2))
start=time.monotonic()
failures=0
counts={}
samples=[]
ctx=None
current_dpr=None
emit('begin',seed=args.seed,seconds=args.seconds,min_cases=args.min_cases,skin_sha256=hashlib.sha256(source.encode()).hexdigest())
with sync_playwright() as pw:
    b=pw.chromium.launch(executable_path=args.browser,args=['--no-sandbox'])
    n=0
    last_report=start
    while time.monotonic()-start<args.seconds or n<args.min_cases:
        p=make(n)
        if p['dpr']!=current_dpr or n%240==0:
            if ctx:ctx.close()
            ctx=b.new_context(device_scale_factor=p['dpr'])
            page=ctx.new_page()
            current_dpr=p['dpr']
            errors=[]
            page.on('pageerror',lambda e:errors.append(str(e)))
        try:
            errors.clear()
            page.set_viewport_size({'width':p['w'],'height':p['h']})
            page.emulate_media(forced_colors='active' if p['system'] else 'none',color_scheme=p['scheme'])
            c=page.context.new_cdp_session(page)
            try:
                c.send('Emulation.setEmulatedMedia',{'features':[
                   {'name':'prefers-reduced-transparency','value':'reduce' if p['reduce'] else 'no-preference'},
                   {'name':'forced-colors','value':'active' if p['system'] else 'none'},
                   {'name':'prefers-color-scheme','value':p['scheme']}]})
            finally:c.detach()
            k=p['kind']
            if k=='dot' and n%19==0:k='dot-history'
            body={'thread':THREAD,'new':NEW,'dot':DOT,'overlay':OVERLAY}.get(k)
            if k=='dot-history':
                older=''.join('<article class="message-row self" data-message-id="old%d"><div class="message-bubble-surface"><div class="message-bubble" id="old%d">历史消息</div></div></article>'%(j,j)
                               for j in range(200+n%197))
                body=DOT.replace('<div class=message-list>','<div class=message-list>'+older,1)
            if body is None:body='<section class=panel data-testid="'+p['name']+'-page"><h1>页面</h1><button>操作</button><article>示例</article></section>'
            page.set_content(BASE.replace('SCHEME',p['scheme']).replace('SIDE',str(p['width'])).replace('BODY',body))
            page.evaluate(SETUP,[source,p])
            before=capture(page)
            status=page.evaluate('run()')
            after=capture(page)
            assert not errors,errors
            if p['system']:
                assert status=='system-colors' and after['canvas']==0 and after['marker']==0,(status,after)
            else:
                assert status in ('ok','ok:paused','ok:degraded','noinput','no-composer'),status
                assert after['canvas']==1,after
                if k=='thread':
                    assert after['fade']=='none' and after['foot']=='none' and after['mask']==before['mask'],(before,after)
                if k=='new':
                    assert not page.locator('[data-mist-thread-edge]').count()
                if k in ('dot','dot-history'):
                    assert page.locator('#user').get_attribute('data-mist-dot-bubble')==('outgoing' if p['tint'] else None)
                    assert page.locator('#reply').get_attribute('data-mist-dot-bubble')==('incoming' if p['reading'] else None)
                    assert after['attachment']==before['attachment']
                    if k=='dot-history':assert page.locator('#old0').get_attribute('data-mist-dot-bubble')==('outgoing' if p['tint'] else None)
                for field in ('checkout','filedrop','sheet'):
                    assert after[field]==before[field],(field,before,after)
                if k=='page':
                    assert bool(page.locator('[data-mist-surface-role="page"]').count())==p['globalLayer']
            assert page.evaluate('clear()')=='clean'
            off=capture(page)
            assert off==before,(before,off)
            assert not errors,errors
            counts[k]=counts.get(k,0)+1
        except Exception as e:
            failures+=1
            if len(samples)<30:
                samples.append({'case':n,'layout':p,'error':str(e)})
                emit('case_failure',**samples[-1])
            if failures>=100:
                emit('budget_expired',cases=n+1,passed=counts,failures=failures,elapsed=round(time.monotonic()-start,1))
                sys.exit(1)
        n+=1
        if time.monotonic()-last_report>=35:
            emit('checkpoint',cases=n,passed=counts,failures=failures,elapsed=round(time.monotonic()-start,1))
            last_report=time.monotonic()
    b.close()
emit('end',cases=n,passed=counts,failures=failures,elapsed=round(time.monotonic()-start,1))
raise SystemExit(1 if failures else 0)
