'''Independent unified reply opacity test using offline native-shaped HTML and Chromium.'''
from pathlib import Path
import sys
from playwright.sync_api import sync_playwright

source = Path(sys.argv[2] if len(sys.argv)>2 else Path(__file__).with_name('skin.js')).read_text(encoding='utf8')
baseline = '--baseline-2171' in sys.argv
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
#native-modal{width:260px;height:90px}button{min-height:20px}
</style>
<body><div id=root><aside class=app-shell-left-panel></aside><main class=main-surface data-app-shell-main-pane>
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
<div data-file-preview><div id=preview-card class="plate group/resource-card" data-dot-file-card>Native preview</div></div>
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
window.clicks=0; document.querySelector('#choice').addEventListener('click',()=>clicks++);
}'''
def paints(p,selectors):
    return p.evaluate('readPaint',selectors)
def alphas(p,selectors):
    return p.evaluate('alpha',selectors)
def apply(p, reading, **opts):
    p.evaluate('o=>apply(o)', {'Reading':reading,**opts})
def verify(p):
    p.set_content(html)
    p.evaluate(setup,source)
    native=paints(p,positive+protected)
    seen = {}
    for value in (0,12,48,100,12,0):
        apply(p,value)
        alpha=alphas(p,positive)
        seen[value]=alpha
        if not baseline and value==0:
            assert paints(p,positive)==native[:len(positive)],paints(p,positive)
        if not baseline and value>0:
            assert len(set(alpha))==1,(value,dict(zip(positive,alpha)),paints(p,positive))
            assert abs(alpha[0]-round(value*255/100))<=2,(value,alpha)
        after=paints(p,protected)
        assert {s:v for s,v in zip(protected,after) if s!='#library'}=={
          s:v for s,v in zip(protected,native[len(positive):]) if s!='#library'},(value,after)
    if baseline:
        assert seen[0][3:] != [0]*7 and seen[12]!=[31]*len(positive),seen
        assert seen[12][3:]==seen[48][3:],seen
        print('CONFIRMED 2171 uses fixed opacity for shared cards, independently of Reading')
        return
    apply(p,48,GlobalSurfaces=False)
    assert all(abs(a-122)<=2 for a in alphas(p,positive)),alphas(p,positive)
    assert paints(p,protected)==native[len(positive):]
    library_native=native[(positive+protected).index('#library')]
    ordinary_native=paints(p,['#theme-dialog'])[0]
    apply(p,48)
    library_styled=paints(p,['#library'])[0]
    ordinary_styled=paints(p,['#theme-dialog'])[0]
    assert library_native!=library_styled
    assert ordinary_native!=ordinary_styled,(ordinary_native,ordinary_styled)
    apply(p,48,CatalogSurfaces=False)
    assert paints(p,['#library','#theme-dialog'])==[library_native,ordinary_styled]
    assert all(abs(a-122)<=2 for a in alphas(p,positive))
    apply(p,48,OverlaySurfaces=False)
    assert paints(p,['#library','#theme-dialog'])==[library_styled,ordinary_native]
    assert all(abs(a-122)<=2 for a in alphas(p,positive))
    option_indices=[3,8]
    file_indices=[4,5,6,7,9]
    for switch,indices in [('ReplyOptionCards',option_indices),('ReplyFileCards',file_indices)]:
        apply(p,48,**{switch:False})
        changed=paints(p,positive)
        assert all((v==native[i])==(i in indices) for i,v in enumerate(changed)),(switch,changed,native)
    cdp=p.context.new_cdp_session(p)
    cdp.send('Emulation.setEmulatedMedia',{'features':[{'name':'prefers-reduced-transparency','value':'reduce'}]})
    assert p.evaluate("matchMedia('(prefers-reduced-transparency: reduce)').matches")
    apply(p,48)
    assert alphas(p,positive)==[255]*len(positive),alphas(p,positive)
    assert len(set(paints(p,positive)))==1,paints(p,positive)
    apply(p,0)
    assert paints(p,positive)==native[:len(positive)]
    cdp.send('Emulation.setEmulatedMedia',{'features':[{'name':'forced-colors','value':'active'}]})
    apply(p,48)
    assert not p.locator('[data-mist-canvas]').count()
    forced_native=paints(p,positive)
    apply(p,100)
    assert paints(p,positive)==forced_native
    cdp.send('Emulation.setEmulatedMedia',{'features':[]})
    apply(p,48)
    p.locator('#choice').focus()
    p.locator('#choice').press('Space')
    assert p.evaluate('clicks')==1 and p.evaluate('document.activeElement.id')=='choice'
    p.evaluate("document.querySelector('#native-modal').showModal()")
    assert paints(p,['#modal-card'])[0]==native[(positive+protected).index('#modal-card')]
    p.keyboard.press('Escape')
    assert p.evaluate('clear()')=='clean'
    assert paints(p,positive+protected)==native

with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for viewport,scale,scheme in [({'width':1200,'height':820},1,'dark'),({'width':800,'height':750},1.25,'light')]:
        ctx=browser.new_context(viewport=viewport,device_scale_factor=scale,color_scheme=scheme);p=ctx.new_page()
        verify(p)
        print(f'PASS reply slider or baseline at {scale} {scheme}')
        ctx.close()
    browser.close()

