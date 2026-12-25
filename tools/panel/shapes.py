import math
# Sistema de coordenadas: el de las capturas 4:3 (1024 de ancho, y 11..757), ampliado a 16:9
X0,Y0,VW,VH=-151,11,1326,746
K=1440/VW
def px(x): return round((x-X0)*K,1)
def py(y): return round((y-Y0)*K,1)
f=lambda v:('%.2f'%v).rstrip('0').rstrip('.')

# ---------- letra de títulos (trazos propios) ----------
G={
'A':(4,'M0 5V0H4V5M0 3H4'),'B':(4,'M0 0H4V5H0ZM0 2.4H4'),'C':(4,'M4 0H0V5H4'),'D':(4,'M-.4 0H4V5H-.4M.6 0V5'),
'E':(4,'M4 0H0V5H4M0 2.5H3.6'),'F':(4,'M4 0H0V5M0 2.5H3.6'),'G':(4,'M4 0H0V5H4V2.6H2'),'H':(4,'M0 0V5M4 0V5M0 2.5H4'),
'I':(3,'M0 0H3M1.5 0V5M0 5H3'),'J':(3.6,'M2 0H3.6V5H0V3.4'),'K':(4,'M0 0V5M4 0L.6 2.5L4 5'),'L':(4,'M0 0V5H4'),
'M':(4.6,'M0 5V0H.5L2.3 2L4.1 0H4.6V5'),'N':(4,'M0 5V0H.4L3.6 5H4V0'),'O':(4,'M0 0H4V5H0Z'),'P':(4,'M0 5V0H4V3H0'),
'Q':(4,'M0 0H4V5H0ZM2.4 3.4L4.4 5.6'),'R':(4,'M0 5V0H4V3H0M1.8 3L4 5'),'S':(4,'M4 0H0V2.5H4V5H0'),'T':(4,'M0 0H4M2 0V5'),
'U':(4,'M0 0V5H4V0'),'V':(4,'M0 0V2.4L2 5L4 2.4V0'),'W':(4.8,'M0 0V5H4.8V0M2.4 1.6V5'),'X':(4,'M0 0L4 5M4 0L0 5'),
'Y':(4,'M0 0V2.6H4V0M2 2.6V5'),'Z':(4,'M0 0H4V.4L0 4.6V5H4'),
'0':(4,'M0 0H4V5H0Z'),'1':(2.4,'M0 .4H1.4V5M0 5H2.8'),'2':(4,'M0 0H4V2.5H0V5H4'),'3':(4,'M0 0H4V5H0M1 2.5H4'),'4':(4,'M0 0V3H4M3 0V5'),
'5':(4,'M4 0H0V2.5H4V5H0'),'6':(4,'M4 0H0V5H4V2.5H0'),'7':(4,'M0 0H4V5'),'8':(4,'M0 0H4V5H0ZM0 2.5H4'),'9':(4,'M4 2.5H0V0H4V5H0'),
'-':(3,'M0 2.5H3'),'.':(0,'M0 4.9V5'),':':(0,'M0 1.4V1.5M0 3.9V4'),'+':(4,'M0 2.5H4M2 .5V4.5'),'¿':(3.4,'M3.4 5H0V3H1.7V2M1.7 0V.1'),'?':(3.4,'M0 0H3.4V2.4H1.7V3.2M1.7 4.9V5')}
ACC={'Á':'A','É':'E','Í':'I','Ó':'O','Ú':'U','Ñ':'N'}
def title(x,y,s,h,fill,slope=0,sx=1.0,anchor='l',extra='',sw=1.05,gap=1.95):
    """título con la letra de bloques; h = altura de mayúscula en px, (x,y) = base izquierda"""
    u=h/6; d='';cx=0
    for ch in s.upper():
        if ch==' ': cx+=3.6; continue
        base=ACC.get(ch,ch); w,p=G[base]
        import re
        d+=shift(p,cx)
        if ch in ACC:
            d+= f'M{f(cx+.6)} -1.55H{f(cx+w-.6)}' if ch=='Ñ' else f'M{f(cx+w/2-.3)} -1.1L{f(cx+w/2+.7)} -2'
        cx+=w+gap
    W=(cx-gap+1)*u*sx
    if anchor=='r': x-=W
    if anchor=='m': x-=W/2
    m=f'matrix({f(u*sx)} {f(slope*u*sx)} 0 {f(u)} {f(x+.5*u*sx)} {f(y-5.5*u)})'
    m=f'matrix({u*sx:.4f} {slope*u*sx:.4f} 0 {u:.4f} {f(x+.5*u*sx)} {f(y-5.5*u)})'
    return f'<path d="{d}" transform="{m}" fill="none" stroke="{fill}" stroke-width="{sw}" stroke-linecap="square" stroke-linejoin="miter" {extra}/>'
