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
def far(svg):
    """los trazos que salen de la pantalla siguen en línea recta, para que en ventanas más altas o más anchas no se corten"""
    import math,xml.etree.ElementTree as ET
    def mul(a,b): return (a[0]*b[0]+a[2]*b[1],a[1]*b[0]+a[3]*b[1],a[0]*b[2]+a[2]*b[3],a[1]*b[2]+a[3]*b[3],a[0]*b[4]+a[2]*b[5]+a[4],a[1]*b[4]+a[3]*b[5]+a[5])
    def mat(s):
        m=(1,0,0,1,0,0)
        for n,a in re.findall(r'(\w+)\(([^)]*)\)',s or ''):
            v=[float(x) for x in re.split(r'[ ,]+',a.strip())]
            if n=='matrix': m=mul(m,v)
            elif n=='translate': m=mul(m,(1,0,0,1,v[0],v[1] if len(v)>1 else 0))
            elif n=='scale': m=mul(m,(v[0],0,0,v[-1],0,0))
            elif n=='rotate':
                c,s_=math.cos(math.radians(v[0])),math.sin(math.radians(v[0])); x,y=v[1:] if len(v)>2 else (0,0)
                m=mul(mul(m,(1,0,0,1,x,y)),mul((c,s_,-s_,c,0,0),(1,0,0,1,-x,-y)))
        return m
    at=lambda m,p:(m[0]*p[0]+m[2]*p[1]+m[4],m[1]*p[0]+m[3]*p[1]+m[5])
    def out(m,p,q):
        """acaba fuera y yendo hacia fuera: los cables que solo asoman por un borde y vuelven no se tocan"""
        (x,y),(a,b)=at(m,p),at(m,q)
        return x<-146 and x<a or x>1170 and x>a or y<16 and y<b or y>752 and y>b
    def on(m,sub):
        toks=re.findall(r'[A-Za-z]|-?\d*\.?\d+',sub); pts=[]; c='M'; k=0
        if re.search('[^MLHVC\\d\\s.,-]',sub): return sub
        while k<len(toks):
            if toks[k].isalpha(): c=toks[k]; k+=1; continue
            if c=='H': pts.append((float(toks[k]),pts[-1][1])); k+=1
            elif c=='V': pts.append((pts[-1][0],float(toks[k]))); k+=1
            else: pts.append((float(toks[k]),float(toks[k+1]))); k+=2
        if len(pts)<2: return sub
        def go(p,q):
            d=math.hypot(p[0]-q[0],p[1]-q[1]) or 1
            return f'{p[0]+(p[0]-q[0])/d*500:.1f} {p[1]+(p[1]-q[1])/d*500:.1f}'
        if out(m,pts[-1],pts[-2]): sub+='L'+go(pts[-1],pts[-2])
        if out(m,pts[0],pts[1]): sub='M'+go(pts[0],pts[1])+'L'+sub[1:]
        return sub
    root=ET.fromstring('<svg>'+svg+'</svg>')
    def walk(e,m):
        m=mul(m,mat(e.get('transform')))
        if e.tag=='path' and 'Z' not in e.get('d'): e.set('d',''.join(on(m,s) for s in re.findall('M[^M]*',e.get('d'))))
        for c in e: walk(c,m)
    walk(root,(1,0,0,1,0,0))
    return ''.join(ET.tostring(c,encoding='unicode') for c in root).replace(' />','/>')
out={n:far(p) for n,p in out.items()}
text=''
for n,p in out.items():
    ids=sorted(set(re.findall(r'url\(#(.*?)\)',p)))
    text+=f'@{n}\n'+('<defs>'+''.join(defs[i] for i in ids)+'</defs>' if ids else '')+p.replace('\n','')+'\n'
(here.parent.parent/'src/ProjectLauncher/Branding/panel.svgs').write_text(text,encoding='utf-8',newline='\n')
for n,p in out.items(): print(n,len(p))
