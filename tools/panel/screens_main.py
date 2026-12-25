from shapes import *
W1=[]
# ============ MENÚ PRINCIPAL ============
def orb_main(i):
    o=f'''<defs>
<radialGradient id="{i}core" cx=".60" cy=".66" r=".72"><stop offset="0" stop-color="#f3f060"/><stop offset=".2" stop-color="#dfda1c"/><stop offset=".46" stop-color="#c0bf04"/><stop offset=".64" stop-color="#93a406"/><stop offset=".8" stop-color="#3f8a14"/><stop offset=".92" stop-color="#157020"/><stop offset="1" stop-color="#0a4f16"/></radialGradient>
<linearGradient id="{i}cap" x1="0" y1="1" x2=".9" y2="0"><stop offset="0" stop-color="#3fae1c" stop-opacity=".45"/><stop offset=".6" stop-color="#8ed62a" stop-opacity=".62"/><stop offset="1" stop-color="#d3f04a" stop-opacity=".8"/></linearGradient>
<linearGradient id="{i}cap2" x1="0" y1="0" x2="1" y2=".7"><stop offset="0" stop-color="#c8ee4c" stop-opacity=".75"/><stop offset=".5" stop-color="#56b422" stop-opacity=".5"/><stop offset="1" stop-color="#a9e23a" stop-opacity=".7"/></linearGradient>
<linearGradient id="{i}fin" x1="0" y1="0" x2=".6" y2="1"><stop offset="0" stop-color="#1c9a26" stop-opacity=".62"/><stop offset="1" stop-color="#0a5a14" stop-opacity=".22"/></linearGradient></defs>'''
    # anillos lejanos y aletas: giran al moverse entre las opciones
    o+=M('main-rings')+'<g>'+path('M158 262A178 200 0 0 1 398 112L388 136A158 176 0 0 0 186 270Z','#127a1c',op=.26)
    o+=path('M122 310A214 226 0 0 1 300 84','none','#0f7a1a',10,.13)+path('M128 350A206 220 0 0 0 330 528','none','#0f7a1a',12,.13)
    o+=path('M190 470A170 170 0 0 0 420 498L408 520A190 190 0 0 1 172 480Z','#127a1c',op=.24)
    o+=path('M352 122C420 122 494 180 507 300C512 400 460 520 360 556','none','#2fa22a',1.6,.6)
    o+=path('M366 134C430 146 474 206 484 300C488 392 440 482 372 520','none','#1a7a1e',7,.22)+'</g>'
    o+=M('main-fins')
    o+=path('M310 41C316 34 326 38 334 50C352 84 384 128 404 200L352 190C340 130 326 92 310 41Z',f'url(#{i}fin)','#2fae34',1,.85)+path('M334 82C344 76 356 104 356 122C348 128 336 104 334 82Z','#011a04','#2fae34',1,.5)
    o+=path('M314 590C324 596 336 586 348 574C380 540 400 500 414 440L366 452C356 510 330 556 314 590Z',f'url(#{i}fin)','#2fae34',1,.85)+path('M344 548C352 536 362 512 360 498C350 506 340 530 344 548Z','#011a04','#2fae34',1,.5)
    o+=path('M72 297C78 290 96 291 118 294L206 300V318L120 312C98 310 76 306 72 297Z',f'url(#{i}fin)','#2fae34',1,.8)+path('M86 295L200 303M92 304L200 311','none','#3fbe3a',1,.5)+M('main-core')
    o+=path('M448 330L520 336L506 350L446 352Z','#127a1c','#2fae34',1,.4)
    # esfera
    o+=el(322,313,136,139,f'url(#{i}core)')
    o+=path('M190 296C196 226 250 176 322 174C300 200 292 212 282 226C250 236 214 262 190 296Z','#0b6a1c',op=.55,extra=f'filter="url(#{i}b3)"')
    o+=path('M186 262C200 258 220 266 236 280C216 276 200 278 187 284Z','#cfe6c0',op=.38)+path('M308 178C314 176 320 176 326 178C322 200 324 214 316 232C308 214 308 196 308 178Z','#0a5a16',op=.6,extra=f'filter="url(#{i}b3)"')
    o+=path('M340 178C356 190 366 206 374 226C356 214 346 200 340 178Z','#d8e8c0',op=.22)
    o+=el(247,227,37,30,'#138a24','#46c23a',1.4,.92,'transform="rotate(-14 247 227)"')+path('M216 222C222 206 244 198 264 202C246 206 230 212 216 222Z','#8fe07a',op=.45)+el(272,239,5.5,7,'#f6fbe8',op=.95,extra='transform="rotate(-20 272 239)"')+el(256,212,3,2,'#e8f8d0',op=.8)
    o+=el(324,311,142,146,'none','#8fd83a',2.2,.7)+path('M186 340A142 146 0 0 0 300 456','none','#c8f05a',3,.55)
    return o