def shift(p,dx):
    out='';i=0;import re
    toks=re.findall(r'[MLHVZ]|-?\d*\.?\d+',p); cmd=None;k=0
    for t in toks:
        if t in 'MLHVZ': cmd=t;k=0;out+=t
        else:
            v=float(t)
            if cmd=='V': out+=f(v)
            elif cmd=='H': out+=f(v+dx)
            else:
                out+= (f(v+dx)+' ') if k%2==0 else f(v)
                k+=1
    return out
FONT="'Share','Trebuchet MS',sans-serif"
# ---------- de 4:3 a 16:9 ----------
# Las coordenadas son las de las capturas 4:3. Cada pantalla se ensancha STRETCH[0] veces alrededor de x = STRETCH[1]
# (PanelPage.Wide en el programa) y lo redondo se compensa para que siga siéndolo.
STRETCH=[1.0,512]
def stretch(size,about=512): STRETCH[:]=[size,about]
def true(cx,g):
    """un grupo que conserva sus proporciones alrededor de cx aunque la pantalla se ensanche"""
    k=1/STRETCH[0]
    return g if k==1 else f'<g transform="matrix({k:.5f} 0 0 1 {cx*(1-k):.3f} 0)">{g}</g>'
def T(x,y,s,size,fill='#8fc83c',anchor='start',slope=0,sx=1,ls=0,extra=''):
    a={'l':'start','r':'end','m':'middle'}.get(anchor,anchor)
    return f'<text transform="matrix({sx:.3f} {slope*sx:.4f} 0 1 {f(x)} {f(y)})" font-size="{f(size)}" fill="{fill}" text-anchor="{a}"'+(f' letter-spacing="{ls}"' if ls else '')+f' {extra}>{s}</text>'
def P(pts,close=True): return 'M'+'L'.join(f'{f(a)} {f(b)}' for a,b in pts)+('Z' if close else '')
def poly(pts,fill,stroke='none',sw=0,op=1,close=True,extra=''):
    return f'<path d="{P(pts,close)}" fill="{fill}"'+(f' stroke="{stroke}" stroke-width="{sw}"' if stroke!='none' else '')+(f' opacity="{op}"' if op!=1 else '')+f' {extra}/>'
def path(d,fill='none',stroke='none',sw=0,op=1,extra=''):
    return f'<path d="{d}" fill="{fill}"'+(f' stroke="{stroke}" stroke-width="{sw}"' if stroke!='none' else '')+(f' opacity="{op}"' if op!=1 else '')+f' {extra}/>'
def el(cx,cy,rx,ry,fill,stroke='none',sw=0,op=1,extra='',raw=False):
    if rx==ry and not raw: rx=rx/STRETCH[0]
    return f'<ellipse cx="{f(cx)}" cy="{f(cy)}" rx="{f(rx)}" ry="{f(ry)}" fill="{fill}"'+(f' stroke="{stroke}" stroke-width="{sw}"' if stroke!='none' else '')+(f' opacity="{op}"' if op!=1 else '')+f' {extra}/>'
