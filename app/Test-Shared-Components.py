"""Offline shared-paint cascade regression; no requests or writes to a live client."""
from pathlib import Path
import sys
from playwright.sync_api import sync_playwright

source = Path(sys.argv[2] if len(sys.argv) > 2 else Path(__file__).with_name("skin.js")).read_text()
html = '''<!doctype html><html data-codex-window-type="electron" ><meta charset=utf-8>
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex;color:white}
.app-shell-left-panel{width:208px;flex:none}
main{flex:1;min-width:0;position:relative}
.messaging-embedded{height:56%;padding:16px;overflow:auto}
.conversation-footer{position:absolute;inset:auto 0 12px}
.composer-ebIxkP{position:relative}
.transcriptBackdrop-I_4iC6{position:absolute;inset:50% 0 0;pointer-events:none}
.background-uNUrfY{position:absolute;inset:-25px 0 0;background:linear-gradient(transparent,#302d3e 45%);pointer-events:none}
[data-composer-surface-variant]{width:min(720px,90%);margin:auto;position:relative;border-radius:16px}
.ComposerSurface-kBJVbE{border-radius:inherit;position:absolute;inset:0;background-color:#52465d;pointer-events:none}
[data-composer-body]{position:relative;z-index:2;display:flex;flex-direction:column;padding:12px;gap:8px}
.ProseMirror{min-height:26px;white-space:pre-wrap;outline:none;min-width:1px}
#controls{display:flex;justify-content:space-between}
.composer-uploads{overflow:hidden}
[data-composer-attachments-scroll-container]{overflow:auto}
[data-composer-attachments-row]{display:flex;min-width:max-content;gap:10px}
#thumb,#other-thumb{height:70px;width:84px;background:#7b4f73;color:white}
#options,#downloads,#other,#signin,#browser-request,#file-card,#legacy{position:relative;margin:12px;width:380px;min-height:60px;color:white;background:#583d55}
#choice,#file,#file-download,#signin button,#browser-request button,#other button{background:#674f51;color:white;padding:8px}
#options{border-radius:18px}#downloads{border-radius:14px}
#lock{background:#83515f;color:white}
#normal{top:90px;background:#505848;color:white}
dialog{position:absolute;width:320px;z-index:100}
</style><body><div id=root><aside class=app-shell-left-panel></aside>
<main class="main-surface thread-pane" data-app-shell-main-pane data-app-shell-active-page=true>
<div class="messaging-root messaging-embedded"><div class=message-list>
<article data-message-id=a>
<div id=options data-dot-request-card=compact><div role=group><button id=choice data-option-picker-choice data-dot-request-action>Choose</button></div></div>
<div id=signin data-dot-request-card=sign-in><button data-dot-request-action>Sign in</button></div>
<div id=browser-request data-dot-request-card=browser><button data-dot-request-action>Continue</button></div>
<div id=downloads data-dot-file-chip class="group/resource-card"><a id=file href="#result" download="fixture.txt">Download</a></div>
<div id=file-card data-dot-file-card class="group/resource-card"><button id=file-download>Open</button></div>
<div id=legacy class="attachment-card attachment-document"><button class=attachment-document-open data-action=open-attachment>Open legacy</button></div>
<div id=other><button>Other custom plate</button></div></article></div>
</div>
<div class=conversation-footer><div class=reply-chain-host>
<div id=outer class="relative composer-ebIxkP" data-codex-composer-root data-dot-composer>
<div class=transcriptBackdrop-I_4iC6><div id=fade class="background-uNUrfY combined-vZM0uN" aria-hidden=true></div></div>
<div data-composer-surface-variant=default><div id=art class=ComposerSurface-kBJVbE aria-hidden=true></div>
<div data-composer-body id=body data-composer-layout=single-line style="background-color:#772944!important">
<div id=uploads class=composer-uploads hidden><div data-composer-attachments-scroll-container><div data-composer-attachments-row>
<button id=thumb data-testid=composer-attachment-upload>Uploading</button><button id=other-thumb data-testid=composer-attachment-ready>Ready</button>
</div></div></div>
<div data-composer-input id=input-wrap style="background-color:#633742!important"><div id=editor class=ProseMirror role=textbox contenteditable=true tabindex=0 aria-label="Message">Draft</div></div>
<div id=controls><button id=plus>+</button><button id=send>Send</button></div></div></div></div></div></div>
<dialog id=normal><div class="messaging-root"><div class=message-list><div id=modal-preview data-dot-file-card class="group/resource-card" style="background:#43544f"><button>Close</button></div></div></div></dialog><dialog id=lock data-approval><button>Confirm</button></dialog>
</main></div></body></html>'''
setup = '''src=>{
 const c=document.createElement('canvas');c.width=128;c.height=128;const g=c.getContext('2d');
 g.fillStyle='#edb880';g.fillRect(0,0,128,128);
 const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Accent:1,Radius:18,Blur:13,GlassOpacity:22,InputGlass:true,TopGlass:false,GlobalSurfaces:true,Reading:79};
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 window.apply=(opts)=>skin({...theme,...opts},'apply','shared-components-fixture','test');
 window.clear=()=>skin(theme,'clear','','test');
 window.paint=(sel)=>{const s=getComputedStyle(document.querySelector(sel));return [s.backgroundColor,s.backgroundImage,s.backdropFilter,s.boxShadow]};
 window.frames=async()=>{for(let i=0;i<5;i++)await new Promise(r=>requestAnimationFrame(r))};
 window.events={}; for(const id of ['thumb','plus','send','choice','file'])document.getElementById(id).addEventListener('click',e=>{e.preventDefault();events[id]=(events[id]||0)+1});
}'''
fixed = ['#thumb','#other-thumb','#choice','#file','#file-download','#other','#lock','#signin','#browser-request']
inline = ['#options','#downloads','#file-card','#legacy']
shared_contract = '--shared-contract' in sys.argv
baseline_negative = '--baseline-negative' in sys.argv
def paints(p, selectors):
    return p.evaluate('q=>q.map(paint)',selectors)
