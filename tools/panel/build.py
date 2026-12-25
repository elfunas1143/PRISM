"""Piezas dibujadas de la interfaz Panel -> src/ProjectLauncher/Branding/panel.svgs

Parte del generador del lienzo https://claude.ai/artifact/8REg7qD9mSSi7cFd67SBYS. Cada pieza es un fragmento de SVG en las
coordenadas del lienzo (x -151..1175, y 11..757). Uso: python tools/panel/build.py"""
import re,sys,pathlib
here=pathlib.Path(__file__).parent; sys.path.insert(0,str(here)); sys.dont_write_bytecode=True
import shapes,screens_main,screens_more
pages=[screens_main.main,screens_main.ajustes,*screens_more.OUT.values()]
GRAD=re.compile(r'<(linearGradient|radialGradient|clipPath) id="(.*?)".*?</\1>',re.S)
def soft(m):
    """ThorVG no desenfoca: el resplandor se hace con trazos cada vez más anchos"""
    e=re.sub(r' *filter="[^"]*"','',m[0]); c=re.search(r'fill="(.*?)"',e)[1]; o=float((re.search(r'opacity="(.*?)"',e) or [0,'1'])[1])
    if 'b9)' in m[0]: return ''
    n=re.sub(r' (opacity)="[^"]*"','',e)
    return ''.join(n.replace('/>',f' stroke="{c}" stroke-width="{w}" stroke-linejoin="round" opacity="{o*.3:.3f}"/>') for w in (17,12,7,3))
out={}; defs={}
for fn in pages:
    shapes.stretch(1); svg=fn(); k,about=shapes.STRETCH
    name=shapes.PAGE[0]+'-back'
    for part in re.split('(\x01.*?\x02)',svg):
        if part.startswith('\x01'): name=part[1:-1]; continue
        for g in GRAD.finditer(part): defs[g[2]]=g[0]
        part=GRAD.sub('',part)
        part=re.sub(r'<filter.*?</filter>','',part,flags=re.S)
        part=re.sub(r'<(?:path|ellipse)[^>]*filter="[^>]*/>',soft,part)
        part=re.sub(r'</?defs>','',part); part=re.sub(r' (class|style)="[^"]*"','',part)
        for _ in range(4): part=re.sub(r'<g[^>]*>\s*</g>','',part)
        part=re.sub(r'\s+/>','/>',part).strip()
        if part and k!=1: part=f'<g transform="matrix({k} 0 0 1 {about*(1-k):.3f} 0)">{part}</g>'
        if part: out[name]=out.get(name,'')+part
# videos y ajustes comparten marco, orbe y filas
for k in [k for k in out if k.startswith('videos-o')]: del out[k]
text=''
for n,p in out.items():
    ids=sorted(set(re.findall(r'url\(#(.*?)\)',p)))
    text+=f'@{n}\n'+('<defs>'+''.join(defs[i] for i in ids)+'</defs>' if ids else '')+p.replace('\n','')+'\n'
(here.parent.parent/'src/ProjectLauncher/Branding/panel.svgs').write_text(text,encoding='utf-8',newline='\n')
for n,p in out.items(): print(n,len(p))
