"""Offline fixtures for installed-shell conversation edge decor and Dot slots.

Use: python app/Test-Dot-Conversations.py /path/to/chromium
The marker vocabulary comes from the installed package's static UI chunks.
The DOM and all messages/colors are synthetic. No app, credentials, or network.
"""
from pathlib import Path
import io
import json
import sys

from PIL import Image
from playwright.sync_api import sync_playwright

SKIN = Path(__file__).with_name("skin.js").read_text(encoding="utf-8")
BROWSER = sys.argv[1]
MIN_WIDTH, MIN_HEIGHT = 1160, 750

def row(name, cls, bubble_content, *, bubble_class="", dot=False, rich=False):
    marker = ' data-dot-message="true"' if dot else ''
    surface = "message-surface" + ("" if rich else " message-bubble-surface")
    bubble = (
        f'<div class="message-content-presentation" id="{name}-bubble">{bubble_content}</div>'
        if rich else
        f'<div class="message-bubble {bubble_class}" id="{name}-bubble"><div class="message-text">{bubble_content}</div></div>'
    )
    return f'''<article id="{name}" data-message-id="{name}" class="message-row {cls}"{marker}>
      <div class="message-bubble-wrap"><div class="message-bubble-content"><div class="message-content-line">
      <div class="message-content-stack"><div class="message-body" tabindex="0"><div class="{surface}">{bubble}</div></div></div>
      </div></div></div></article>'''

