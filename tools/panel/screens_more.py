from shapes import *
from screens_main import W as WS,frame,orb_obj,row,ROWY,datebox,o_tv
import json
OUT={}
J=lambda l: json.dumps(l,ensure_ascii=False)
def art(n): return ''
def leaf_arm(tx,ty,rot,i,s=1,ic='',n=''):
    return f'<g transform="translate({tx} {ty}) rotate({rot}) scale({s})">{n}'+path('M-104 -34L-60 -52L-14 -40L-6 38L-60 46L-100 30Z',f'url(#{i}leafD)','#1f8a28',1.2)+path('M-14 -40L48 -30L62 0L48 30L-6 38Z',f'url(#{i}leaf)','#8fe63a',2)+path('M-2 -36L4 34M28 -32L34 30','none','#b6ee4a',2,.7)+path('M-100 -30L-60 -20L-14 -34M-98 26L-60 20L-8 32','none','#2fae30',1.4,.7)+ic+'</g>'

# ============ ELEGIR BIBLIOTECA (pantalla de memoria) ============
def juegos():
    i='jg'; PAGE[0]='games'; s=bg(i,ph=8,cy=300)+defs(i)
    s+=path('M330 240C270 330 262 480 300 600C330 700 420 730 476 700','none','#4f9a26',2,.6)
    arms=[(352,196,32,'Recientes',1,1),(670,232,148,'Favoritos',1,1),(352,376,-22,'Colecciones',1,1),(662,366,202,'Aplicaciones',1,1)]
    icon=[path('M18 -14A14 14 0 1 1 17.900 -14M18 -8V0L24 4','none','#d3f46a',3),path('M18 12L4 -2C0 -10 12 -16 18 -7C24 -16 36 -10 32 -2Z','#d3f46a'),path('M2 -11H14L18 -6H34V12H2Z','none','#d3f46a',3),path('M4 -12H14V-2H4ZM22 -12H32V-2H22ZM4 4H14V14H4ZM22 4H32V14H22Z','#d3f46a')]
    for k,(x,y,r,l,_,__) in enumerate(arms):
        up=f'<g transform="translate(18 0) rotate({-r}) translate(-18 0)">{icon[k]}</g>'
        s+=two(k+1,leaf_arm(x,y,r,i,.92,f'<g opacity=".55">{up}</g>'),leaf_arm(x,y,r,i,.92,path('M-14 -40L48 -30L62 0L48 30L-6 38Z','#aab408','#e6ea4a',2,.85)+f'<g transform="translate(0 0)">{up.replace("#d3f46a","#1c4a06")}</g>'))
    s+=M('games-orb')+path('M340 190C352 140 384 108 412 88L424 118C398 132 378 160 368 200Z',f'url(#{i}leaf)','#8fe63a',1.6)
    s+=el(509,262,168,190,f'url(#{i}glass2)','#6f9a1c',2)+path('M350 210A168 190 0 0 1 660 190','none','#a6b83a',2,.6)+path('M392 400A168 190 0 0 0 640 382','none','#6f9a1c',2,.6)
    # caja de juegos con tapa en aspa (torre propia)
    def box(a,b,c,ln,op):
        g=poly([(388,204),(546,204),(628,274),(452,300)],a)+poly([(388,204),(452,300),(434,360),(398,274)],b)+poly([(452,300),(628,274),(612,336),(434,360)],c)
        g+=poly([(388,204),(466,242),(452,300),(464,300)],b,op=.6)+poly([(452,200),(560,204),(556,236),(500,256),(468,238)],a,op=1)+poly([(546,214),(628,274),(590,322),(540,240)],b,op=.8)
        g+=''.join(path(f'M{392+q*3} {212+q*11}L{440-q*2} {236+q*11}','none',ln,2,.8) for q in range(8))+''.join(path(f'M{548+q*7} {222+q*6}L{546+q*6} {246+q*7}','none',ln,2,.8) for q in range(11))
        g+=el(506,234,24,17,'none',ln,2.4)+el(506,234,12,8,'none',ln,1.8)+path('M388 204L452 300L628 274M452 300L434 360','none',ln,1.6)+path('M444 326L620 300','none',ln,1.2,.6)
        for a1,b1 in((476,342),(500,338),(566,328),(590,324)): g+=el(a1,b1,8,6,'#0f1a02',ln,1.6)
        return g+el(536,334,6,7,'none',ln,1.8)
    s+=two(0,box('#1d3a08','#2a5a0c','#17300a','#6fae2a',1),box('#5a5a0a','#6f740c','#4a4a0c','#c9cc2a',1))
    s+=path('M476 362A60 30 0 0 0 546 352','none','#5fb83a',2,.7)+path('M508 408C560 410 596 392 610 366','none','#2f9a2c',1.4,.6)
    # placa inferior
    s+=poly([(284,650),(292,640),(318,664),(578,664),(588,680),(572,702),(296,702),(284,690)],f'url(#{i}plate)','#3f8a1c',1.4)+''.join(el(496+q*13,687,4,5,'#021a04','#6fae2a',1.2) for q in range(5))
    s+=poly([(292,544),(316,518),(602,518),(620,541),(712,541),(727,556),(727,664),(717,679),(590,679),(580,665),(326,665),(302,637),(292,637)],f'url(#{i}plateR)','#5fae1c',2)+path('M326 665H580L590 679','none','#9ccc2a',2.4,.8)
    D=[('PRISM','TODOS LOS JUEGOS','148 juegos','12 plataformas'),('PRISM','RECIENTES','18 juegos','Faro del Norte'),('PRISM','FAVORITOS','23 juegos','6 plataformas'),('PRISM','COLECCIONES','7 creadas','96 juegos'),('PRISM','APLICACIONES','9 instaladas','Navegador')]
    for k,(a,b,c,d) in enumerate(D):
        s+=f'<g style="opacity: {{{{s{k}}}}}">'+title(360,548,a,16,'#86c832',sx=1.2)+title(509,584,b,19,'#b9c8b4',anchor='m',sx=1.1)+T(496,621,['TOTAL:','TOTAL:','TOTAL:','TOTAL:','TOTAL:'][k],25,'#86c832','r',sx=.92)+T(510,621,c,25,'#b9c8b4',sx=.92)+T(496,649,['EN:','ÚLTIMO:','EN:','CON:','ÚLTIMA:'][k],25,'#86c832','r',sx=.92)+T(510,649,d,25,'#b9c8b4',sx=.92)+'</g>'
    s+=btnB(i,x=230,y=614,cab='M192 616C90 612 20 660 -50 790',tx=197,ty=667)+btnA(i,x=786,y=614,cab='M828 616C930 612 1000 640 1072 790',tx=814,ty=666)
    h=hit(388,190,240,180,'Todos los juegos','Biblioteca',0)
    for k,(x,y,r,l,_,__) in enumerate(arms): h+=hit(x-70 if x<500 else x-52,y-44,122,88,l,'Biblioteca',k+1)
    h+=hit(140,575,125,105,'Atrás','Main')
    return page('Juegos','Juegos: elegir biblioteca',s,h,selscript(5,0))