def emblem_x(i):
    # equis hundida: cuatro brazos con cara clara y cara oscura
    o='<g>'
    arms=[('M247 246L300 276L318 288L296 308C288 286 270 266 247 246Z','M247 246C274 256 298 268 318 288L313 292C292 276 270 262 247 246Z'),
          ('M379 250C352 262 334 272 318 288L340 306C348 284 362 266 379 250Z','M379 250C352 258 332 270 318 285L321 291C338 276 356 262 379 250Z'),
          ('M233 387C262 362 284 338 296 308L317 322C296 344 268 366 233 387Z','M233 387C262 360 282 336 296 308L301 311C288 340 266 364 233 387Z'),
          ('M392 377C364 356 350 334 340 306L317 322C338 344 362 362 392 377Z','M392 377C362 358 348 334 340 306L336 309C344 336 358 358 392 377Z')]
    sh=['#6d7a0c','#8a930e','#7d880e','#8d940c']
    for (a,b),c in zip(arms,sh): o+=path(a,c,op=.95)
    o+=path('M296 308L318 288L340 306L317 322Z','#a5a81a')+path('M296 308L318 288L317 322Z','#7e8a10',op=.8)
    for (a,b),c in zip(arms,['#dfe6cf','#e8ecc8','#eef2da','#d9deb0']): o+=path(b,c,op=.9)
    return o+'</g>'
def emblem_p(i):
    # el icono de PRISM (el cubo dentro del hexágono, prism-emblem.png) en verdes: las mismas líneas, en un cuadro de 1024
    hexa='M512 73L893 293V733L512 953L131 733V293Z'; cube='M512 277L716 395V630L512 740L308 630V395Z'
    inner=cube+'M308 395L512 511L716 395M512 511V740M308 395L146 302M716 395L878 302M512 740V925'
    o=f'<defs><linearGradient id="{i}pr" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#e4ffb0"/><stop offset=".45" stop-color="#8fe03a"/><stop offset="1" stop-color="#1f8f22"/></linearGradient></defs>'
    o+='<g transform="translate(316 312) scale(.205) translate(-512 -512)">'
    o+=path(hexa,'#0a4a12',op=.5)+path('M512 73L893 293L716 395L512 277L308 395L131 293Z','#6fd02a',op=.28)+path('M512 511L716 395V630L512 740Z','#021f06',op=.45)+path('M308 395L512 511V740L308 630Z','#0a5a14',op=.4)+path('M512 277L716 395L512 511L308 395Z','#b6f04a',op=.45)
    o+=path(hexa,'none','#063a0c',92,.75,'stroke-linejoin="round"')+path(inner,'none','#063a0c',50,.65,'stroke-linejoin="round"')
    return o+path(inner,'none',f'#a6ee4a',27,1,'stroke-linejoin="round"')+path(hexa,'none',f'url(#{i}pr)',60,1,'stroke-linejoin="round"')+path('M150 290L512 81L700 189','none','#f8ffe0',9,.7,'stroke-linejoin="round" stroke-linecap="round"')+'</g>'
