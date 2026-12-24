'''Offline stability test for conversation paint while native recent menu accessibility-masks the lane.'''
from pathlib import Path
import sys
from playwright.sync_api import sync_playwright

source = Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
baseline = '--baseline-2173' in sys.argv
baseline2174 = '--baseline-2174' in sys.argv
positive = ['#assistant','#regular','#mixed-text','#options','#chip','#direct-file','#outer-file','#legacy','#work-option','#work-file']
protected = ['#outgoing','#system','#rich','#signin','#browser','#modal-card','#preview-card','#nested-file','#library','#choice']

html='''<!doctype html><html data-codex-window-type=electron><meta charset=utf-8>
<style>
:root{color-scheme:light dark}*{box-sizing:border-box}html,body,#root{height:100%;margin:0}
#root{display:flex}.app-shell-left-panel{width:160px}.main-surface{flex:1;position:relative;min-width:0}
.message-list,.thread-scroll-container{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:5px;margin:8px}
[id]{scroll-margin:20px}
.plate{background:#805bab;border-radius:12px;min-height:32px;padding:4px}
#outer-file{height:42px}#outer-file .plate{min-height:30px}
.thread-scroll-container,[data-thread-composer-backdrop]{min-height:64px}
#native-modal{width:260px;height:90px}button{min-height:20px}
</style>
<body><div id=root><aside class=app-shell-left-panel><button id=recent>Recent conversation</button></aside><main class=main-surface data-app-shell-main-pane>
<div class=messaging-root><div class=message-list>
<article class="message-row assistant" data-message-id=a><div class=message-bubble-surface><div id=assistant class="message-bubble plate"><span>Assistant text</span></div></div></article>
<article class="message-row assistant" data-message-id=b><div class=message-bubble-surface>
<div id=mixed-text class="message-bubble plate">Reply text beside files</div></div>
<div id=outer-file data-dot-file-card class=plate><div><div id=nested-file class="group/resource-card" style="background:transparent"><button id=open-file>Open generated file</button></div></div></div></article>
<article class="message-row self" data-message-id=own><div class=message-bubble-surface><div id=outgoing class="message-bubble plate">User message</div></div></article>
<article class="message-row system-message" data-message-id=sys><div class=message-bubble-surface><div id=system class="message-bubble plate">System</div></div></article>
<article class="message-row assistant" data-message-id=rich><div class=message-bubble-surface><div id=rich class="message-bubble plate" data-orbit-message-parts><pre>Native rich text</pre></div></div></article>
<div id=options class=plate data-dot-request-card=compact><div role=group><button id=choice data-option-picker-choice data-dot-request-action>Choose</button></div></div>
<div id=signin class=plate data-dot-request-card=sign-in><div role=group><button data-option-picker-choice data-dot-request-action>Sign in</button></div></div>
<div id=browser class=plate data-dot-request-card=browser><div role=group><button data-option-picker-choice data-dot-request-action>Continue</button></div></div>
<div id=chip class="plate group/resource-card" data-dot-file-chip><button>Open chip</button></div>
<div id=direct-file class="plate group/resource-card" data-dot-file-card><button>Open file</button></div>
<div id=legacy class="plate attachment-card attachment-document"><button class=attachment-document-open data-action=open-attachment>Open legacy</button></div>
<div id=theme-dialog role=dialog style="position:absolute;right:12px;top:9px;width:210px;height:68px;background:#628438"><button>Ordinary dialog</button></div>
<dialog id=native-modal data-approval><div id=modal-card class="plate group/resource-card" data-dot-file-card>Native dialog</div></dialog>
<div class=reply-chain-host-open><div id=reply-card class="plate group/resource-card" data-dot-file-card>Native open reply</div></div><div data-file-preview><div id=preview-card class="plate group/resource-card" data-dot-file-card>Native preview</div></div>
</div></div>
<section><div data-response-annotation-conversation id=regular class=plate>Regular chat response</div></section>
<section class=thread-scroll-container data-page=work>
<div id=work-file class="plate group/resource-card"><span class=end-resource-default-subtitle>File</span><span class=end-resource-hover-subtitle>Open</span></div>
</section>
<div data-thread-composer-backdrop><div id=work-option data-composer-request-card data-codex-approval-surface class="plate @container/approval-card"><button>Choose Work</button></div></div>
<section data-page=library><div id=library data-library-card class="plate group/library-card"><button data-library-item-action>Library</button></div></section>
</main></div></body></html>'''
setup='''src=>{
const c=document.createElement('canvas');c.width=96;c.height=96;c.getContext('2d').fillRect(0,0,96,96);
const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,Veil:0,Side:100,
Accent:1,Radius:12,Blur:13,GlassOpacity:22,InputGlass:true,TopGlass:false,GlobalSurfaces:true,TintBubble:false};
const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
window.apply=opts=>skin({...theme,...opts},'apply','reply-fixture','test');
window.clear=()=>skin(theme,'clear','','test');
window.readPaint=q=>q.map(sel=>getComputedStyle(document.querySelector(sel)).backgroundColor);
window.alpha=q=>{const g=document.createElement('canvas').getContext('2d');return readPaint(q).map(v=>{
g.clearRect(0,0,1,1);g.fillStyle=v;g.fillRect(0,0,1,1);return g.getImageData(0,0,1,1).data[3];});};
window.clicked=false;
let masks=[];
window.openPopup=(list=[['.messaging-root','aria-hidden']])=>{
 const w=document.createElement('div');w.id='mask-popup';w.dataset.radixPortal='';
 w.innerHTML='<div role="menu" data-state="open" tabindex="-1" style="position:fixed;left:10px;top:50px;background:#25143e;z-index:1000"><button id="popup-action" role="menuitem">Rename</button></div>';
 document.body.append(w);
 masks=list.map(([s,a])=>{const e=document.querySelector(s),old=e.getAttribute(a);e.setAttribute(a,a==='inert'?'':'true');return [e,a,old]});
 document.getElementById('popup-action').focus();
 w.querySelector('button').addEventListener('click',()=>{clicked=true;closePopup()});
};
window.closePopup=()=>{
 document.getElementById('mask-popup')?.remove();
 for(const [e,a,old] of masks){if(old===null)e.removeAttribute(a);else e.setAttribute(a,old)}
 masks=[];document.getElementById('recent').focus();
};
document.getElementById('recent').addEventListener('contextmenu',e=>{e.preventDefault();openPopup()});
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&document.getElementById('mask-popup')){e.preventDefault();closePopup()}});
}'''
def read(p, sels):
    return p.evaluate('readPaint',sels)