OUT['Juegos']=juegos

# ============ BIBLIOTECA (pantalla de disco duro) ============
# los grupos se dibujan en y=0: el programa los coloca según las plataformas y las filas que haya
def biblio():
    i='bb'; PAGE[0]='library'; s=M('library-defs')+defs(i)
    s+=f'<defs><linearGradient id="{i}lp" x1="0" y1="0" x2="1" y2=".5"><stop offset="0" stop-color="#075c06" stop-opacity=".95"/><stop offset="1" stop-color="#109a10" stop-opacity=".92"/></linearGradient><linearGradient id="{i}lh" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0c7a0c"/><stop offset="1" stop-color="#075a08"/></linearGradient><linearGradient id="{i}hd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#075408" stop-opacity=".97"/><stop offset="1" stop-color="#0c7a0e" stop-opacity=".95"/></linearGradient></defs>'
    p=[(446,36),(478,0),(790,3),(827,34),(827,37),(450,37)]
    body=lambda h: poly([(470,0),(827,0),(827,h-9),(817,h),(476,h),(450,h-26),(450,4)],f'url(#{i}lp)','#3fb82a',1.2)
    def plat(on): return el(403,0,63,63,'#7fd63a',op=.18)+el(403,0,58,58,'#0c1a10' if on else '#0c4a10','#c6e83a' if on else '#5fc83a',4)+path('M353 -8A52 52 0 0 1 451 -14Q403 -38 353 -8Z','#ffffff',op=.12)
    g=M('library-headoff')+poly(p,f'url(#{i}lh)','#3fb82a',1.2)+M('library-headon')+poly(p,'#aab408','#d8e030',1.4)+M('library-body')+body(95)+M('library-platoff')+plat(False)+M('library-platon')+plat(True)+M('library-frame')
    g+=poly([(227,190),(240,180),(280,143),(686,150),(718,170),(782,172),(822,214),(822,229),(700,229),(690,222),(443,222),(424,245),(228,245)],f'url(#{i}hd)','#4fc02a',1.8)
    g+=path('M232 183H296L334 219H438','none','#7fd63a',1.8)+el(252,213,7,7,'#043a06','#6fc83a',1.4)+el(268,213,7,7,'#043a06','#6fc83a',1.4)+path('M443 222L424 245','none','#b6ee4a',2.4)
    g+=T(289,169,'TOTAL: 148   MOSTRADOS: 23',19,'#8fe04a',sx=.95)+title(334,204,'BIBLIOTECA',20,'#d3e6cf',sx=1.2)
    g+=path('M268 247C244 280 244 316 280 318C310 318 330 312 344 306','none','#8fd63a',2.4,.8)
    g+=path('M216 494C186 480 188 460 194 440','none','#8fd63a',2.4,.8)+poly([(191,384),(204,367),(292,368),(302,378),(346,376),(358,388),(214,392),(208,470),(192,456)],f'url(#{i}hd)','#4fc02a',1.6)+el(207,385,5,5,'#043a06','#6fc83a',1.2)
    g+=poly([(214,402),(228,389),(430,389),(452,410),(450,511),(428,537),(219,536)],'#065208','#5fd02f',1.8,.97)
    c1='M218 602C150 580 60 620 -10 690'; c2='M322 572C420 530 470 580 486 690'
    g+=cable(c1,3)+cable(c2,3)
    g+=T(148,662,'BUSCAR',17,'#8fe04a','r',slope=-.03,sx=.9)+cable('M166 655C160 668 158 680 158 692',2.4)
    for ch,x,y in(('B',241,607),('A',300,584),('Y',176,634)): g+=f'<g transform="translate({x} {y}) scale(.8) translate({-x} {-y})">'+button(i,ch,x,y,24,30,31)+'</g>'
    return s+wrap('translate(-151 -113.300) scale(1.295)',g)
OUT['Biblioteca']=biblio

# ============ OPCIONES DEL JUEGO ============
WO=Warp(500,-.00012,392)
def small_row(i,W,x0,x1,y,h,label,on,size=25,val=None):
    p=W.pts([(x0+14,y),(x1,y),(x1,y+h-12),(x1-12,y+h),(x0,y+h),(x0,y+12)])
    if on: o=poly(p,'#d4dc2a',op=.3,extra=f'filter="url(#{i}b3)"')+poly(p,f'url(#{i}yel2)')+poly(p,f'url(#{i}yelx)','#d8e030',1.2); c='#2a4a06'
    else: o=poly(p,f'url(#{i}row)')+path(P(W.pts([(x0+14,y),(x0,y+12),(x0,y+h),(x1-12,y+h),(x1,y+h-12)]),False),'none','#5c9a1c',1.8); c='#8fc83a'
    o+=W.T(x0+20,y+h-12,label,size,c,sx=.88)
    if val: o+=W.T(x1-16,y+h-12,val,size-4,c if on else '#6fa82c','r',sx=.88)
    return o