def bounds(p, selectors):
    return [p.locator(s).bounding_box() for s in selectors]
def setup_page(p, combined=False, route=None):
    p.goto('about:blank')
    markup=html
    if combined:
        markup=markup.replace('<div data-composer-surface-variant=default><div id=art class=ComposerSurface-kBJVbE aria-hidden=true></div>',
            '<div id=art class="ComposerLayoutRoot-XCKS7O ComposerSurface-kBJVbE" role=presentation data-composer-layout=single-line data-composer-surface-variant=default>')
        markup=markup.replace('</style>','[data-composer-surface-variant].ComposerSurface-kBJVbE{position:relative;inset:auto;pointer-events:auto}</style>')
    if route:
        markup=markup.replace('thread-pane" data-app-shell-main-pane','thread-pane" data-page="'+route+'" data-app-shell-main-pane')
        markup=markup.replace('class="messaging-root messaging-embedded"','class="regular-lane'+(' thread-scroll-container' if route=='work' else '')+'"')
        markup=markup.replace('class="relative composer-ebIxkP" data-codex-composer-root data-dot-composer',
                              'class="relative standard-composer" data-codex-composer-root')
        markup=markup.replace('<div class=transcriptBackdrop-I_4iC6>', '<div class=generic-fade>')
        markup=markup.replace('id=editor class=ProseMirror','id=prompt-textarea class=ProseMirror')
        markup=markup.replace('<div id=other><button>', '<div id=work-approval data-composer-request-card data-codex-approval-surface class="@container/approval-card"><button id=review>Review</button></div><div id=work-connection data-codex-approval-surface style="background:#604351"><button>Connect</button></div><div id=work-file class="group/resource-card"><span class=end-resource-default-subtitle>File</span><span class=end-resource-hover-subtitle>Open</span><button>Open file</button></div><div id=other><button>')
        markup=markup.replace('</style>','#work-approval,#work-file{background:#604351;padding:8px;width:340px} .regular-lane{height:55%}</style>')
        if route=='work':
            markup=markup.replace('<div class=conversation-footer>', '<div class=conversation-footer data-thread-composer-backdrop><div id=work-sibling data-composer-request-card data-codex-approval-surface class="@container/approval-card" style="background:#604351"><button>Choose sibling</button></div>')
    p.set_content(markup)
    p.evaluate(setup,source)