NEUTRAL_ROWS = ''.join([
    row("out", "self", "对照消息 A"),
    row("incoming", "", "对照消息 B", dot=True),
    row("assistant", "assistant", "对照消息 C", bubble_class="assistant-bubble"),
    row("compact", "", "活动中一条普通消息", bubble_class="incoming-message-surface", dot=True)
       .replace('class="message-bubble incoming-message-surface"', 'class="incoming-message-surface"'),
    row("rich", "", '''<div data-orbit-message-parts>
       <div class="message-bubble" data-orbit-message-text-part id="rich-inner">分段消息</div>
       <section id="writing" data-orbit-message-block="writingBlock"><pre id="code">example</pre></section>
       </div>''', dot=True),
    row("card", "", '''<div id="attachment" data-dot-file-card><button id="attachment-action" type="button">打开附件</button></div>''', dot=True, rich=True),
])
AUX = '''<div id="system" class="system-message" data-message-id="system-id">系统提示</div>
<div id="reply-meta" class="system-message" data-reply-motion-for="out">跳转提示</div>
<div id="typing" class="typing-indicator" data-dot-typing="true" data-visible="true" role="status">输入中</div>
<div id="link-card" data-dot-link-card><button id="link-action" type="button">打开链接卡</button></div>
<div id="protection" data-dot-answer-card><div id="fake-fade" data-app-shell-fade>不可擦除的卡片图层</div></div>'''
HTML = '''<!doctype html><html data-codex-window-type="electron" style="color-scheme:dark"><meta charset="utf-8">
<style>
*{box-sizing:border-box}
html,body{margin:0;height:100%;font:16px sans-serif;color:white}
#root{height:100%;display:grid;grid-template-columns:235px 1fr;background:#302d3e}
.app-shell-left-panel{background:#302d3e}
.main-surface{position:relative;overflow:hidden;background:#302d3e}
.thread-pane{position:absolute;inset:0;background:rgb(48,45,62)}
#toolbar{position:absolute;inset:0 0 auto;height:46px;background:#3a354b;z-index:5}
#toolbar button{position:relative;z-index:1;margin:6px}
[data-app-shell-fade]{position:absolute;pointer-events:none;inset:100% 0 auto;height:36px;background:linear-gradient(rgb(244,21,32),transparent)}
[data-app-shell-fade]::after{content:"";position:absolute;inset:0;background:linear-gradient(rgba(244,21,32,.28),transparent)}
#scroller{position:absolute;inset:46px 0 92px;overflow:auto}
.background-uNUrfY{position:sticky;inset:0 0 auto;height:32px;z-index:4;pointer-events:none;background:linear-gradient(#722942,transparent)}
.message-list{position:relative;width:min(90%,720px);margin:0 auto;min-height:920px}
.message-row,.system-message,.typing-indicator{padding:8px;margin:5px}
.message-bubble{width:max-content;max-width:100%;min-height:26px;padding:6px 10px;border-radius:22px;background:#574c6b}
.message-row.self .message-bubble{margin-left:auto;background:#356169}
.message-row.assistant .assistant-bubble{background:transparent}
#rich-bubble{background:transparent;width:100%}
#rich-inner{background:#676575}
.incoming-message-surface{width:max-content;background:#574c6b;padding:6px 10px;border-radius:22px}
#card-bubble,#attachment,#link-card,#protection,#writing{width:max-content;padding:7px;background:#42536c}
#fake-fade{position:relative;inset:auto;height:16px;background:#a04a25}
.system-message{background:#746058;width:max-content}.typing-indicator{background:#50425f;width:max-content}
#code{background:#323542}
#dock{position:absolute;inset:auto 0 0;height:92px;background:#302d3e;z-index:5}
#dock::before,#dock::after{content:"";position:absolute;pointer-events:none;inset-inline:0}
#dock::before{top:-32px;bottom:4px;background:linear-gradient(transparent,#302d3e 32px)}
#dock::after{top:70%;bottom:0;background:#302d3e}
#composer-backdrop{position:relative;width:100%;background:transparent}
#survey{display:contents}
#survey-card{background:#455569;padding:4px;position:absolute;right:8px;top:14px}
#composer{position:relative;margin:8px auto 0;padding:8px;width:62%;border-radius:18px;background:#414359}
#prompt-textarea{width:70%;height:26px;color:white;background:#414359}
#composer button{height:26px}
#disclaimer{background:#302d3e;position:relative;text-align:center;line-height:20px}
</style>
<div id="root"><aside class="app-shell-left-panel">导航</aside>
<section class="main-surface" data-app-shell-main-surface="default">
 <main class="thread-pane messaging-root" id="pane" data-orbit="true">
  <header id="toolbar" data-app-shell-header-toolbar><button id="header-action" type="button">工具</button><div id="top-fade" data-app-shell-fade="true" aria-hidden="true"></div></header>
  <div id="scroller" class="thread-scroll-container conversation-viewport">
   <div id="scroll-backdrop" class="background-uNUrfY" aria-hidden="true"></div>
   <div class="message-list">ROWS AUX</div>
  </div>
  <footer id="dock" class="footer-A8ZvKV conversation-footer" data-thread-scroll-footer="true">
   <div class="thread-composer-column"><div id="composer-backdrop" data-thread-composer-backdrop data-pip-obstacle="thread-footer">
    <div id="survey" data-thread-footer-opaque><div id="survey-card"><button type="button">问卷</button></div></div>
    <form id="composer" class="composer-surface-chrome" data-composer-body data-composer-layout="compact" data-dot-composer="synthetic-room" data-codex-composer-root><textarea id="prompt-textarea" aria-label="输入消息"></textarea><button type="button" id="send" aria-label="发送">发送</button></form>
   </div></div>
   <div id="disclaimer" class="composer-disclaimer">示意文字</div>
  </footer>
 </main>
</section></div>'''.replace("ROWS", NEUTRAL_ROWS).replace("AUX", AUX)
SETUP = """src=>{
 const render=new Function('location','return ('+src+')')({href:'app://-/index.html'});
 const c=document.createElement('canvas');c.width=640;c.height=480;
 const x=c.getContext('2d');x.fillStyle='#e3c18a';x.fillRect(0,0,640,480);
 x.fillStyle='#438a9b';x.fillRect(320,0,320,480);x.fillStyle='#9c5434';x.fillRect(0,310,640,170);
 const theme={Picture:c.toDataURL('image/jpeg').split(',')[1],TopGlass:true,InputGlass:false,
  TintBubble:false,Reading:0,GlobalSurfaces:false,Blur:14,GlassOpacity:35,Radius:14,Zoom:100,PanX:0,PanY:0,
  Mode:2,Side:0,SideGlass:false,Veil:10,Accent:1,Position:1,Fit:0,Divider:false};
 window.apply=(opts={})=>render({...theme,...opts},'apply','dot-fixture','fixture');
 window.clear=()=>render(null,'clear','','fixture');
 window.clicks={};
 for(const id of ['header-action','attachment-action','link-action','send'])
   document.getElementById(id).addEventListener('click',()=>window.clicks[id]=(window.clicks[id]||0)+1);
}"""
EDGE = ('top-fade', 'scroll-backdrop', 'composer-backdrop', 'dock', 'disclaimer', 'pane')
OUT = ('out-bubble',)
INCOMING = ('incoming-bubble', 'assistant-bubble', 'compact-bubble')
PROTECTED = ('rich-bubble', 'rich-inner', 'writing', 'code', 'card-bubble', 'attachment',
             'attachment-action', 'system', 'reply-meta', 'typing', 'link-card', 'link-action', 'protection', 'fake-fade', 'survey-card')