class Warp:
    """perspectiva de los paneles: y' = c+(y-c)(1+k(x-x0))"""
    def __init__(s,c,k,x0): s.c,s.k,s.x0=c,k,x0
    def p(s,x,y): return (x, s.c+(y-s.c)*(1+s.k*(x-s.x0)))
    def slope(s,y): return (y-s.c)*s.k
    def pts(s,l): return [s.p(*q) for q in l]
    def T(s,x,y,t,size,fill,anchor='start',**kw):
        a,b=s.p(x,y); return T(a,b,t,size*(1+s.k*(x-s.x0)),fill,anchor,s.slope(y),**kw)
    def title(s,x,y,t,h,fill,**kw):
        a,b=s.p(x,y); return title(a,b,t,h,fill,slope=s.slope(y),**kw)

# ---------- fondo: teselado de pentágonos sobre un cilindro visto desde dentro ----------
def tess(yaw=0,pitch=0,cell=.052,depth=.26,scale=360,cx=512,cy=330,bright=1.0,color='#0b8f12',ph=0):
    e=[(math.cos(math.radians(60*k+ph)),math.sin(math.radians(60*k+ph))) for k in range(6)]
    add=lambda *v:(sum(a for a,_ in v),sum(b for _,b in v)); mul=lambda s,v:(s*v[0],s*v[1])
    t1=add(mul(4,e[0]),e[1]); t2=add(mul(4,e[1]),e[2]); segs={}
    R=24
    for i in range(-R,R+1):
        for j in range(-R,R+1):
            c=add(mul(i,t1),mul(j,t2))
            if abs(c[0]*cell)>2.0 or abs(c[1]*cell)>2.2: continue
            for k in range(6):
                a=add(c,mul(2,e[k])); b=add(a,e[(k+1)%6]); d=add(b,e[(k+2)%6]); g=add(c,mul(2,e[(k+1)%6]))
                for p,q,L in((c,a,1),(a,b,0),(b,d,0),(d,g,0)):
                    key=tuple(sorted(((round(p[0],2),round(p[1],2)),(round(q[0],2),round(q[1],2)))))
                    segs[key]=max(L,segs.get(key,0))
    def proj(p):
        th=p[0]*cell+yaw; z=math.cos(th)+depth
        if z<.16 or abs(th)>2: return None
        return cx+scale*math.sin(th)/z*1.0, cy+scale*(p[1]*cell+pitch)/z
    B=[[] for _ in range(6)]
    for (p,q),L in segs.items():
        a,b=proj(p),proj(q)
        if not a or not b: continue
        if max(a[0],b[0])<X0 or min(a[0],b[0])>X0+VW or max(a[1],b[1])<Y0 or min(a[1],b[1])>Y0+VH: continue
        mx,my=(a[0]+b[0])/2,(a[1]+b[1])/2
        d=min(1,math.hypot((mx-512)/700,(my-330)/520)); lv=min(5,int(d*4.4)+L)
        B[lv].append(f'M{a[0]:.0f} {a[1]:.0f}L{b[0]:.0f} {b[1]:.0f}')
    o=''
    for n,l in enumerate(B):
        if l: o+=f'<path d="{"".join(l)}" stroke="{color}" stroke-width="{f(.9+n*.32)}" stroke-opacity="{f((.10+n*.105)*bright)}" fill="none" stroke-linecap="round"/>'
    return o
def bg(i,**kw):
    return ''  # la malla la dibuja un shader (PanelKit.MeshShader)
def _bg(i,**kw):
    b=kw.pop('base',('#000f02','#011a03','#022c06'))
    return f'''<defs><radialGradient id="{i}bg" gradientUnits="userSpaceOnUse" cx="500" cy="330" r="760"><stop offset="0" stop-color="{b[0]}"/><stop offset=".5" stop-color="{b[1]}"/><stop offset="1" stop-color="{b[2]}"/></radialGradient></defs><rect x="{X0}" y="{Y0}" width="{VW}" height="{VH}" fill="url(#{i}bg)"/>'''+tess(**kw)