def marked(p):
    return p.evaluate("['assistant','outgoing'].map(id=>document.getElementById(id).getAttribute('data-mist-dot-bubble'))")
def frames(p):
    p.evaluate("async()=>{for(let i=0;i<6;i++)await new Promise(r=>requestAnimationFrame(r));}")
def check(p):
    p.set_content(html)
    p.evaluate(setup,source)
    painted=['#outgoing','#assistant','#mixed-text','#options','#chip','#outer-file','#legacy','#work-option','#work-file']
    fixed=['#system','#rich','#signin','#browser','#modal-card','#preview-card','#nested-file','#choice','#reply-card']
    native=read(p,painted)
    guarded=read(p,fixed)
    p.evaluate("apply({Reading:55,TintBubble:true,Accent:1})")
    styled=read(p,painted)
    assert all(a!=b for a,b in zip(native,styled)),(native,styled)
    assert guarded==read(p,fixed) and marked(p)==['incoming','outgoing']
    p.locator('#recent').click(button='right')
    frames(p)
    got=read(p,painted)
    if baseline:
        assert all(a==b for a,b in zip(got[:7],native[:7])) and marked(p)==[None,None],(got,native,marked(p))
        print('CONFIRMED 2173 popup restores native outgoing, reply, option and file paints')
        p.keyboard.press('Escape'); frames(p)
        assert read(p,painted)==styled
        return
    # Unlike the Radix model, this native host lives under the app root
    # and has no menu role/portal/state attributes on its wrapper.
    p.keyboard.press('Escape');frames(p)
    p.evaluate("""()=>{openPopup([['.messaging-root','aria-hidden']]);
      const wrap=document.getElementById('mask-popup');
      wrap.removeAttribute('data-radix-portal');
      const menu=wrap.firstElementChild;
      menu.removeAttribute('role');menu.removeAttribute('data-state');
      menu.setAttribute('data-popcorn-context-menu','');
      document.querySelector('#root').append(wrap);
    }""")
    frames(p)
    if baseline2174:
        assert read(p,painted)[:7]==native[:7] and marked(p)==[None,None],(read(p,painted),native)
        print('CONFIRMED 2174 native Popcorn variant drops own, reply and file colours')
        return
    assert read(p,painted)==styled and marked(p)==['incoming','outgoing']
    assert guarded==read(p,fixed)
    p.keyboard.press('Escape');frames(p)
    assert read(p,painted)==styled
    print('PASS native Popcorn right-click variant preserves reply, own, option and file colours')
    p.locator('#recent').click(button='right');frames(p)
    assert got==styled and marked(p)==['incoming','outgoing'],(got,styled,marked(p))
    assert p.locator('.messaging-root').get_attribute('aria-hidden')=='true'
    assert guarded==read(p,fixed)
    p.locator('#popup-action').click()
    frames(p)
    assert p.evaluate('clicked') and read(p,painted)==styled
    assert p.evaluate('document.activeElement.id')=='recent'
    for masks in ([['#root','inert']],[['main','aria-hidden']],
                  [['.messaging-root','inert'],['[data-page=work]','inert'],['[data-thread-composer-backdrop]','aria-hidden']]):
        p.evaluate('m=>openPopup(m)',masks);frames(p)
        assert read(p,painted)==styled,(masks,read(p,painted),styled)
        assert guarded==read(p,fixed)
        # Nested hidden row and file card are not the same as a modal-hidden lane.
        p.evaluate("""()=>{document.querySelector('#assistant').closest('.message-row').hidden=true;
          document.querySelector('#chip').setAttribute('aria-hidden','true');}""")
        frames(p)
        assert read(p,['#assistant','#chip'])==[native[1],native[4]]
        p.evaluate("""()=>{document.querySelector('#assistant').closest('.message-row').hidden=false;
          document.querySelector('#chip').removeAttribute('aria-hidden');}""")
        frames(p)
        assert read(p,painted)==styled
        p.keyboard.press('Escape');frames(p)
        assert read(p,painted)==styled
    p.evaluate("""()=>{document.querySelector('.messaging-root').inert=true;}""");frames(p)
    assert read(p,painted)[:7]==styled[:7]
    p.evaluate("""()=>{document.querySelector('.messaging-root').inert=false;}""");frames(p)
    assert read(p,painted)==styled
    # Removing the portal cannot change physically present transcript paint.
    p.evaluate("openPopup([['.messaging-root','aria-hidden']])")
    p.evaluate("document.getElementById('mask-popup').remove()");frames(p)
    assert read(p,painted)[:7]==styled[:7]
    p.evaluate('closePopup()');frames(p)
    assert read(p,painted)==styled
    p.evaluate("""()=>{
      openPopup([['.messaging-root','aria-hidden']]);
      const menu=document.querySelector('#mask-popup [role=menu]');
      menu.setAttribute('role','alertdialog');menu.setAttribute('data-security-prompt','');
      menu.querySelector('button').removeAttribute('role');
    }""");frames(p)
    assert read(p,painted)[:7]==styled[:7],(read(p,painted),native)
    p.evaluate('closePopup()');frames(p)
    assert read(p,painted)==styled
    assert p.evaluate('clear()')=='clean'
    assert read(p,painted)==native and read(p,fixed)==guarded