def orb_shell(i):
    o=path('M174 268C182 206 232 150 302 145C330 144 350 160 358 186C338 176 318 170 300 171C252 178 214 214 200 274C192 268 184 267 174 268Z',f'url(#{i}cap)','#8fd02f',1,.82)
    o+=path('M174 268C200 214 246 176 300 158','none','#d8f46a',1.2,.45)
    o+=path('M368 197C392 188 420 190 440 206C460 222 468 248 465 282C452 272 446 270 436 276C432 250 410 226 368 197Z',f'url(#{i}cap2)','#b4ec42',1.5)
    o+=path('M372 200C404 212 432 238 442 274M396 212C408 226 398 246 422 262M465 282C440 262 428 236 436 206','none','#d8f46a',1.4,.7)+path('M398 228L432 240L426 266L448 256','none','#7fe03a',1.6,.6)
    o+=path('M462 280C470 330 464 372 446 404C442 390 444 384 440 372C452 340 452 306 446 276Z',f'url(#{i}cap2)','#b4ec42',1.2,.75)
    o+=path('M376 432C400 436 430 420 444 384C456 386 468 394 468 408C464 432 436 446 402 446C390 444 382 440 376 432Z',f'url(#{i}cap2)','#b4ec42',1.5)+path('M398 440C420 430 440 410 452 388M420 443C428 424 424 414 440 402','none','#d8f46a',1.4,.7)
    o+=path('M212 387C220 396 236 398 246 408C286 440 340 452 392 436C384 454 344 470 306 470C262 466 222 436 212 387Z',f'url(#{i}cap)','#b4ec42',1.6)
    o+=path('M198 418C214 424 224 428 236 436C284 462 332 468 384 456C356 478 326 484 298 481C250 478 206 452 198 418Z',f'url(#{i}cap2)','#d3f04a',1.4)+path('M206 430C250 470 320 482 378 458','none','#eafc8a',1.5,.6)
    return o
def bar(i,x,y,w,s,label,on,mirrorless=True):
    Y=lambda dx,dy: y+dy+s*dx
    p=[(0,2),(5,-4),(44,-4),(48,2),(58,2),(64,-7),(98,-7),(105,0),(w-11,0),(w,10),(w,34),(w-3,37),(46,37),(39,43),(6,43),(0,37)]
    d=[(x+a,Y(a,b)) for a,b in p]
    if on:
        g=poly(d,'#d4dc2a',op=.35,extra=f'filter="url(#{i}b3)"')+poly(d,f'url(#{i}yel)')+poly(d,f'url(#{i}yelx)','#dfe63a',1.3)
        return g+title(x+13,Y(13,30),label,18.5,'#1c4a06',slope=s,sx=1.14)
    g=poly(d,f'url(#{i}bar)','#2f9a2c',1.3)
    e=[(x+w-11,Y(w-11,0)),(x+w,Y(w,10)),(x+w,Y(w,34))]
    g+=poly(e,'none','#6fd03a',1.6,.8,False)
    return g+title(x+13,Y(13,30),label,18.5,'#8fd63c',slope=s,sx=1.14)