# ---------- degradados comunes ----------
def defs(i):
    def lin(n,st,v='0 0 0 1'):
        a=v.split(); return f'<linearGradient id="{i}{n}" x1="{a[0]}" y1="{a[1]}" x2="{a[2]}" y2="{a[3]}">'+''.join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{p}"/>' for o,c,p in st)+'</linearGradient>'
    def rad(n,st,x=.5,y=.5,r=.5): return f'<radialGradient id="{i}{n}" cx="{x}" cy="{y}" r="{r}">'+''.join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{p}"/>' for o,c,p in st)+'</radialGradient>'
    return '<defs>'+''.join([
     lin('bar',[(0,'#022c06',.9),(.45,'#06480c',.9),(1,'#0f7a1a',.85)],'0 0 1 0'),
     lin('yel',[(0,'#c3cb1a',1),(.18,'#98a106',1),(.55,'#858d00',1),(.85,'#98a106',1),(1,'#bcc41c',1)]),
     lin('yel2',[(0,'#d2d922',1),(.2,'#a5ae08',1),(.6,'#959d02',1),(1,'#c6ce1e',1)]),
     lin('yelx',[(0,'#e2e63a',.85),(.05,'#c6ce1e',.15),(.9,'#c6ce1e',0),(.98,'#dfe43a',.6),(1,'#e6ea4a',.8)],'0 0 1 0'),
     lin('plate',[(0,'#065410',.96),(.6,'#043a0a',.97),(1,'#022804',.98)]),
     lin('plateR',[(0,'#086014',.95),(.5,'#033a08',.97),(1,'#012404',.98)],'0 0 1 0'),
     lin('inner',[(0,'#010d02',.97),(1,'#011a04',.97)]),
     lin('row',[(0,'#02180a',.9),(1,'#033a0c',.9)],'0 0 1 0'),
     lin('bevel',[(0,'#9ad024',1),(.5,'#5d9812',1),(1,'#2f6a0a',1)]),
     rad('glass',[(0,'#0a4a10',.05),(.62,'#0c6a16',.14),(.86,'#1fa02a',.32),(.965,'#7fe03a',.75),(1,'#b6f04a',.55)]),
     rad('glass2',[(0,'#0a5a12',.10),(.7,'#0a5a14',.24),(.93,'#168a20',.34),(1,'#2fae30',.42)]),
     rad('btn',[(0,'#0a7a1a',1),(.45,'#066012',1),(.8,'#12b02a',1),(1,'#58e040',1)]),
     rad('pod',[(0,'#010c02',.95),(.55,'#032a07',.85),(.82,'#0f8a1c',.75),(.95,'#7fe640',.95),(1,'#3faa28',.7)]),
     rad('podS',[(0,'#6a7a4a',.95),(.5,'#4a5a30',.9),(.8,'#2f9a20',.8),(.95,'#a6f04a',1),(1,'#5fc030',.7)]),
     lin('leaf',[(0,'#8fe63a',.75),(.4,'#2fa82a',.45),(1,'#0a5a12',.25)]),
     lin('leafD',[(0,'#1a8a24',.42),(1,'#0a4a10',.12)]),
     lin('tube',[(0,'#7fe63a',.55),(.12,'#1a8a22',.35),(.5,'#0a4a10',.18),(.88,'#1a8a22',.38),(1,'#7fe63a',.6)]),
     lin('tubeH',[(0,'#7fe63a',.5),(.12,'#1a8a22',.32),(.5,'#0a4a10',.16),(.88,'#1a8a22',.36),(1,'#7fe63a',.55)],'0 0 1 0'),
     lin('grey',[(0,'#e6eae6',1),(.5,'#a9b3a9',1),(1,'#6d7a6d',1)],'0 0 1 1'),
     lin('greyD',[(0,'#b8c0b8',1),(1,'#4d5a4d',1)],'0 0 1 1'),
    ])+f'<filter id="{i}b3" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="3"/></filter><filter id="{i}b9" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="10"/></filter></defs>'

def cable(d,w=4,op=.9):
    return path(d,stroke='#0c4a10',sw=w+1.4,op=op,extra='stroke-linecap="round"')+path(d,stroke='#6fb83a',sw=w-.6,op=op*.85,extra='stroke-linecap="round"')+path(d,stroke='#0a3a0c',sw=w-2.4,op=op,extra='stroke-linecap="round"')