def multiline(p, enabled, upload=False):
    p.evaluate('''([v,u])=>{const body=document.querySelector('#body'),editor=document.querySelector('#editor');
        document.querySelector('#uploads').hidden=!u; body.dataset.composerLayout=v?'multiline':'single-line';
        editor.textContent=v?'Draft first line\\nSecond line\\nThird line':'Draft';editor.focus();}''',[enabled,upload])
def verify(p, combined=False):
    setup_page(p,combined)
    native=paints(p,fixed+['#art','#fade'])
    before_cards=paints(p,inline)
    for name, multi, upload in [('compact', False, False),('multiline',True,False),('attachments',True,True),('compact-again',False,False)]:
        # Reversible baseline then reapply; additionally observe the same without reapply below.
        multiline(p,multi,upload)
        targets=['#outer','#art','#body','#editor','#plus','#send','#choice','#file']+(['#thumb','#other-thumb'] if upload else [])
        rect=bounds(p,targets)
        p.evaluate('apply({})')
        now=paints(p,fixed+['#art','#fade','#outer'])
        assert now[:len(fixed)]==native[:len(fixed)],(name,now)
        assert 'blur(13px)' in now[-3][2] and now[-2][1]=='none' and now[-1][2]=='none',(name,now)
        if baseline_negative:
            assert paints(p,inline)==before_cards, (name,paints(p,inline),before_cards)
        if shared_contract:
            card_paint=paints(p,inline)
            assert all(a!=b for a,b in zip(before_cards,card_paint)),(name,before_cards,card_paint)
        if shared_contract:
            assert [v[0] for v in paints(p,['#body','#input-wrap'])]==['rgba(0, 0, 0, 0)']*2
        assert rect==bounds(p,targets),(name,rect,bounds(p,targets))
        assert p.evaluate("document.activeElement.id")== 'editor'
        assert p.locator('#editor').inner_text().startswith('Draft')
        assert p.evaluate('clear()')=='clean'
        assert paints(p,fixed+['#art','#fade'])==native
        assert paints(p,inline)==before_cards
        assert [v[0] for v in paints(p,['#body','#input-wrap'])]==['rgb(119, 41, 68)','rgb(99, 55, 66)']
    multiline(p,False);p.evaluate('apply({})')
    multiline(p,True,True);p.evaluate('frames()')
    assert 'blur(13px)' in paints(p,['#art'])[0][2]
    assert p.evaluate("document.activeElement.id")=='editor'
    for sel in ('#choice','#file','#thumb','#plus','#send'):
        p.locator(sel).click()
    assert p.evaluate('events')=={'choice':1,'file':1,'thumb':1,'plus':1,'send':1}
    if shared_contract:
        custom=paints(p,inline)
        p.evaluate("apply({GlobalSurfaces:false})")
        assert paints(p,inline)==custom
        assert paints(p,fixed)==native[:len(fixed)]
        p.evaluate("apply({ReplyOptionCards:false,ReplyFileCards:false})")
        assert paints(p,inline)==before_cards
        p.evaluate("apply({})")
    p.evaluate("document.getElementById('normal').showModal()")
    assert paints(p,['#modal-preview'])[0][0]=='rgb(67, 84, 79)'
    p.keyboard.press('Escape')
    assert not p.locator('#normal').is_visible()
    p.evaluate("document.getElementById('lock').showModal()")
    assert paints(p,['#lock'])[0]==native[fixed.index('#lock')]
    p.keyboard.press('Escape')
    assert not p.locator('#lock').is_visible()
    assert p.evaluate('clear()')=='clean'