def pod(i,cx,cy,on,k):
    o=el(cx,cy,36,44,'#2fae30',op=.10 if not on else .22)+el(cx,cy,31,39,f'url(#{i}pod{"S" if on else ""})','#a6ee4a',1.6)
    off=[(0,20),(-3,12),(-3,6),(0,-2)][k]
    if k==3: o+=el(cx+off[0],cy+off[1],10,11,'none','#d3ee9a',2.4)
    else: o+=el(cx+off[0],cy+off[1],9,9,'none','#8fd63c' if not on else '#c9d8a0',1.8,.8)
    o+=path(f'M{cx-6} {cy+off[1]}L{cx-20} {cy-24}M{cx+6} {cy+off[1]}L{cx+22} {cy-18}M{cx} {cy+off[1]+10}L{cx-8} {cy+36}','none','#7fd63a',1,.35)
    arcs=['M-12 -37A31 39 0 0 1 24 -25L18 -20A24 31 0 0 0 -10 -30Z','M10 -38A31 39 0 0 1 30 6L24 6A24 31 0 0 0 8 -31Z','M-31 -4A31 39 0 0 1 -4 -39L-3 -32A24 31 0 0 0 -25 -4Z','M-14 35A31 39 0 0 0 4 39L4 28A20 28 0 0 1 -9 26Z']
    return o+f'<path transform="translate({cx} {cy})" d="{arcs[k]}" fill="#a9ec3e" opacity=".8"/>'+path(f'M{cx-24} {cy+20}A30 38 0 0 0 {cx+22} {cy+24}','none','#d3f46a',2.4,.65)
def rpod(i,cx,cy,on,k):
    """la vaina, redonda: en 4:3 medía 31 x 39"""
    return f'<g transform="translate({cx*(1-38/31):.3f} 0) scale({38/31:.5f} 1)">{pod(i,cx,cy,on,k)}</g>'
def squig(cx,cy,bx,by):
    d=f'M{cx+20} {cy-30}l6 6l-4 -14l14 2l-3 18l8 14l4 10L{bx+4} {by+8}'
    return path(d,'none','#6fb83a',1.7,.85)+path(f'M{bx-5} {by-2}l8 -6l5 8l-2 14l-10 -5Z','#07420d','#4f9a26',1.2)+path(f'M{bx+2} {by-6}H{bx+66}l5 -5','none','#3f9a2c',2.2,.65)
def main():
    i='mn'; PAGE[0]='main'; I=[(559,170,390,-.012,'JUEGOS',500,181),(588,267,392,.002,'MÚSICA',530,271),(588,364,392,.006,'VÍDEOS',530,362),(561,456,390,.012,'AJUSTES',500,447)]
    s=bg(i)+defs(i)
    s+=path('M494 140C500 128 512 128 512 142M512 222L530 232M534 308L540 322M520 398L506 410','none','#2fae30',9,.4)+path('M556 262L590 300L560 330','none','#2fae30',14,.14)
    s+=orb_main(i)+M('main-emblemX')+emblem_x(i)+M('main-emblemPrism')+emblem_p(i)+M('main-links')+''.join(squig(cx,cy,x,y) for x,y,w,sl,l,cx,cy in I)+M('main-shell')+orb_shell(i)
    h=''
    for k,(x,y,w,sl,l,cx,cy) in enumerate(I):
        s+=two(k,rpod(i,cx,cy,False,k)+bar(i,x,y,w,sl,l,False),rpod(i,cx,cy,True,k)+bar(i,x,y,w,sl,l,True))
    # todo el conjunto, un 15 % mayor y hacia la izquierda: ocupa el ancho de 16:9 (PanelMain.Draw usa la misma medida)
    s=wrap('matrix(1.15 0 0 1.15 -80.3 -24.95)',s)
    s+=btnA(i,x=880,y=650,cab='M922 631C987 602 1080 634 1140 780',tx=924,ty=663,rot=-12)
    for k,(x,y,w,sl,l,cx,cy) in enumerate(I):
        h+=hit(cx-34,y-12,x+w-cx+34,62,l.capitalize(),['Juegos','Musica','Videos','Ajustes'][k],k)
    return page('Main','Menú principal',s,h,selscript(4,0,vals="const p = (this.props.emblema ?? 'Equis original') === 'Prisma'; v.ex = p ? 0 : 1; v.ep = p ? 1 : 0;"),
        {"emblema":{"editor":"enum","options":["Equis original","Prisma"],"default":"Equis original","section":"Orbe"}})