def button(i,ch,x,y,rot,rx=25,ry=31):
    # redondos: en 4:3 salían ovalados
    r=(rx+ry)/2+1; g=f'<g transform="translate({x} {y}) scale({1/STRETCH[0]:.5f} 1) rotate({rot})">'
    return g+el(0,0,r+5,r+5,'#2fae30',op=.16,raw=True)+el(0,0,r,r,f'url(#{i}btn)','#8fe64a',2,raw=True)+el(0,0,r-5.5,r-5.5,'none','#0a4a10',1.4,.7,raw=True)+f'<g transform="rotate({-rot*.6:.1f})">{title(0,9.5,ch,19,"#a6f05a",anchor="m",sx=.95)}</g></g>'
def plug(x,y,rot): return f'<g transform="translate({x} {y}) scale({1/STRETCH[0]:.5f} 1) rotate({rot})">'+path('M0 -4H9V4H0ZM11 -3H19V3H11Z','#0c5a14','#7fc83a',1.1)+'</g>'
def btnA(i,label='SELECCIONAR',x=697,y=662,cab=None,tx=None,ty=None,rot=-14):
    cab=cab or f'M{x+42} {y-19}C{x+120} {y-52} {x+215} {y-5} {x+292} 780'
    return cable(cab,3.6)+plug(x+29/STRETCH[0],y-14,-20)+button(i,'A',x,y,rot)+T(tx or x+40,ty or y+27,label,21,'#7fb832',slope=.045,sx=.86)
def btnB(i,label='ATRÁS',x=265,y=660,cab=None,tx=None,ty=None,rot=14):
    cab=cab or f'M{x-42} {y-19}C{x-120} {y-52} {x-250} {y+0} {x-330} 780'
    return cable(cab,3.6)+plug(x-29/STRETCH[0],y-14,200)+button(i,'B',x,y,rot)+T(tx or x-38,ty or y+27,label,21,'#7fb832','r',slope=-.045,sx=.86)
def jack(x,y,s=1,flip=1):
    return f'<g transform="translate({x} {y}) scale({s*flip/STRETCH[0]:.4f} {s})">'+path('M-13 -9C-6 -2 -6 3 -13 9C-4 9 0 9 5 8A9 9 0 1 0 5 -8C0 -9 -5 -7 -13 -9Z','#0b4a10','#6fae2a',1)+el(4,0,8,8,'#021a04','#8fd03a',1.2,raw=True)+path('M-1 -4A6 6 0 0 1 8 -4','none','#b6e84a',1.6)+'</g>'
def stripe(pts,w,i,light='#8cc41e',mid='#3f7e12',dark='#0b4210'):
    d=P(pts,False)
    return path(d,stroke=dark,sw=w+3,extra='stroke-linejoin="miter"')+path(d,stroke=mid,sw=w,extra='stroke-linejoin="miter"')+path(d,stroke=light,sw=max(1.4,w*.32),extra='stroke-linejoin="miter"')


# ---------- piezas ----------
# El programa pone los textos, los juegos y los estados; aquí solo salen formas. M() corta la pantalla en piezas y
# two() saca las dos caras de un elemento (sin elegir y elegido).
PAGE=['']; COUNT=[0]
def M(n): return f'\x01{n}\x02'
def page(name,ttl,svg,*_,**__): return svg
def hit(*_,**__): return ''
def selscript(*_,**__): return ''
def two(i,a,b):
    COUNT[0]+=1
    return M(f'{PAGE[0]}-off{i}')+a+M(f'{PAGE[0]}-on{i}')+b+M(f'{PAGE[0]}-z{COUNT[0]}')
def T(*_,**__): return ''
def title(*_,**__): return ''
def wrap(m,g):
    """un grupo transformado que contiene varias piezas: cada una lleva su propia copia de la transformación"""
    import re
    q=re.split('(\x01.*?\x02)',g)
    return ''.join(x if x.startswith('\x01') else f'<g transform="{m}">{x}</g>' if x else '' for x in q)