def verify_regular(p, route):
    setup_page(p, combined=True, route=route)
    # Test both regular surfaces without impersonating any real account/permission flow.
    route_cards=inline+['#signin','#browser-request','#lock','#work-connection']
    native=paints(p,route_cards)
    work=['#work-approval','#work-file']+(['#work-sibling'] if route=='work' else [])
    work_native=paints(p,work)
    prior=bounds(p,['#art','#body','#prompt-textarea','#plus','#send','#review'])
    p.locator('#prompt-textarea').fill('First line\\nSecond line')
    p.locator('#prompt-textarea').focus()
    prior=bounds(p,['#art','#body','#prompt-textarea','#plus','#send','#review'])
    p.evaluate('apply({})')
    route_now=paints(p,route_cards)
    assert route_now[0]==native[0] and route_now[4:]==native[4:],(route,route_now,native)
    assert all(a!=b for a,b in zip(route_now[1:4],native[1:4])),(route,route_now,native)
    assert all((a!=b)==(route=='work') for a,b in zip(paints(p,work),work_native)),(route,paints(p,work),work_native)
    assert 'blur(13px)' in paints(p,['#art'])[0][2],paints(p,['#art','#body'])
    assert p.evaluate("document.activeElement.id")=='prompt-textarea'
    assert p.locator('#prompt-textarea').inner_text()=='First line\\nSecond line'
    assert prior==bounds(p,['#art','#body','#prompt-textarea','#plus','#send','#review'])
    p.locator('#send').click()
    assert p.evaluate('events.send')==1
    p.locator('#review').click()
    assert p.evaluate('clear()')=='clean'
    assert paints(p,work)==work_native

def verify_library(p):
    setup_page(p)
    p.evaluate("""()=>{
      document.querySelector('main').dataset.page='library';
      document.querySelector('main').innerHTML=`<section data-app-shell-page-surface>
       <div id=library-item data-library-card class="group/library-card" style="width:320px;height:68px;background:#62485a"><button id=library-open data-library-item-action>Open</button></div>
       <div id=plain-item data-library-card style="width:320px;height:68px;background:#62485a"><button data-library-item-action>Open custom item</button></div>
       <div data-space-preview-stage><div id=art-item data-library-card class="group/library-card" style="width:320px;height:68px;background:#62485a"><button data-library-item-action>Artwork</button></div></div>
      </section>`;
      document.querySelector('#library-open').addEventListener('click',()=>events.library=1)
    }""")
    ids=['#library-item','#plain-item','#art-item']
    native=paints(p,ids)
    rect=bounds(p,ids+['#library-open'])
    p.evaluate('apply({})')
    now=paints(p,ids)
    assert now[0]!=native[0] and now[1:]==native[1:],(now,native)
    assert rect==bounds(p,ids+['#library-open'])
    p.locator('#library-open').click()
    assert p.evaluate('events.library')==1
    assert p.evaluate('clear()')=='clean'
    assert paints(p,ids)==native

with sync_playwright() as playwright:
    browser=playwright.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for w,h,scale,scheme in [(1200,800,1,'dark'),(820,710,1.25,'dark'),(1200,800,1.5,'light')]:
        context=browser.new_context(viewport={'width':w,'height':h},device_scale_factor=scale,color_scheme=scheme)
        page=context.new_page()
        verify(page)
        if shared_contract:
            verify(page,combined=True)
            for route in ('work','chat'):
                verify_regular(page,route)
            verify_library(page)
        context.close()
        if baseline_negative:
            print(f'PASS old renderer lacks exact card paints while preserving interactions {w}x{h}@{scale} {scheme}')
            continue
        print(f'PASS shared interactions and reversible Dot composer paints {w}x{h}@{scale} {scheme}')
    browser.close()