def opciones():
    i='op'; PAGE[0]='options'; s=bg(i,ph=26,cell=.06,pitch=.05,cy=300)+defs(i)
    # tubo superior y brazo izquierdo
    s+=path('M512 -10H576L566 96H504Z',f'url(#{i}tubeH)','#2fae30',1.2)+path('M430 -10V52M486 48C470 50 470 80 480 92','none','#6fb83a',2.4,.8)
    s+=f'<g opacity=".8">'+path('M66 182C66 160 90 154 140 152L226 154C246 156 250 174 250 190L246 330C244 352 226 362 200 360L152 358C120 350 112 330 108 296L82 284Z',f'url(#{i}tube)','#2fae30',1.4)+path('M182 186H300C326 186 334 200 336 220L338 300C338 340 320 360 306 380L284 420L250 390L214 280Z',f'url(#{i}tube)','#2fae30',1.4)+path('M250 180L420 196V290L246 292Z',f'url(#{i}tube)','#1f8a28',1)+path('M80 284L420 296M150 160L146 350M190 176L370 318','none','#4fbe36',1.6,.6)+'</g>'
    # orbe con el disco
    s+=el(521,216,103,139,f'url(#{i}glass)','#a6e63a',2)+path('M424 180C440 110 480 80 524 80C500 130 470 170 450 260C434 240 424 214 424 180Z','#8fe03a',op=.42)+path('M524 80C590 90 620 150 622 210C590 180 560 160 520 150C500 154 480 170 466 200C470 150 490 110 524 80Z','#6fc82a',op=.38)+path('M446 280C470 330 500 350 540 354L600 316C560 330 500 320 446 280Z','#8fe03a',op=.45)
    s+=M('options-disc')+f'<g transform="translate(520 270) skewY(8) scale(1 .94)"><clipPath id="{i}dk"><circle r="59"/></clipPath><g clip-path="url(#{i}dk)"><g transform="translate(-59 -59) scale(1.18)">{art("faro")}</g><circle r="59" fill="#c9d2dc" opacity=".25"/></g><circle r="59" fill="none" stroke="#dfe6ea" stroke-width="2.500"/><circle r="18" fill="#c3ccd3"/><circle r="18" fill="none" stroke="#7d8890" stroke-width="1.500"/><circle r="6" fill="#0a1a0c"/><path d="M-50 -30A59 59 0 0 1 -20 -55L-7 -17L-16 -9ZM50 30A59 59 0 0 1 20 55L7 17L16 9Z" fill="#fff" opacity=".28"/></g>'
    s+=M('options-viewer')
    s+=poly([(634,350),(662,314),(832,322),(842,334),(832,512),(820,519),(660,522),(660,536),(642,546),(632,538)],f'url(#{i}plateR)','#4f9a1c',1.6)
    s+=stripe([(646,404),(646,352),(668,324)],4,i)+stripe([(650,440),(650,512),(636,536)],4,i)
    s+=f'<path d="M674 324L818 329V513L669 521Z" fill="#000"/><clipPath id="{i}vs"><path d="M678 328L814 333V509L673 517Z"/></clipPath><g clip-path="url(#{i}vs)"><g transform="matrix(1.900 .05 0 1.900 660 326)">{art("faro")}</g></g><path d="M674 324L818 329V513L669 521Z" fill="none" stroke="#0a3a0c" stroke-width="3"/>'+M('options-panel')+path('M678 328L814 333V372L676 430Z','#fff',op=.06)
    # panel central
    s+=poly([(326,368),(360,328),(420,330),(438,358),(582,358),(604,343),(640,346),(652,360),(642,378),(634,410),(634,600),(612,644),(540,650),(372,645),(364,620),(366,540),(326,500)],f'url(#{i}inner)','#5c9a1c',2)
    s+=stripe([(328,370),(352,408),(376,408),(376,460),(388,478),(388,622)],3.4,i)+stripe([(352,408),(644,411)],2.6,i)+stripe([(372,630),(592,608),(592,642)],5,i)+path('M606 412V600L596 616M626 580L634 600M524 632L536 652','none','#5c9a1c',2)
    s+=T(358,392,'Faro del Norte',26,'#b9d08a',slope=.01,sx=.9)
    L=[('JUGAR',None),('TRÁILER','2'),('MÚSICA','1'),('FICHA',None),('AJUSTES',None)]; Y=[414,455,496,537,577]; LK=[None,'Trailer','Reproductor',None,None]
    h=''
    for k,(l,v) in enumerate(L):
        s+=two(k,small_row(i,WO,392,596,Y[k],36,l,False,24,v),small_row(i,WO,392,596,Y[k],36,l,True,24,v)); h+=hit(388,Y[k]-2,212,40,l.capitalize(),LK[k],k)
    s+=cable('M164 162C156 100 200 90 246 108C290 130 260 160 236 170C190 200 210 270 250 330C290 390 330 420 352 452M172 158C200 110 240 120 262 170C300 260 250 350 284 420C300 466 330 480 352 474',5,.95)+jack(352,453,.7)+jack(352,474,.7)
    s+=path('M892 6C930 30 950 44 966 50L1012 -10Z',f'url(#{i}plate)','#3f8a1c',1.6,.8)
    s+=btnB(i,x=295,y=640,cab='M262 630C190 590 80 640 30 790',tx=262,ty=664)+btnA(i,x=700,y=643,cab='M736 628C800 600 890 640 930 790',tx=740,ty=668)
    # ficha rápida bajo el visor
    s+=T(676,552,'PlayStation 2 · 2004',20,'#8fc83a',sx=.9)+T(676,577,'14 h 20 min jugadas',20,'#8fc83a',sx=.9)
    h+=hit(180,600,150,90,'Atrás','Biblioteca')
    return page('Opciones','Opciones del juego',s,h,selscript(5,0))
OUT['Opciones']=opciones