# ============ PANEL DE AJUSTES (marco reutilizable) ============
W=Warp(385,.00024,416)
def orb_obj(i):
    o=el(287,330,186,204,f'url(#{i}glass2)','#2f9a2c',1.2,.9)
    o+=path('M140 230C190 190 260 190 340 230C260 220 200 240 160 268Z','#1f8a28',op=.28)+path('M160 432C220 420 300 440 336 470C280 512 200 500 160 432Z','#1f8a28',op=.3)
    o+=path('M104 330A186 204 0 0 1 180 160','none','#3fae30',2,.5)+path('M120 420A186 204 0 0 0 330 530','none','#5fc83a',2,.55)
    return o
def frame(i,ttl,arm=True):
    o=''
    if arm:
        o+=path('M884 160C930 130 1000 124 1180 116L1700 100V470L1180 452C1060 430 950 424 886 412Z',f'url(#{i}tube)',op=.8)
        o+=path('M948 178C962 140 984 132 1000 130M940 300C948 340 930 390 890 408M944 160C964 210 956 330 946 402M1000 180L1180 150M960 400L1180 418','none','#5fd03a',2,.6)+path('M968 172C954 230 958 330 974 396','none','#a6ee4a',2.4,.5)
    o+=cable('M340 150C300 90 200 76 218 62C260 36 380 10 470 14C560 20 620 40 668 90',2.6,.75)+cable('M366 108C330 60 344 10 392 -10M584 0C596 30 598 50 604 66',3.6,.8)
    # cara superior
    o+=poly([(328,152),(372,86),(388,80),(686,56),(702,72),(868,62),(918,114),(866,174),(828,139),(410,163),(388,192),(352,190)],f'url(#{i}plate)',op=.97)
    o+=poly([(328,152),(372,86),(388,80),(686,56),(702,72),(868,62),(918,114)],'none','#2f7a1c',1.3,.7,False)
    # interior
    o+=poly([(392,192),(412,165),(828,141),(858,176),(858,256),(836,284),(836,524),(470,520),(404,520),(404,192)],f'url(#{i}inner)')
    o+=path('M334 180L386 178C366 230 384 300 410 372L410 186Z',f'url(#{i}leaf)',op=.7)+path('M362 522C396 494 398 460 392 436L416 430V524L400 530Z',f'url(#{i}leaf)',op=.8)
    # marco derecho
    o+=poly([(862,184),(926,128),(946,136),(962,154),(944,262),(890,330),(884,500),(846,523),(834,518),(834,286),(858,258)],f'url(#{i}plateR)','#1c6a16',1)
    o+=stripe([(842,520),(842,288),(866,260),(866,186),(926,132)],9,i)
    o+=stripe([(390,192),(411,164),(828,139),(864,174),(916,117)],3.4,i)
    # base
    o+=poly([(470,524),(832,537),(832,548),(806,570),(650,572),(600,604),(500,604),(470,560)],f'url(#{i}plate)',op=.9)+path('M470 523L832 540','none','#0b4210',11)+path('M470 521L832 537','none','#5d9a16',7)+path('M472 519L832 534.5','none','#9ccc2a',2)
    o+=jack(908,208)+jack(908,236)+cable('M533 590C524 660 440 700 398 648C388 630 386 610 384 590M548 578C560 660 480 720 430 710C390 700 378 640 380 600',4,.85)+jack(534,557,.9)+jack(534,581,.9)
    o+=W.title(416,137,ttl,32,'#86c832',sx=1.0)
    return o
def datebox(i,t):
    p=[(172,571),(192,537),(382,545),(402,522),(472,521),(494,546),(494,590),(472,616),(206,600)]
    return poly(p,f'url(#{i}plate)','#5c9a1c',1.6)+path('M486 546V590L468 610','none','#8cc41e',2.4,.8)+T(196,580,t,29,'#94cc3e',slope=.035,sx=.93)
