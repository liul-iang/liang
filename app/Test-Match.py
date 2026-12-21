"""Compare window-matching output on controlled shell layouts, not a signed-in client."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import sys

here = Path(__file__).resolve().parent
lookup = (here/'Desktop.cs').read_text(encoding='utf-8').split('expression=@"',1)[1].split('";',1)[0]
lookup = lookup.replace("location.href!=='app://-/index.html'",'false').replace('__STYLE_KEY__','mist-fixture')
fixture = '''<!doctype html><html data-codex-window-type="electron"><style>
html,body {margin:0;height:100%;color-scheme:light}
#root{height:100vh;width:100vw;display:flex}
aside{width:235px;flex:none}
main{position:relative;flex:1}
header,[role=toolbar]{position:absolute;inset:0 0 auto}
</style><body><div id="root"><aside class="app-shell-left-panel"></aside><main class="main-surface">EXAMPLE</main></div></body></html>'''
with sync_playwright() as p:
    b = p.chromium.launch(executable_path=sys.argv[1],args=['--no-sandbox'])
    page = b.new_page(viewport={'width':1170,'height':760})
    for html, expected in [
        ('<article>Ready</article>','1170,760,235,0,0'),
        ('<header style="height:30px"></header><div role="toolbar" style="height:60px"></div>','1170,760,235,0,60'),
        ('<header style="height:30px"></header><div role="toolbar" style="height:60px;visibility:hidden"></div>','1170,760,235,0,30'),
    ]:
        page.set_content(fixture.replace('EXAMPLE',html))
        assert page.evaluate(lookup)==expected,(html,page.evaluate(lookup))
    page.evaluate("""()=>{const s=document.createElement('style');s.id='mist-fixture';
      s.mistMeasure=()=> '1170,760,235,0,60,360,614,648,75,1';
      document.head.append(s);}""")
    assert page.evaluate(lookup)=='1170,760,235,0,60,360,614,648,75,1'
    print('PASS omitted toolbar, competing candidates, hidden toolbar and delegated live geometry')
    b.close()
