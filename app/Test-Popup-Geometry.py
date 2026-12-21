"""Offline regressions: painted wallpaper must not recrop for accessibility-only menu lifecycle."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright

source=Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
baseline='--baseline-2172' in sys.argv
html='''<!doctype html><html data-codex-window-type=electron style="color-scheme:dark"><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex}
.app-shell-left-panel{width:220px;flex:none;background:#333;color:white}
.main-surface{flex:1;min-width:0;position:relative;background:#222;color:white}
#top{height:62px;position:absolute;inset:0 0 auto;background:#424242}
#dock{width:280px;flex:none;color:white;background:#555}
#menu,#dlg,#hint,#choices{position:fixed;z-index:100;top:80px;left:30px;background:#383852;color:white;min-width:150px;padding:10px}
#side[hidden],#dock[hidden]{display:none}
</style>
<body><div id=root><aside id=side class=app-shell-left-panel><button id=recent>Recent conversation</button></aside>
<main id=main class=main-surface data-app-shell-main-pane><header data-app-shell-header-toolbar id=top>Header</header></main>
<aside id=dock hidden data-app-shell-focus-area=right-panel>
<div data-app-shell-tabs=true><div role=tabpanel data-app-shell-tab-panel-controller data-tab-id=file>File dock</div></div></aside>
</div></body></html>'''
setup='''src=>{
const c=document.createElement('canvas');c.width=840;c.height=300;
const g=c.getContext('2d');
for(let x=0;x<c.width;x+=12)for(let y=0;y<c.height;y+=12){
  g.fillStyle='rgb('+((x*7+y*3)%255)+','+((x*2+y*11)%255)+','+((x*13+y*7)%255)+')';
  g.fillRect(x,y,12,12)
}
const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:1,Zoom:115,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,
Accent:1,Radius:14,Blur:12,GlassOpacity:28,InputGlass:true,TopGlass:true,GlobalSurfaces:true};
theme.Panel=theme.Picture;
const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
window.apply=(opts={})=>skin({...theme,...opts},'apply','popup-geometry-fixture','test');
window.clear=()=>skin(theme,'clear','','test');
window.frames=async()=>{for(let i=0;i<7;i++)await new Promise(r=>requestAnimationFrame(r));};
window.read=()=>{
 const st=[...document.querySelectorAll('style')].find(n=>n.mistCanvas), c=st.mistCanvas;
 const ctx=c.getContext('2d'),out=[];
 for(let x=.16;x<.98;x+=.067)for(let y=.055;y<.95;y+=.13)
   out.push([...ctx.getImageData(Math.floor(c.width*x),Math.floor(c.height*y),1,1).data]);
 return [st.mistMeasure()?.split(',').slice(0,5).map(Number),out];
};
window.rects=()=>['root','side','main','top','dock'].map(id=>{const r=document.getElementById(id).getBoundingClientRect();return [r.x,r.y,r.width,r.height]});
let obscured=[];
window.openOverlay=(kind,scope='root',state='aria-hidden')=>{
 const wrapper=document.createElement('div');wrapper.id='overlay';wrapper.setAttribute('data-radix-portal','');
 if(state==='inert')wrapper.style.cssText='position:fixed;inset:0;z-index:105;pointer-events:auto';
 const n=document.createElement(kind==='dialog'?'dialog':'div');n.id=kind==='dialog'?'dlg':kind==='tooltip'?'hint':kind==='listbox'?'choices':'menu';n.setAttribute('role',kind);
 if(kind==='dialog')n.setAttribute('aria-modal','true');
 if(kind==='menu'){n.innerHTML='<button role=menuitem>Rename</button><button role=menuitem>Archive</button>';}
 else{n.innerHTML='<button>Close overlay</button>';}
 n.firstElementChild.addEventListener('click',()=>{window.clicked=true;closeOverlay()});
 wrapper.append(n);document.body.append(wrapper);
 if(kind==='dialog')n.showModal();
 if(scope!=='none') for(const id of scope.split('+')) {
  const e=document.getElementById(id);
  obscured.push([e,state,e.getAttribute(state)]);
  e.setAttribute(state,state==='inert'?'':'true');
 }
 if(kind!=='tooltip')n.firstElementChild.focus();
};
window.closeOverlay=()=>{
 for(const [e,state,old] of obscured){if(old===null)e.removeAttribute(state);else e.setAttribute(state,old)}
 obscured=[];
 document.getElementById('overlay')?.remove();
 if(!document.getElementById('side').hidden)document.getElementById('recent').focus();
};
document.getElementById('recent').addEventListener('contextmenu',e=>{e.preventDefault();openOverlay('menu')});
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&document.getElementById('overlay')){e.preventDefault();closeOverlay()}});
}'''
def measure(p):
    return p.evaluate('read()')
def frames(p):
    p.evaluate('frames()')
def verify(p, global_on, generic=False):
    p.set_content(html.replace('<header data-app-shell-header-toolbar id=top>Header</header>','<div id=top>Unlabelled header</div>') if generic else html)
    p.evaluate(setup,source)
    p.evaluate('o=>apply(o)',{'GlobalSurfaces':global_on})
    frames(p)
    native=measure(p)
    rect=p.evaluate('rects()')
    assert native[0] and native[0][2]==220,(native[0],rect)
    p.locator('#recent').click(button='right')
    p.locator('[role=menuitem]').first.focus()
    frames(p)
    now=measure(p)
    assert p.evaluate('rects()')==rect
    if baseline:
        assert now!=native and now[0][2]==0,(global_on,native[0],now[0])
        assert now[1]!=native[1]
        print(f'CONFIRMED 2172 right-click alters crop without geometry change: {native[0]} -> {now[0]} GlobalSurfaces={global_on}')
    else:
        assert now==native,(global_on,native[0],now[0],now[1]==native[1])
        assert p.locator('#root').get_attribute('aria-hidden')=='true'
    p.keyboard.press('Escape');frames(p)
    assert p.locator('#root').get_attribute('aria-hidden') is None
    assert p.evaluate('document.activeElement.id')=='recent'
    assert measure(p)==native
    if baseline:return
    for kind,scope,attr in [('menu','side','aria-hidden'),('menu','main','aria-hidden'),('menu','root','inert'),
                            ('listbox','side+main','aria-hidden'),('tooltip','none','aria-hidden'),('dialog','root','aria-hidden')]:
        p.evaluate('args=>openOverlay(...args)',[kind,scope,attr]);frames(p)
        got=measure(p)
        assert p.evaluate('rects()')==rect,(kind,p.evaluate('rects()'),rect)
        assert got==native,(kind,scope,attr,got[0],native[0],got[1]==native[1])
        p.keyboard.press('Escape');frames(p)
        assert measure(p)==native
    p.evaluate("openOverlay('menu','root','inert')")
    p.locator('[role=menuitem]').first.click();frames(p)
    assert p.evaluate('clicked') and measure(p)==native
    # While a modal is still open, a real responsive resize/visibility change must still repaint.
    p.evaluate("openOverlay('menu','root','inert')")
    p.evaluate("document.querySelector('#side').style.width='290px'");frames(p)
    wider=measure(p)
    assert wider[0][2]==290 and wider[1]!=native[1],(native[0],wider[0])
    p.evaluate("document.querySelector('#side').hidden=true");frames(p)
    hidden=measure(p)
    assert hidden[0][2]==0 and hidden[1]!=wider[1],(wider[0],hidden[0])
    p.keyboard.press('Escape');frames(p)
    assert measure(p)==hidden
    p.evaluate("document.querySelector('#side').hidden=false;document.querySelector('#side').style.width=''");frames(p)
    assert measure(p)==native
    p.evaluate("document.querySelector('#dock').hidden=false");frames(p)
    docked=measure(p)
    assert p.evaluate("document.querySelector('#main').getBoundingClientRect().width")<rect[2][2]
    # The app intentionally shares window wallpaper with the preview; keep seam/crop stable.
    assert docked==native,(docked[0],native[0])
    p.evaluate("openOverlay('menu','root','aria-hidden')");frames(p)
    assert measure(p)==docked
    p.keyboard.press('Escape');p.evaluate("document.querySelector('#dock').hidden=true");frames(p)
    assert measure(p)==native
    size=p.viewport_size
    p.set_viewport_size({'width':size['width']-150,'height':size['height']-70});frames(p)
    shrunk=measure(p)
    assert shrunk[0][:2]==[size['width']-150,size['height']-70] and shrunk[1]!=native[1]
    p.set_viewport_size(size);frames(p)
    assert measure(p)==native
    assert p.evaluate('clear()')=='clean'
    assert not p.locator('[data-mist-canvas]').count()

def verify_catalog(p):
    p.set_content(html)
    p.evaluate(setup,source)
    p.evaluate("""()=>{
      const m=document.getElementById('main');
      m.dataset.page='library';
      m.insertAdjacentHTML('beforeend','<div id=catalog data-app-shell-inline-page-header><div id=sticky class=shell-yWQKe6 data-sticky style="position:sticky;top:0;height:126px"><input id=library-search-r47 placeholder=Search><button>Action</button></div></div>');
      document.head.insertAdjacentHTML('beforeend','<style>#sticky::before{content:"";position:absolute;inset:0;background:#695689;pointer-events:none}</style>');
    }""")
    p.evaluate('apply()');frames(p)
    core=measure(p)
    pseudo=lambda: p.locator('#sticky').evaluate("e=>getComputedStyle(e,'::before').backgroundColor")
    tint=pseudo()
    assert tint!='rgb(105, 86, 137)',tint
    for attr in ('aria-hidden','inert'):
        p.evaluate("a=>openOverlay('menu','root',a)",attr);frames(p)
        assert measure(p)==core,(attr,core[0],measure(p)[0],measure(p)[1]==core[1])
        assert pseudo()==tint
        p.keyboard.press('Escape');frames(p)
        assert measure(p)==core
    assert p.evaluate('clear()')=='clean' and pseudo()=='rgb(105, 86, 137)'

with sync_playwright() as pw:
    chromium=pw.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for dpr in (1,1.25):
        c=chromium.new_context(viewport={'width':1200,'height':820},device_scale_factor=dpr)
        p=c.new_page()
        for global_on in (True,False):
            verify(p,global_on)
            if not baseline:verify(p,global_on,generic=True)
        if not baseline:verify_catalog(p)
        print(f'PASS popup or baseline at scale {dpr}')
        c.close()
    chromium.close()