# ============ BUSCADOR (teclado) ============
def buscar():
    i='bu'; PAGE[0]='search'; s=bg(i,ph=5,bright=.55,base=('#000400','#000a01','#011203'))+defs(i); g=''
    g+=f'<g opacity=".42">'+title(212,206,'BIBLIOTECA',17,'#5f9a22',slope=.03,sx=1.25)+poly([(219,215),(398,224),(398,254),(230,247),(219,236)],'#6a7204')+T(236,240,'Todos los juegos',19,'#1c3a06',slope=.03)+'</g>'
    g+=path('M556 214C600 205 640 188 720 187C790 188 830 210 850 250','none','#2f6a14',10,.35)
    g+=poly([(122,288),(150,272),(236,272),(256,290),(310,254),(690,254),(702,244),(780,214),(880,228),(904,258),(904,330),(890,346),(890,352),(880,360),(880,480),(866,504),(790,504),(776,492),(250,494),(240,500),(150,500),(124,470)],f'url(#{i}plate)','#2f7a1c',1.6,.93)
    g+=poly([(270,292),(312,256),(692,256),(704,246),(786,246),(788,296),(280,300)],'#000500','#4f8a1c',1.4)+poly([(150,308),(806,308),(824,292),(872,292),(880,300),(880,360),(880,460),(866,478),(270,478),(262,484),(160,484),(150,470)],'#000a01','#4f8a1c',1.4,.9)
    g+=''.join(el(a,b,6,6,'#021a04','#6fae2a',1.4) for a,b in[(736,209),(758,209),(841,255),(858,266),(129,329),(129,347),(829,489),(851,489)])
    g+=cable('M740 206C760 176 836 176 840 210C850 230 846 240 842 252M852 492C840 530 790 540 760 510C746 494 744 484 740 480M826 492C806 556 740 560 700 500',2.4,.7)
    g+=title(540,245,'BUSCAR JUEGO',14,'#a6d83a',anchor='m',sx=1.3)+T(314,281,'far',24,'#c6d8b0')+T(776,280,'1 juego',18,'#8fc83a','r')
    key=[]; 
    for r,l in enumerate(['LISTO','MAYÚSCULAS','BLOQ MAYÚS','ACENTOS','SÍMBOLOS']):
        y=317+r*32; p=[(170,y),(389,y),(389,y+26),(156,y+26),(156,y+12)]
        key.append((p,l,272,y+20,18,(156,y,234,26)))
    cols=[400,447,494,541,589,636,687,734,781,828]
    R=['abcdefg123','hijklmn456','ñopqrst789','uvwxyz']
    for r,t in enumerate(R):
        for c,ch in enumerate(t):
            y=317+r*32; x=cols[c]; p=[(x+10,y),(x+40,y),(x+40,y+26),(x,y+26),(x,y+10)]; key.append((p,ch,x+20,y+20,20,(x,y,40,26)))
    key+= [([(700,413),(868,413),(868,438),(687,438),(687,425)],'BORRAR',778,431,18,(687,413,182,26)),([(398,445),(678,445),(678,470),(398,470)],'ESPACIO',538,463,18,(398,445,280,26)),([(700,445),(774,445),(774,470),(687,470),(687,457)],'‹',730,464,22,(687,445,88,26)),([(792,445),(868,445),(868,470),(780,470),(780,457)],'›',824,464,22,(780,445,88,26))]
    order=[n for n,k in enumerate(key)]; q=lambda x,y:(x*1.7-358.4,y*1.7-269.5); h=''
    start=[n for n,k in enumerate(key) if k[1]=='o'][0]
    for n,(p,l,x,y,sz,b) in enumerate(key):
        left=n<5
        g+=two(n,poly(p,f'url(#{i}bar)' if left else '#010c02','#3f7a1c',1.2)+T(x,y,l,sz,'#a6cf6a','m'),poly(p,f'url(#{i}yel2)','#e0e63a',1.4)+T(x,y,l,sz,'#1c3a06','m'))
        a,c=q(b[0],b[1]); h+=hit(a,c,b[2]*1.7,b[3]*1.7,'Tecla '+l,'Biblioteca' if n==0 else None,n)
    g+=cable('M252 564C210 540 150 550 100 640M768 562C810 536 880 550 930 640',2.6,.7)
    for ch,x,y in(('B',276,567),('A',743,566)): g+=f'<g transform="translate({x} {y}) scale(.72) translate({-x} {-y})">'+button(i,ch,x,y,10 if ch=='B' else -10,33,30)+'</g>'
    g+=T(240,590,'ATRÁS',18,'#5f8a22','r',slope=-.05)+T(780,585,'SELECCIONAR',18,'#5f8a22',slope=.05)
    s+=wrap('translate(-358.400 -269.500) scale(1.700)',g)
    a,c=q(190,540); h+=hit(a,c,190,95,'Atrás','Biblioteca')
    return page('Buscar','Buscar juego',s,h,selscript(len(key),start))
OUT['Buscar']=buscar

# ============ MÚSICA (colección) ============
WM=Warp(330,-.00022,330)
def musica():
    # coordenadas de la captura de 640x480 (192..832,144..624) ampliadas x1.6
    i='mu'; PAGE[0]='music'; s=bg(i,ph=16,cell=.05,bright=.7,base=('#000a01','#011303','#011c04'),cx=420)+defs(i); g=''
    g+=path('M716 128L842 128V188L806 230C770 226 736 220 706 176Z',f'url(#{i}tube)','#3fae30',1.4)+path('M682 178L734 228L742 246L700 262L640 252L628 236Z',f'url(#{i}tube)','#8fe63a',1.8)+path('M694 190L640 250M730 230L664 256','none','#a6ee4a',2,.6)+path('M676 262L704 298L700 336L640 356','none','#6fd63a',2,.7)
    g+=path('M500 462C450 500 416 560 400 640H612L620 548L570 550Z',f'url(#{i}tubeH)','#3fae30',1.4)+path('M480 484L442 520L426 590L440 640M556 540L548 600L520 582L442 520','none','#6fd63a',1.8,.6)
    g+=el(592,340,98,108,f'url(#{i}glass)','#b6ee4a',2)+path('M500 290C520 250 560 232 604 234C650 240 684 280 690 330C676 300 640 270 590 266C550 266 520 280 500 290Z','#a6ec3a',op=.55)+path('M640 440C680 410 694 370 690 330C670 370 660 400 610 436Z','#8fe03a',op=.5)+path('M552 262L564 254H604L600 290H588V270H574L570 288H552Z','#a6ec3a',op=.65)
    g+=path('M598 246C600 180 620 158 646 160C680 160 690 178 712 178M664 184C640 180 616 200 604 240M734 250C760 280 752 330 730 360C712 384 712 400 710 424','none','#0c4a10',5)+path('M598 246C600 180 620 158 646 160C680 160 690 178 712 178M664 184C640 180 616 200 604 240M734 250C760 280 752 330 730 360C712 384 712 400 710 424','none','#8fd63a',3,.9,'stroke-dasharray="7 4"')
    # disco
    g+=f'<defs><linearGradient id="{i}cd" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#e8ece8"/><stop offset=".35" stop-color="#8f988f"/><stop offset=".5" stop-color="#d6dcd6"/><stop offset=".7" stop-color="#6f7a70"/><stop offset="1" stop-color="#b9c2b9"/></linearGradient></defs><g transform="translate(581 356) rotate(-8) skewY(6)">'+el(0,0,60,83,f'url(#{i}cd)','#eef2ee',1.6)+path('M0 0L-46 -53A60 83 0 0 1 -16 -80ZM0 0L46 53A60 83 0 0 1 16 80Z','#fff',op=.35)+el(8,0,20,27,'#4d574d','#eef2ee',2)+el(8,0,13,18,'#9aa59a','#2a332a',1.4)+el(8,0,7,10,'#0a1a0c')+'</g>'
    # panel
    g+=poly([(278,188),(312,158),(456,170),(468,164),(612,184),(638,204),(638,231),(524,214),(498,212),(326,192),(306,204)],f'url(#{i}plateR)','#4f9a1c',1.6)
    g+=poly([(260,196),(276,188),(302,216),(306,240),(306,452),(292,464),(268,498),(258,486),(270,334),(254,318)],f'url(#{i}plate)','#3f8a1c',1.4)
    g+=poly([(306,206),(498,220),(498,462),(296,464)],f'url(#{i}inner)')
    g+=stripe([(276,188),(306,208),(326,196),(500,216)],3,i)+stripe([(304,250),(294,462)],4,i)+poly([(270,498),(290,466),(388,464),(368,496)],f'url(#{i}plate)','#6fae1c',1.5)+poly([(372,494),(392,464),(502,461),(486,480),(470,484)],f'url(#{i}plate)','#6fae1c',1.5)
    g+=jack(276,216,.62,-1)+jack(276,231,.62,-1)
    g+=title(328,186,'MÚSICA',18,'#a6e03a',slope=.075,sx=1.25)+T(520,188,'8 ELEMENTOS',14,'#d3e6c0',slope=.075)
    A=[('Audio en curso','MAREA ALTA','LUZ DE ONDAS','12','48:06'),('Bandas sonoras','CIUDAD NEÓN','VARIOS','22','1:12:40'),('Marea alta','MAREA ALTA','LUZ DE ONDAS','12','48:06'),('Puerto norte','PUERTO NORTE','LA DÁRSENA','10','41:22'),('Coral','CORAL','MIRA OLÍN','9','37:15'),('Playlists','PARA JUGAR','6 LISTAS','84','5:31:09'),('Favoritas','FAVORITAS','VARIOS','58','3:52:47'),('Cola','COLA','EN ESPERA','7','29:14')]
    Y=[205,236,266,298,328,360,392,426]; h=''
    q=lambda x,y:((x-192)*1.555+13,(y-144)*1.555+11)
    WW=Warp(330,-.0003,410)
    for k,a in enumerate(A):
        y=Y[k]; hh=31 if k==0 else 27
        x0=314-k*.8; W=WW
        def rw(on):
            p=W.pts([(x0,y),(484,y),(494,y+10),(494,y+hh),(x0+12,y+hh),(x0,y+hh-12)])
            sty=poly(p,f'url(#{i}yel2)','#e6ea3a',1.4) if on else poly(p,f'url(#{i}bar)','#3f8a1c',1.2)
            return sty+W.T(x0+16,y+hh-8,a[0].upper(),16.5,'#1c3a06' if on else '#a6d85a',sx=.96)
        g+=two(k,rw(False),rw(True)); b=q(310,y-1); h+=hit(b[0],b[1],290,46,a[0],'Reproductor',k)
    # ficha
    g+=poly([(488,462),(560,460),(588,424),(776,423),(787,508),(768,540),(572,550)],f'url(#{i}bar)','#5fc82a',1.8)
    for k,a in enumerate(A):
        g+=f'<g style="opacity: {{{{s{k}}}}}">'+T(596,449,a[1],21,'#e6f0dc',sx=.98)+T(596,465,'ARTISTA:',11,'#8fd63a')+T(597,479,a[2],15,'#e6f0dc')+T(597,494,'CANCIONES:',11,'#8fd63a')+T(598,510,a[3],15,'#e6f0dc')+T(598,524,'DURACIÓN:',11,'#8fd63a')+T(599,541,a[4],16,'#e6f0dc')+'</g>'
    g+=cable('M314 542C270 520 180 530 70 640M704 566C760 540 860 560 950 660',3,.85)
    for ch,x,y,r in(('B',340,554,18),('A',679,581,-22)): g+=f'<g transform="translate({x} {y}) scale(.72) translate({-x} {-y})">'+button(i,ch,x,y,r,30,33)+'</g>'
    g+=T(302,565,'ATRÁS',15,'#8fc83a','r')+T(712,583,'SELECCIONAR',14,'#8fc83a',slope=-.04)
    s+=wrap('translate(-285.560 -212.920) scale(1.555)',g)
    b=q(266,526); h+=hit(b[0],b[1],155,90,'Atrás','Main')
    return page('Musica','Música',s,h,selscript(8,0))
