"""Offline fixtures for installed Settings/search and owned native menu contracts."""
import sys
from pathlib import Path
from playwright.sync_api import sync_playwright

source=Path(__file__).with_name('skin.js').read_text(encoding='utf8')
html="""<!doctype html><html data-codex-window-type=electron style="color-scheme:dark">
<style>
*{box-sizing:border-box}html,body,#root{height:100%;margin:0}#root{display:flex}
.app-shell-left-panel{width:180px;background:#3b2e36}.main-surface{flex:1;min-width:0}
[data-settings-panel],.settings-dialog-content{width:100%;height:100%;padding:10px}
[data-settings-search-entry],.text-default,.text-secondary,.native-heading,.native-contents{background:#3e605a}
[data-settings-search-entry]{min-height:36px}
button,input{background:#4d5e66;color:white}
[role=menu]{position:absolute;z-index:4;width:230px;top:44px;left:43px;background:#364950}
#help-menu{left:279px}#unrelated-menu{left:525px}#application-menu-content{left:785px}
[data-menu-row-content]{background:#4b6a58;width:112px;height:23px;display:block}
</style><body><div id=root>
<aside class=app-shell-left-panel><div class=sidebar-item>
<button id=profile-trigger aria-label="打开个人资料菜单" aria-haspopup=menu aria-expanded=true aria-controls=profile-menu>Profile</button>
</div></aside>
<main class=main-surface><section class=main-thread>
<div class="settings-dialog-content" data-settings-panel>
<div class="group/settings" data-density=default>
<section id=profile-section class="flex flex-col">
  <div class="flex justify-between"><div id=entry-head class="flex min-w-0 flex-1 flex-col native-heading">
  <div class=text-default>Profile</div><div class="font-normal text-secondary">Public profile</div></div></div>
  <div class="flex flex-col gap-1.5">
    <div id=native-row data-settings-search-entry role=group aria-label="Appearance">
      Color choice <button id=option>Choose</button>
    </div>
    <span id=anchor data-settings-search-entry>Scroll anchor</span>
  </div>
</section>
<section id=partner-section class="flex flex-col">
  <div class="flex justify-between"><div id=fallback-head class="flex min-w-0 flex-1 flex-col native-heading">
  <div class=text-default>Companion</div><div class="font-normal text-secondary">Display options</div></div></div>
  <div id=fallback-body class="flex flex-col gap-1.5 native-contents"><p>Show companion</p><button id=companion-control>Toggle</button></div>
</section>
<section id=security class="flex flex-col">
  <div class="flex justify-between"><div id=secure-head class="flex min-w-0 flex-1 flex-col native-heading"><div class=text-default>Security</div></div></div>
  <div id=secure-body class="flex flex-col gap-1.5 native-contents"><input type=text data-security-prompt></div>
</section>
</div>
<section id=custom-section><h2 id=title>Personalization</h2><p id=description>Customize appearance</p><label id=setting-label for=control>Theme</label><input id=control>
<p><a id=external-link href=/help>Learn more</a></p><iframe title=preview></iframe></section>
<section><h3>Security</h3><p id=secure-description>Manage secrets</p><input type=text data-security-prompt></section>
</div></section></main></div>
<div id=profile-menu role=menu data-radix-menu-content data-state=open aria-labelledby=profile-trigger>
  <button role=menuitem><span id=profile-label data-menu-row-content>Show companion</span></button>
  <button id=help-trigger role=menuitem aria-haspopup=menu aria-expanded=true aria-controls=help-menu>Help</button>
  <button role=menuitem><span id=menu-text>Profile</span><span aria-hidden=true id=shortcut>Ctrl+P</span></button>
</div>
<div id=help-menu role=menu data-radix-menu-content data-state=open aria-labelledby=help-trigger>
  <button role=menuitem><span id=help-label data-menu-row-content>Keyboard shortcuts</span></button>
</div>
<div id=unrelated-menu role=menu data-radix-menu-content data-state=open><span id=unrelated data-menu-row-content>Unrelated</span></div>
<div id=application-menu-content role=menu data-state=open><span id=app-help data-menu-row-content>Help Center</span></div>
</body></html>"""
hydrate="""src=>{
 const c=document.createElement('canvas');c.width=c.height=100;
 const g=c.getContext('2d');g.fillStyle='#bf6c39';g.fillRect(0,0,100,100);
 const skin=Function('location','return ('+src+')')({href:'app://-/index.html'});
 const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Mode:2,Zoom:100,Fit:0,Position:1,PanX:0,PanY:0,Veil:0,Side:100,Radius:15,Blur:12,InputGlass:false,GlobalSurfaces:true,Reading:61};
 window.a=(opts={})=>skin({...t,...opts},'apply','settings-plates','test');
 window.clear=()=>skin(t,'clear','','test');
 window.colors=q=>q.map(v=>getComputedStyle(document.querySelector(v)).backgroundColor);
 window.frames=async()=>{for(let i=0;i<5;i++)await new Promise(r=>requestAnimationFrame(r));};
}"""
ids=['#entry-head','#native-row','#fallback-head','#fallback-body','#profile-label','#help-label','#app-help','#title','#description','#setting-label','#menu-text']
guard=['#anchor','#unrelated','#secure-head','#secure-body','#option','#companion-control','#secure-description','#external-link','#shortcut','#control']
with sync_playwright() as p:
    b=p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    for dpr in (1,1.25):
      ctx=b.new_context(viewport={'width':1120,'height':780},device_scale_factor=dpr)
      page=ctx.new_page();page.set_content(html);page.evaluate(hydrate,source)
      targets=ids+guard
      def colors():return page.evaluate('q=>colors(q)',targets)
      orig=colors()
      page.evaluate('a()')
      affected=colors()
      assert all('/ 0.61)' in x for x in affected[:len(ids)]),affected
      assert len(set(affected[:len(ids)]))==1 and affected[len(ids):]==orig[len(ids):],(orig,affected)
      page.evaluate("document.getElementById('help-menu').setAttribute('aria-labelledby','wrong-trigger')")
      page.evaluate('frames()')
      assert colors()[5]==orig[5] and colors()[4]==affected[4]
      page.evaluate("document.getElementById('help-menu').setAttribute('aria-labelledby','help-trigger')")
      page.evaluate("a({OverlaySurfaces:false})")
      nxt=colors()
      assert all(nxt[i]==(affected[i] if i in (0,1,2,3,7,8,9) else orig[i]) for i in range(len(nxt))),nxt
      page.evaluate("a({Reading:34})")
      assert all('/ 0.34)' in x for x in colors()[:len(ids)]),colors()
      for opts in ({'Reading':0},{'GlobalSurfaces':False}):
        page.evaluate('o=>a(o)',opts)
        assert colors()==orig,colors()
      page.evaluate('a()');assert page.evaluate('clear()')=='clean' and colors()==orig
      print(f'PASS settings indexed and fallback groups, exact profile and Help ownership, native controls and rollback at {dpr}')
      ctx.close()
    b.close()