GEOMETRY = ('pane', 'toolbar', 'header-action', 'top-fade', 'scroller', 'scroll-backdrop', 'out',
            'incoming', 'assistant', 'rich', 'card', 'dock', 'composer-backdrop', 'composer', 'prompt-textarea', 'send', 'disclaimer')

def frame(page):
    page.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))")

def computed(page, ids):
    return page.evaluate("""ids=>Object.fromEntries(ids.map(id=>{
      const n=document.getElementById(id),s=getComputedStyle(n),p=getComputedStyle(n,'::after'),b=getComputedStyle(n,'::before');
      return [id,{color:s.backgroundColor,img:s.backgroundImage,opacity:s.opacity,poster:p.backgroundImage,
                   before:b.backgroundImage,after:p.backgroundColor,adjustment:s.maskImage,display:s.display,pointer:s.pointerEvents}];
    }))""", list(ids))

def state(page):
    return page.evaluate("""ids=>({geometry:ids.map(id=>{
       const r=document.getElementById(id).getBoundingClientRect();
       return [id,r.x,r.y,r.width,r.height];
     }), draft:document.getElementById('prompt-textarea').value,
     selection:[document.getElementById('prompt-textarea').selectionStart, document.getElementById('prompt-textarea').selectionEnd],
     active:document.activeElement.id, scrollTop:document.getElementById('scroller').scrollTop})""", list(GEOMETRY))

def screenshot_pixel(page, x, y):
    return Image.open(io.BytesIO(page.screenshot())).convert("RGB").getpixel((x,y))

def clearish(s):
    return s["opacity"]=="0" or (s["color"] in ("transparent","rgba(0, 0, 0, 0)") and s["img"]=="none")

def emit(case, **evidence):
    print(json.dumps({"case":case, **evidence},ensure_ascii=False))