OUT['Musica']=musica

# ============ REPRODUCTOR DE MÚSICA ============
WP=Warp(330,.00021,380)
def reproductor():
    i='rp'; PAGE[0]='player'; s=bg(i,yaw=-.2,ph=12,cell=.055,cx=430)+defs(i)
    s+=f'<defs><radialGradient id="{i}pk" cx=".5" cy=".5" r=".5"><stop offset="0" stop-color="#ff1fa0"/><stop offset=".45" stop-color="#e01a8c" stop-opacity=".95"/><stop offset=".75" stop-color="#a02a5a" stop-opacity=".5"/><stop offset="1" stop-color="#5a7a10" stop-opacity="0"/></radialGradient></defs>'
    # maquinaria de cristal
    s+=path('M160 10C200 0 250 20 300 30L352 110L330 160L240 160C220 110 200 60 150 50Z',f'url(#{i}tube)','#2fae30',1.4)+path('M200 22C226 60 236 110 236 158M262 26C270 70 280 120 310 156M160 50C220 44 280 50 330 90','none','#5fd03a',1.8,.5)
    s+=path('M-160 250C-60 280 40 288 130 278V390C40 396 -60 396 -160 420Z',f'url(#{i}tube)','#2fae30',1.4)+path('M88 292C82 320 84 350 90 382M50 288C30 330 34 366 56 392','none','#8fe63a',2.2,.7)
    s+=path('M220 470L330 470C320 510 290 530 230 536C200 540 180 546 164 540C190 520 214 500 220 470Z',f'url(#{i}tube)','#1f8a28',1.2,.8)
    s+=cable('M170 40C120 36 70 20 40 70C10 130 60 150 70 180C80 216 104 240 116 196C126 160 160 146 208 160M-160 210C-40 230 40 300 46 340C50 380 20 410 -160 440',4.4,.95)
    s+=el(252,287,134,130,'#8fe03a',op=.14)+el(252,287,127,127,'#2f7a10')+el(252,287,127,127,f'url(#{i}glass)','#c6ee3a',2.2)
    s+=path('M130 250C170 176 240 150 310 178C350 200 372 240 378 270C330 210 230 200 130 250Z','#b6e83a',op=.42)+path('M128 310C160 380 210 410 262 412C330 408 366 360 376 320C330 372 230 372 128 310Z','#9fd62a',op=.42)
    s+=el(268,300,98,92,f'url(#{i}pk)',op=.95)+path('M340 226C300 236 280 260 270 290C290 260 320 250 372 256Z','#3a0a2a',op=.45)
    s+=path('M236 256C240 300 246 340 262 370C276 384 284 360 282 330C280 290 270 262 250 268C236 280 250 252 274 254C292 262 296 290 290 304','none','#1a0a14',2.2,.9)+path('M190 320C210 280 214 260 206 226M212 390C216 340 232 310 262 300','none','#5a0a3a',1.6,.5)
    # marco
    s+=poly([(356,120),(402,64),(416,56),(600,50),(840,64),(936,92),(938,134),(895,138),(868,110),(398,136),(384,150)],f'url(#{i}plate)','#2f7a1c',1.2,.95)
    s+=poly([(384,152),(398,138),(866,114),(886,140),(890,494),(868,508),(372,487),(372,396),(384,384)],'#011a03',op=.96)
    s+=poly([(332,120),(352,120),(384,152),(384,384),(370,398),(370,488),(332,530),(330,516),(352,480)],f'url(#{i}plateR)','#2f7a1c',1.2)
    s+=stripe([(352,122),(380,152),(380,382),(366,396),(366,488),(332,528)],5,i)+stripe([(384,150),(399,136),(868,112),(894,136),(938,133)],3.4,i)
    s+=poly([(330,532),(366,492),(868,514),(892,514),(910,494),(940,520),(940,590),(905,612),(588,604),(568,578),(356,576)],f'url(#{i}plate)','#2f7a1c',1.2,.95)+stripe([(366,490),(868,512),(890,512),(908,492)],3.4,i)+path('M566 584L582 604','none','#8cc41e',2)
    s+=jack(359,164,.8)+jack(359,187,.8)+jack(339,376,.6)+jack(339,412,.6)+jack(339,430,.6)
    s+=WP.T(438,83,'12 canciones',24,'#a9b8a2',sx=.92)+WP.title(396,115,'MAREA ALTA',21,'#86d02a',sx=1.12)
    TR=[('Faro sin luz','03:41'),('Marea alta','04:12'),('Luz de ondas','03:58'),('Puerto norte','05:03'),('Coral','03:20'),('Viento sur','04:44'),('Niebla','02:51'),('Dársena','03:36')]
    h=''
    for k,(a,b) in enumerate(TR):
        y=134+k*44
        if k: s+=poly(WP.pts([(386,y),(876,y),(886,y+2),(386,y+3)]),'#000800')
        on=k==1; c='#e6f0dc' if on else '#8fc83a'
        s+=WP.T(404,y+33,f'{k+1}. {a}',25,c,sx=.92)+WP.T(828,y+33,b,25,c,'r',sx=.92)
        if on: s+=WP.T(390,y+32,'›',25,'#e6f0dc')
    # contador
    s+=poly([(122,408),(136,402),(348,398),(344,500),(332,516),(326,487),(136,484),(120,468)],f'url(#{i}plate)','#5c9a1c',2)+poly([(138,412),(324,410),(322,478),(138,474)],'#000400','#2f6a1c',1.4)
    s+=title(306,449,'01:24',25,'#a6d83a',anchor='r',sx=.62,sw=.8)+poly([(140,458),(310,462),(310,474),(140,470)],'#010a02','#7fae3a',1.4)
    # botones de transporte
    B=[(359,48),(411,50),(466,51),(521,52),(580,134),(720,142)]; lab=['Anterior','Pausa','Parar','Siguiente','Repetir','Aleatorio']
    ic=[lambda x,y,c:path(f'M{x+10} {y+12}V{y+33}M{x+13} {y+22}L{x+25} {y+12}V{y+33}ZM{x+25} {y+22}L{x+37} {y+12}V{y+33}Z',c,c,2.4),lambda x,y,c:'',lambda x,y,c:path(f'M{x+15} {y+12}H{x+36}V{y+34}H{x+15}Z',c),lambda x,y,c:path(f'M{x+40} {y+12}V{y+34}M{x+12} {y+12}L{x+24} {y+23}L{x+12} {y+34}ZM{x+24} {y+12}L{x+37} {y+23}L{x+24} {y+34}Z',c,c,2.4),lambda x,y,c:T(x+67,y+31,'REPETIR',22,c,'m',slope=.02,sx=.9),lambda x,y,c:T(x+71,y+31,'ALEATORIO',22,c,'m',slope=.02,sx=.9)]
    for k,(x,w) in enumerate(B):
        y=518+(x-359)*.027
        bx=lambda on:path(f'M{x+6} {f(y)}L{x+w-6} {f(y+w*.025)}Q{x+w} {f(y+w*.025)} {x+w} {f(y+7)}V{f(y+38+w*.04)}Q{x+w} {f(y+45+w*.03)} {x+w-6} {f(y+45+w*.025)}L{x+6} {f(y+44)}Q{x} {f(y+44)} {x} {f(y+38)}V{f(y+6)}Q{x} {f(y)} {x+6} {f(y)}Z',f'url(#{i}yel2)' if on else '#02300a','#d8e030' if on else '#3f9a26',2)
        s+=two(k,bx(0)+ic[k](x,round(y),'#8fe03a'),bx(1)+ic[k](x,round(y),'#1c3a06')); h+=hit(x,y,w,48,lab[k],None,k)
    s+=btnB(i,x=235,y=648,cab='M196 634C90 604 -40 640 -170 780',tx=190,ty=688)+btnA(i,x=760,y=650,cab='M800 634C880 606 980 650 1080 780',tx=806,ty=690)
    h+=hit(130,612,145,95,'Atrás','Musica')
    return page('Reproductor','Reproductor de música',s,h,selscript(6,1))