def tones(p):
    def rgb(q):
        return p.evaluate("""s=>{const g=document.createElement('canvas').getContext('2d');
            g.fillStyle=getComputedStyle(document.querySelector(s)).backgroundColor;
            g.fillRect(0,0,1,1);return [...g.getImageData(0,0,1,1).data];}""",q)
    p.evaluate("apply({Reading:19,TintBubble:true,Accent:1,OutgoingAccent:2,OutgoingStrength:100})")
    assert rgb('#outgoing')==[228,132,66,255],rgb('#outgoing')
    reply=rgb('#assistant')
    p.evaluate("apply({Reading:19,TintBubble:true,Accent:1,OutgoingAccent:-1,OutgoingStrength:100})")
    assert rgb('#outgoing')==[71,152,245,255] and rgb('#assistant')==reply
    p.evaluate("apply({Reading:75,TintBubble:true,Accent:1,OutgoingAccent:-1,OutgoingStrength:100})")
    assert rgb('#outgoing')==[71,152,245,255] and rgb('#assistant')!=reply
    p.evaluate("apply({Reading:75,TintBubble:true,Accent:1,OutgoingAccent:0,OutgoingStrength:0})")
    base=rgb('#outgoing')
    p.evaluate("apply({Reading:75,TintBubble:true,Accent:1,OutgoingAccent:3,OutgoingStrength:0})")
    assert rgb('#outgoing')==base and 215<=base[3]<=218,base
    p.evaluate("apply({Reading:75,TintBubble:false,OutgoingAccent:3,OutgoingStrength:100})")
    assert read(p,['#outgoing'])==['rgb(128, 91, 171)']
    assert p.evaluate('clear()')=='clean' 

def settings(p):
    p.evaluate('''()=>{
      document.querySelector('main').insertAdjacentHTML('beforeend',`<section data-settings-panel>
        <div id=settings-entry data-settings-search-entry role=group aria-label="Display" class=plate><input id=settings-input style="background:#543746" aria-label=Search><button id=settings-action style="background:#5e3d56">Action</button></div>
        <div data-security-prompt><div id=settings-security data-settings-search-entry role=group aria-label="Protected settings" class=plate>Protected group</div></div>
        <span id=settings-anchor data-settings-search-entry role=group aria-label="Scroll anchor" class=plate>Static scroll anchor</span>
      </section>`);
    }''')
    controls=['#settings-input','#settings-action','#settings-security','#settings-anchor']
    before=read(p,['#settings-entry']+controls)
    p.evaluate('apply({Reading:55,TintBubble:true})')
    assert read(p,['#settings-entry'])[0]==read(p,['#assistant'])[0]
    assert read(p,controls)==before[1:]
    p.evaluate('apply({Reading:0,TintBubble:true})')
    assert read(p,['#settings-entry']+controls)==before
    assert p.evaluate('clear()')=='clean'

with sync_playwright() as pw:
    b=pw.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for dpr,scheme in [(1,'dark'),(1.25,'light')]:
        c=b.new_context(viewport={'width':1180,'height':800},device_scale_factor=dpr,color_scheme=scheme)
        p=c.new_page();check(p)
        if not (baseline or baseline2174):
            tones(p)
            settings(p)
        c.close()
        print(f'PASS shared masked bubbles at {dpr}x {scheme}')
    b.close()