with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=BROWSER,args=['--no-sandbox'])
    page=browser.new_page(viewport={"width":MIN_WIDTH,"height":MIN_HEIGHT})
    page.route("**/*", lambda r:r.abort())
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.set_content(HTML)
    page.evaluate(SETUP,SKIN)
    page.evaluate("""()=>{
      const editor=document.getElementById('prompt-textarea');editor.value='测试草稿';editor.focus();
      editor.setSelectionRange(1,3);
      document.getElementById('scroller').scrollTop=65;
    }""")
    frame(page)
    baseline=state(page)
    edge= computed(page,EDGE)
    bubbles=computed(page,OUT+INCOMING)
    protected=computed(page,PROTECTED)
    original_pixel=screenshot_pixel(page,960,48)
    assert edge["top-fade"]["img"]!="none" and edge["top-fade"]["poster"]!="none",edge
    assert edge["dock"]["before"]!="none" and edge["dock"]["after"]!="rgba(0, 0, 0, 0)",edge
    assert baseline["active"]=="prompt-textarea" and baseline["selection"]==[1,3],baseline

    result=page.evaluate("apply()")
    frame(page)
    assert result not in ("blocked","loading","missing","skip"),result
    current=computed(page,EDGE)
    assert all(clearish(current[k]) for k in EDGE),(edge,current)
    assert current["top-fade"]["poster"]=="none" or current["top-fade"]["opacity"]=="0",current
    assert current["dock"]["before"]=="none" and current["dock"]["after"]=="rgba(0, 0, 0, 0)",current
    current_pixel=screenshot_pixel(page,960,48)
    assert original_pixel!=current_pixel,(original_pixel,current_pixel)
    assert computed(page,OUT+INCOMING)==bubbles
    assert computed(page,PROTECTED)==protected
    assert state(page)==baseline,(state(page),baseline)
    emit("edge decor neutral with GlobalSurfaces and InputGlass off",before=original_pixel,after=current_pixel,
         focus=baseline["active"],scrollTop=baseline["scrollTop"])

    if len(sys.argv)>2:
        Path(sys.argv[2]).write_bytes(page.screenshot())
    result=page.evaluate("apply({GlobalSurfaces:true,TintBubble:true,Reading:0})")
    frame(page)
    now=computed(page,OUT+INCOMING)
    assert now["out-bubble"]!=bubbles["out-bubble"],now
    assert all(now[k]==bubbles[k] for k in INCOMING),now
    assert computed(page,PROTECTED)==protected
    assert state(page)==baseline
    emit("outgoing accent independent of incoming Reading",out=now["out-bubble"]["color"])

    result=page.evaluate("apply({GlobalSurfaces:true,TintBubble:false,Reading:64,InputGlass:true})")
    frame(page)
    now=computed(page,OUT+INCOMING)
    assert now["out-bubble"]==bubbles["out-bubble"],now
    assert all(now[k]!=bubbles[k] for k in INCOMING),now
    assert computed(page,PROTECTED)==protected
    assert state(page)==baseline
    emit("incoming Dot, plain ChatGPT assistant, compact incoming plate follow Reading",
         colors={k:now[k]["color"] for k in INCOMING})

    # A quick navigation/remount changes the conversation nodes without reapplying the skin.
    page.evaluate("""()=>{
      const old=document.getElementById('out'); const replacement=old.cloneNode(true);
      replacement.id='out-next'; replacement.firstElementChild.querySelector('.message-bubble').id='out-next-bubble';
      replacement.dataset.messageId='out-next';old.replaceWith(replacement);
    }""")
    frame(page)
    assert computed(page,PROTECTED)==protected
    result=page.evaluate("apply({TintBubble:true,Reading:64,GlobalSurfaces:false})")
    frame(page)
    assert computed(page,["out-next-bubble"])["out-next-bubble"]!=bubbles["out-bubble"]
    assert computed(page,PROTECTED)==protected
    for k in ("header-action","send"):
        page.locator("#"+k).click()
    assert page.evaluate("window.clicks")=={"header-action":1,"send":1}
    emit("remount and native control hit tests verified",clicks=page.evaluate("window.clicks"))

    assert page.evaluate("clear()")=="clean"
    frame(page)
    assert computed(page,EDGE)==edge,(computed(page,EDGE),edge)
    assert computed(page,INCOMING)=={k:bubbles[k] for k in INCOMING}
    assert computed(page,["out-next-bubble"])["out-next-bubble"]==bubbles["out-bubble"]
    assert computed(page,PROTECTED)==protected
    assert page.locator("[data-mist-canvas]").count()==0
    assert not errors,errors
    emit("clear restores native decor and all message backgrounds")

    # Dot conversation uses its own composer and can omit the Work-specific dock paint markers.
    page.evaluate("""()=>{
      const f=document.getElementById('dock');f.classList.remove('footer-A8ZvKV');
      f.removeAttribute('data-thread-scroll-footer');
      document.getElementById('composer-backdrop').removeAttribute('data-thread-composer-backdrop');
      document.getElementById('composer').removeAttribute('data-composer-body');
    }""")
    result=page.evaluate("apply({TintBubble:true,Reading:64,GlobalSurfaces:false,InputGlass:true})")
    frame(page)
    assert result not in ("blocked","loading","missing","skip"),result
    assert computed(page,["out-next-bubble"])["out-next-bubble"]!=bubbles["out-bubble"]
    assert all(computed(page,INCOMING)[k]!=bubbles[k] for k in INCOMING)
    assert computed(page,PROTECTED)==protected
    assert page.evaluate("clear()")=="clean"
    emit("Dot tint independent from Work dock markers")

    page.emulate_media(forced_colors="active")
    assert page.evaluate("apply({TintBubble:true,Reading:64,GlobalSurfaces:true})")=="system-colors"
    assert page.locator("[data-mist-canvas]").count()==0
    emit("forced colors opt out")
    browser.close()

