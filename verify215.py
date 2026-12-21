from pathlib import Path
import xml.etree.ElementTree as et, re, sys
from playwright.sync_api import sync_playwright
src=Path('app/Desktop.cs').read_text(encoding='utf-8')
js=src.split('expression=@"',1)[1].split('";',1)[0].replace("location.href!==\'app://-/index.html\'","false")
html=Path('app/Test-Layout.py').read_text(encoding='utf-8').split('html="""')[1].split('"""')[0]
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=sys.argv[1] if len(sys.argv)>1 else str(Path('chromium').resolve()),args=['--no-sandbox'])
 for dpi in [1,1.25,1.5,2]:
  page=b.new_page(viewport={'width':1165,'height':753},device_scale_factor=dpi)
  page.set_content(html)
  assert page.evaluate(js)=='1165,753,260,36,46'
  page.evaluate("""async src=>{
   const fn=new Function('location','return ('+src+')')({href:'app://-/index.html'});
   const c=document.createElement('canvas');c.width=500;c.height=700;
   const ctx=c.getContext('2d');ctx.fillStyle='#fabc44';ctx.fillRect(0,0,500,700);
   const t={Picture:c.toDataURL('image/jpeg').split(',')[1],Zoom:100,Fit:0,Mode:0,PanX:0,PanY:0,Position:1,Side:0,Veil:0,TopGlass:true,Blur:14};
   window.restore=()=>fn(null,'clear','','test');
   window.apply=()=>fn(t,'apply','test','test');
   await window.apply();
  }""",Path('app/skin.js').read_text(encoding='utf-8'))
  page.wait_for_timeout(80)
  from PIL import Image
  import io
  shot=Image.open(io.BytesIO(page.screenshot()))
  for x in [267,785,1044,1162]:
   for y in [38,77,88,447,749]:
    v=shot.getpixel((int(x*dpi),int(y*dpi)))
    assert v[0]>225 and v[1]>152,(dpi,x,y,v)
  assert page.evaluate('restore()')=='clean'
  assert page.evaluate('apply()')=='ok'
  assert page.evaluate('apply()')=='ok'
  assert page.locator('canvas[data-mist-canvas]').count()==1
  page.close()
  print('PASS client dimensions and edge pixels, scale',dpi)
 b.close()
exe=Path(sys.argv[2] if len(sys.argv)>2 else 'Studio.exe').read_bytes()
for n in ['skin.js','start.js','Window.xaml','LICENSE','LUCIDE-LICENSE']:assert Path('app',n).read_bytes() in exe
root=et.parse('app/Window.xaml')
names={e.get('Name'):e.tag.split('}')[-1] for e in root.iter() if e.get('Name')}
for t,n in re.findall(r'Get<(\w+)>\("(\w+)"\)',(Path('app/Studio.cs').read_text(encoding='utf-8')+Path('app/Editor.cs').read_text(encoding='utf-8'))):
 assert names.get(n)==t,(t,n,names.get(n))
assert exe.startswith(b'MZ')
print('verified embedded resources',len(exe))