OUT['Reproductor']=reproductor

# ============ VÍDEOS ============
def videos():
    i='vd'; PAGE[0]='videos'; s=bg(i,yaw=.12,pitch=-.05,cell=.06,ph=14)+defs(i)+orb_obj(i)+o_tv(i)
    V=[('Faro del Norte','1:12','faro'),('Astro Granja','2:05','astro'),('Ritmo Kaiju','1:34','kaiju'),('Ciudad Neón','0:58','neon'),('Isla Cometa','1:48','cometa'),('Rally Polar','2:40','rally')]
    s+=f'<clipPath id="{i}tv"><path d="M212 272C250 262 290 258 320 260C324 310 324 366 320 412C286 414 246 410 212 404C206 360 206 314 212 272Z"/></clipPath>'
    for k,v in enumerate(V): s+=f'<g style="opacity: {{{{s{k}}}}}"><g clip-path="url(#{i}tv)"><g transform="matrix(1.320 -.08 0 1.620 200 258)">{art(v[2])}</g></g></g>'
    s+=path('M218 278C250 268 288 264 314 266C300 300 260 316 214 318C212 304 214 292 218 278Z','#fff',op=.16)+path('M212 272C250 262 290 258 320 260C324 310 324 366 320 412C286 414 246 410 212 404C206 360 206 314 212 272Z','none','#dff0cf',3)+el(287,330,186,204,'#2fae30',op=.07)
    s+=frame(i,'VÍDEOS'); h=''
    for k,v in enumerate(V):
        s+=two(k,row(i,ROWY[k],v[0],False,'d' if k==5 else None,v[1]),row(i,ROWY[k],v[0],True,'d' if k==5 else None,v[1])); h+=hit(410,ROWY[k]-3 if k else 178,425,52,v[0],'Trailer',k)
    s+=datebox(i,'Tráiler · 1080p').replace('font-size="29"','font-size="27"')+btnB(i)+btnA(i,'VER')
    h+=hit(180,625,120,75,'Atrás','Main')
    return page('Videos','Vídeos',s,h,selscript(6,2))
OUT['Videos']=videos