ROWY=[188,246,303,361,418,472]
def row(i,y,label,on,arrow=None,val=None,h=47):
    x0,x1=416,831
    if on:
        p=W.pts([(x0,y),(x1-20,y),(x1,y+20),(x1,y+h),(x0+12,y+h),(x0,y+h-12)])
        o=poly(p,'#d4dc2a',op=.3,extra=f'filter="url(#{i}b3)"')+poly(p,f'url(#{i}yel2)')+poly(p,f'url(#{i}yelx)','#d8e030',1.2)
        c='#1c3a06'
    else:
        p=W.pts([(x0+4,y),(x1-26,y),(x1-2,y+22),(x1-2,y+h),(x0+16,y+h),(x0+2,y+h-16)])
        o=poly(p,f'url(#{i}row)')+poly(W.pts([(x1-24,y),(x1-3,y+22),(x1-3,y+h),(x0+16,y+h),(x0+2,y+h-16)]),'none','#5c9a1c',1.8,1,False)
        c='#8fc83a'
    o+=W.T(x0+21,y+33,label,31,c,sx=.94)
    if val: o+=W.T(x1-(26 if not arrow else 60),y+33,val,24,c if on else '#6fa82c','r',sx=.94)
    if False:
        a,b=W.p(x1-37,y+25); s=1 if arrow=='d' else -1
        o+=f'<path transform="translate({f(a)} {f(b)}) scale(1 {s})" d="M-13 -13H-5L0 -1L5 -13H13L3 13H-3Z" fill="{"#1c3a06" if on else "#a9e03a"}"/>'
    return o
# --- objetos del orbe
def o_clock(i):
    return el(305,340,113,128,f'url(#{i}greyD)')+el(290,338,125,130,f'url(#{i}grey)')+el(284,334,102,112,'#5f7d5c','#b6ee2a',2)+el(280,334,96,110,f'url(#{i}glass)',op=.9)+path('M182 334A102 112 0 0 1 300 224','none','#b6f02a',7,.75)+path('M300 446A102 112 0 0 0 380 370','none','#dfe8df',5,.6)+''.join(f'<path transform="translate(265 334) rotate({a})" d="M-3 -80H3V-69H-3Z" fill="#d6ded6"/>' for a in range(0,360,45))+path('M259 334L265 292H272L272 334ZM262 330L314 354L311 361L260 342Z','#eef2ee')+el(264,334,13,14,'#e6eae6')+el(261,330,6,6,'#fff')+path('M284 466H330V478C322 490 294 490 284 478Z',f'url(#{i}grey)')
def o_globe(i):
    return el(287,336,118,124,f'url(#{i}grey)')+el(287,336,118,124,'none','#b6ee2a',3,.8)+''.join(path(d,'none','#3f5a3c',3.4,.75) for d in ['M287 212V460','M169 336H405','M287 212C220 250 220 422 287 460','M287 212C354 250 354 422 287 460','M186 276C240 296 334 296 388 276','M186 396C240 376 334 376 388 396'])
def o_speaker(i):
    return poly([(210,214),(340,230),(340,452),(210,470)],f'url(#{i}grey)')+poly([(340,230),(384,250),(384,434),(340,452)],f'url(#{i}greyD)')+el(274,398,48,52,'#23331f','#dfe8df',4)+el(274,398,26,29,'#7d8a78')+el(270,392,10,11,'#e6eae6')+el(272,272,30,30,'#23331f','#dfe8df',4)+el(272,272,11,11,'#aab6a6')+path('M156 300C140 330 140 362 156 392M130 280C104 322 104 372 130 412','none','#b6ee2a',5,.7)
def o_tv(i):
    return poly([(196,250),(334,238),(394,262),(394,424),(334,450),(196,432)],f'url(#{i}greyD)')+poly([(196,250),(334,238),(334,450),(196,432)],f'url(#{i}grey)')+path('M212 272C250 262 290 258 320 260C324 310 324 366 320 412C286 414 246 410 212 404C206 360 206 314 212 272Z','#2f8a22','#dff0cf',3)+path('M218 278C250 268 288 264 314 266C300 310 260 330 214 334C212 314 214 296 218 278Z','#bfe88a',op=.5)+path('M270 240L236 180M284 239L326 186','none','#dfe8df',4)