# ============ REPRODUCCIÓN DE TRÁILER ============
def trailer():
    i='tr'; PAGE[0]='trailer'; s=defs(i)+f'<defs><linearGradient id="{i}sk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#7a1f2a"/><stop offset=".55" stop-color="#e8702a"/><stop offset="1" stop-color="#f7c45a"/></linearGradient><linearGradient id="{i}sh" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000a01" stop-opacity=".92"/></linearGradient></defs><rect x="{X0}" y="{Y0}" width="{VW}" height="{VH}" fill="url(#{i}sk)"/>'
    s+=el(690,300,150,150,'#fbe3a0',op=.9)+path('M-160 560V430H-90V380H-20V460H40V340H110V440H170V400H230V500H300V420H360V560ZM760 560V420H820V360H890V450H950V330H1030V440H1100V390H1180V560Z','#5a1c2e')
    s+='<g transform="translate(360 40) scale(6.200)"><path d="M24 100C22 70 30 50 40 40L36 24L48 32L56 20L62 34C78 40 80 60 72 70C82 80 82 92 80 100Z" fill="#1c3a30"/><path d="M40 40C34 52 30 70 32 100H24C22 70 30 50 40 40Z" fill="#2f5a46"/><circle cx="58" cy="46" r="3.500" fill="#fff3b0"/><path d="M60 60L76 58L62 66Z" fill="#f7f0e0"/></g>'
    s+=path('M-160 600V520H-60V480H0V560H120V500H210V570H330V520H400V600H700V540H800V500H880V570H980V510H1080V560H1180V780H-160Z','#2a0f1c')+''.join(path(f'M{x} {y}h10v14h-10z','#f7c45a',op=.8) for x,y in[(-120,540),(-90,560),(20,580),(140,520),(170,540),(350,550),(740,560),(830,530),(850,560),(1010,540),(1100,580)])
    s+=f'<rect x="{X0}" y="430" width="{VW}" height="330" fill="url(#{i}sh)"/>'
    s+=M('trailer-chrome')+defs(i).split('</defs>')[0][:0]
    s+=poly([(-100,66),(-80,48),(270,48),(290,68),(290,104),(272,122),(-100,122)],f'url(#{i}plate)','#5c9a1c',1.8,.92)+title(-78,82,'RITMO KAIJU',17,'#86d02a',sx=1.15)+T(-78,110,'Tráiler de lanzamiento',21,'#b9c8b4',sx=.92)
    # mando: contador + botones del reproductor
    s+=poly([(-20,596),(14,560),(1000,560),(1034,596),(1034,650),(1006,676),(640,676),(622,694),(402,694),(384,676),(8,676),(-20,650)],f'url(#{i}plate)','#2f7a1c',1.6,.96)+stripe([(-18,598),(16,563),(998,563),(1032,598)],3.4,i)
    s+=poly([(20,586),(268,586),(268,656),(20,656)],'#000400','#5c9a1c',2)+title(252,627,'00:31',25,'#a6d83a',anchor='r',sx=.62,sw=.8)+poly([(32,638),(256,638),(256,649),(32,649)],'#010a02','#7fae3a',1.4)+jack(1008,612,.8)+jack(1008,636,.8)
    B=[('Anterior',54),('Retroceder',54),('Pausa',54),('Parar',54),('Avanzar',54),('Siguiente',54),('SUBTÍTULOS',146),('AMPLIAR',118)]; x=290;h=''
    I2=['M12 13V33M16 23L28 13V33ZM28 23L40 13V33Z','M14 23L27 13V33ZM27 23L40 13V33Z','','M17 13H37V33H17Z','M14 13L27 23L14 33ZM27 13L40 23L27 33Z','M42 13V33M14 13L26 23L14 33ZM26 13L38 23L26 33Z']
    for k,(l,w) in enumerate(B):
        y=598
        def b(on):
            c='#1c3a06' if on else '#8fe03a'
            r=f'<rect x="{x}" y="{y}" width="{w}" height="46" rx="6" fill="{"url(#"+i+"yel2)" if on else "#02300a"}" stroke="{"#d8e030" if on else "#3f9a26"}" stroke-width="2"/>'
            return r+(f'<path transform="translate({x} {y})" d="{I2[k]}" fill="{c}" stroke="{c}" stroke-width="2"/>' if k<6 else T(x+w/2,y+31,l,21,c,'m',sx=.9))
        s+=two(k,b(0),b(1)); h+=hit(x,y,w,46,l.capitalize(),None,k); x+=w+8
    s+='<g transform="translate(0 6)">'+btnB(i,x=215,y=714,cab='M176 706C100 690 40 700 -40 790',tx=178,ty=732).replace('scale','scale')+btnA(i,'SELECCIONAR',x=786,y=714,cab='M826 706C900 690 1010 700 1090 790',tx=826,ty=736)+'</g>'
    h+=hit(110,686,140,66,'Atrás','Videos')
    return page('Trailer','Reproductor de tráileres',s,h,selscript(8,2))
OUT['Trailer']=trailer