def o_pad(i):
    return path('M190 300C204 266 248 262 290 272C332 262 378 266 390 300C408 350 408 410 382 424C358 430 344 392 322 380H258C238 392 224 430 198 424C172 410 172 350 190 300Z',f'url(#{i}grey)','#5d6a5d',2)+el(290,318,25,25,'#2f8a22','#e6f0d6',3)+path('M276 304L304 332M304 304L276 332','none','#d3f04a',4)+el(232,312,21,21,'#4d5a4d','#e6eae6',3)+el(330,362,17,17,'#4d5a4d','#e6eae6',3)+path('M244 352H266M255 341V363','none','#3f4c3f',8)+''.join(el(a,b,7.5,7.5,c) for a,b,c in[(350,292,'#d8c81e'),(364,308,'#b8301e'),(350,324,'#2f9a22'),(336,308,'#2a5aa8')])
def o_drop(i):
    return path('M290 214C330 270 372 318 372 372A83 83 0 0 1 208 372C208 318 250 270 290 214Z',f'url(#{i}grey)','#5d6a5d',2)+path('M290 262C316 300 340 332 340 370A50 50 0 0 1 240 370C240 332 264 300 290 262Z','#8fae08','#e6f04a',2)+path('M256 366C256 346 266 328 280 308','none','#f0f8b0',6,.8)
def o_user(i):
    return el(290,280,54,60,f'url(#{i}grey)','#5d6a5d',2)+path('M184 452C184 380 230 352 290 352C350 352 396 380 396 452C360 474 220 474 184 452Z',f'url(#{i}grey)','#5d6a5d',2)+path('M250 262A42 48 0 0 1 292 232','none','#b6ee2a',6,.8)+path('M202 440C206 398 240 372 284 368','none','#b6ee2a',5,.7)
def o_gear(i):
    return true(290,''.join(f'<path transform="translate(290 336) rotate({a})" d="M-20 -128H20L28 -88H-28Z" fill="url(#{i}grey)"/>' for a in range(0,360,45)))+el(290,336,98,98,f'url(#{i}grey)','#5d6a5d',2)+el(290,336,44,44,'#23331f','#b6ee2a',5)+path('M206 316A88 88 0 0 1 280 250','none','#dfe8df',6,.6)
SET=[('Reloj','24/12/2026 12:19',o_clock),('Idioma','Español',o_globe),('Audio','Estéreo',o_speaker),('Vídeo','Ventana completa',o_tv),('Controles','Mando · Xbox',o_pad),('Personalizar','Verde original',o_drop)]
MORE=[('Perfil','',o_user),('Todos los ajustes','',o_gear)]
def ajustes():
    i='aj'; PAGE[0]='row'; stretch(1.1); s=bg(i,yaw=.12,pitch=-.05,cell=.06,ph=14)+defs(i)+orb_obj(i)
    for k,(l,v,o) in enumerate(SET+MORE): s+=M(f'settings-object{k}')+o(i)
    s+=M('settings-frame')+el(287,330,186,204,'#2fae30',op=.07)
    s+=frame(i,'AJUSTES'); h=''
    for k,(l,v,o) in enumerate(SET):
        a='d' if k==5 else None
        s+=two(k,row(i,ROWY[k],l,False,a),row(i,ROWY[k],l,True,a))
        h+=hit(410,ROWY[k]-3 if k else 178,425,52,l,'Personalizar' if k==5 else None,k)
    s+=datebox(i,'{{val}}').replace('font-size="29"','font-size="27"')
    s+=btnB(i)+btnA(i)
    h+=hit(180,625,120,75,'Atrás','Main')
    import json
    return page('Ajustes','Ajustes',s,h,selscript(6,0,vals='v.val = '+json.dumps([x[1] for x in SET],ensure_ascii=False)+'[s];'))