# ============ PERSONALIZAR (pantalla de red) ============
WN=Warp(303,-.000265,170)
def personalizar():
    i='pe'; PAGE[0]='look'; s=bg(i,yaw=-.1,ph=22,cell=.058,cx=470)+defs(i)
    s+=path('M-160 150C-60 160 10 160 34 166C40 150 60 146 90 150L130 190V310L60 312C40 310 36 300 34 292C0 300 -60 306 -160 320Z',f'url(#{i}tube)','#3fae30',1.4)+path('M36 166C30 200 30 260 36 292M48 156C42 200 44 270 52 308M78 150V312','none','#8fe63a',2,.6)
    # orbe
    s+=el(790,240,166,150,f'url(#{i}glass2)','#2fae30',1.2,.9)+path('M690 140C690 100 716 74 760 70L826 78L842 124L800 158L700 176Z',f'url(#{i}leaf)','#4fd03a',1.4,.7)+path('M640 200L560 170M620 230C590 280 600 340 640 370L600 366L590 230Z',f'url(#{i}leaf)','#4fbe36',1.2,.6)+path('M700 372C760 392 850 380 900 330C880 372 820 396 760 396Z','#4fbe36',op=.4)
    C=[('#2fae1c','#0a5a12','Verde original'),('#d8581c','#8a3a08','Ámbar'),('#1c8ad8','#083a6a','Azul cristal'),('#b81c8a','#5a0a4a','Magenta')]
    s+=f'<defs><radialGradient id="{i}or" cx=".42" cy=".56" r=".6"><stop offset="0" stop-color="#d8701c"/><stop offset=".45" stop-color="#b8620c" stop-opacity=".9"/><stop offset=".8" stop-color="#8a7a10" stop-opacity=".75"/><stop offset="1" stop-color="#7a9a1c" stop-opacity=".7"/></radialGradient></defs>'
    s+=el(773,258,111,101,f'url(#{i}or)','#b6b83a',2,.95)+el(758,270,52,48,'#d8641c',op=.7)+path('M668 230C720 270 820 300 880 240M700 180C740 260 790 320 850 330M690 320C740 280 820 220 860 190M770 158C750 220 760 300 780 358M664 268L960 252','none','#a6b83a',1.4,.5)
    s+=path('M738 204L748 209M790 262L805 239M838 208L850 217M810 311L825 298','none','#4fe0d8',3,.95,'stroke-linecap="round"')
    # marco (panel grande a la izquierda)
    s+=poly([(106,132),(178,58),(418,78),(440,106),(588,120),(628,162),(644,200),(600,204),(576,186),(176,162),(160,174)],f'url(#{i}plate)','#2f7a1c',1.4,.96)
    s+=poly([(104,134),(160,176),(160,526),(172,540),(150,560),(126,540),(126,336),(92,302),(92,150)],f'url(#{i}plateR)','#3f8a1c',1.4)
    s+=poly([(162,176),(176,164),(576,188),(598,210),(598,400),(586,516),(172,540),(162,526)],'#000400')
    s+=poly([(150,560),(174,541),(588,516),(588,586),(330,604),(290,576),(176,582)],f'url(#{i}plate)','#2f7a1c',1.4,.96)
    s+=stripe([(104,134),(160,174),(176,161),(574,186),(588,202),(648,204)],3.4,i)+stripe([(160,176),(160,526),(172,539),(150,560)],3.4,i)+stripe([(172,541),(588,516)],2.6,i)
    s+=el(126,198,8,8,'#000','#6fae2a',1.6)+el(126,228,8,8,'#000','#6fae2a',1.6)+path('M121 203A7 7 0 0 0 132 200M121 233A7 7 0 0 0 132 230','none','#b6ee4a',2)
    s+=WN.title(172,146,'PERSONALIZAR',21,'#86d02a',sx=1.12)
    R=[('COLOR','Verde original','Cambia el tono de todo el panel: orbe, marcos, malla y texto.'),('EMBLEMA','Equis original','Elige qué va grabado en el orbe del menú principal.'),('FONDO','Malla animada','La malla se mueve despacio. Con movimiento reducido queda quieta.'),('SONIDOS','Panel original','Zumbido del orbe, avisos del menú y clics de los botones.')]
    Y=[172,264,358,448]; h=''
    LN=[['Cambia el tono de','todo el panel: orbe,','marcos, malla y texto.'],['Elige qué va grabado','en el orbe del menú','principal.'],['La malla se mueve','despacio. Con movimiento','reducido queda quieta.'],['Zumbido del orbe,','avisos del menú y clics','de los botones.']]
    for k,(l,v,_) in enumerate(R):
        y=Y[k]
        def rw(on):
            top=WN.pts([(186,y+14),(200,y),(570,y),(596,y+44),(572,y+72),(552,y+54),(222,y+54)])
            low=WN.pts([(186,y+18),(174,y+30),(174,y+82),(552,y+82),(570,y+76),(556,y+62),(218,y+62)])
            g=poly(low,'#010a02','#3f7a1c',1.6)
            if on: g+=poly(top,'#d4dc2a',op=.3,extra=f'filter="url(#{i}b3)"')+poly(top,f'url(#{i}yel2)','#e0e63a',1.6)
            else: g+=poly(top,f'url(#{i}inner)','#6fae1c',2)
            c='#1c3a06' if on else '#94cc3e'
            return g+WN.T(226,y+39,l,27,c,sx=.95)+WN.T(552,y+38,v,20,c if on else '#7fb832','r',sx=.92)
        s+=two(k,rw(0),rw(1)); a=WN.p(180,y); h+=hit(174,a[1]-2,424,80,l.capitalize()+': '+v,None,k)
    s+=poly([(333,554),(553,541),(553,573),(333,587)],'#02280a','#4f9a1c',1.8)+T(443,573,'GUARDAR',26,'#94cc3e','m',slope=-.055,sx=.95)
    # ficha
    s+=poly([(590,512),(618,486),(618,424),(634,410),(640,560),(652,584),(634,626),(590,590)],f'url(#{i}plate)','#3f8a1c',1.4)+stripe([(630,412),(618,426),(618,488),(592,512),(592,590),(634,626),(650,590)],2.8,i)
    s+=poly([(636,404),(654,384),(918,384),(934,400),(934,460),(942,476),(942,540),(926,568),(652,583),(636,566)],f'url(#{i}plateR)','#5fae1c',2)+poly([(652,590),(930,570),(914,602),(636,627)],f'url(#{i}plate)','#6fae1c',2)
    for k,(l,v,_) in enumerate(R): s+=f'<g style="opacity: {{{{s{k}}}}}">'+''.join(T(658,431+q*29,t,25,'#94cc3e',slope=-.008,sx=.92) for q,t in enumerate(LN[k]))+T(666,616,v,24,'#94cc3e',slope=-.07,sx=.95)+'</g>'
    s+=jack(612,533,.7)+jack(612,550,.7)
    # muestras de color
    s+=btnB(i,x=236,y=652,cab='M200 640C120 616 20 660 -50 780',tx=203,ty=672)+btnA(i,x=787,y=650,cab='M824 638C900 616 1000 640 1090 760',tx=816,ty=673)
    h+=hit(330,540,226,48,'Guardar','Ajustes')+hit(148,615,125,75,'Atrás','Ajustes')
    h+='<sc-if value="{{enColor}}" hint-placeholder-val="{{ true }}">'
    for q,(a,b,n) in enumerate(C): h+=f'<button type="button" class="hit" aria-label="{n}" onClick="{{{{c{q}}}}}" style="left: {px(662+q*52)}px; top: {py(520)}px; width: 44px; height: 44px; border-radius: 50%; background: {a}; border: 4px solid {{{{b{q}}}}}"></button>'
    h+='</sc-if>'
    sc=selscript(4,0,vals='''const t = this.state.tono || 0;
v.cn = ['Verde original', 'Ámbar', 'Azul cristal', 'Magenta'][t];
v.fil = ['none', 'hue-rotate(-88deg) saturate(1.2)', 'hue-rotate(88deg)', 'hue-rotate(190deg)'][t];
v.enColor = s === 0;
for (let i = 0; i < 4; i++) { v['c' + i] = () => this.setState({ tono: i }); v['b' + i] = i === t ? '#f4f7d0' : '#0b2a0c'; }''')
    return page('Personalizar','Personalizar',s,h,sc)
OUT['Personalizar']=personalizar
