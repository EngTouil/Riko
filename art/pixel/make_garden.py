"""The Focus page: plants that grow while you work, and Riko's desk -> assets/garden.  Run: python make_garden.py (needs Pillow)
plants.png: one row per kind and size (kind * 3 + size), five columns: sprout, small, bigger, bud, full. A cell is 20 x 30, the stem stands at the bottom middle."""
from pathlib import Path
from PIL import Image, ImageDraw
import math
OUT=Path(__file__).resolve().parents[2]/'assets'/'garden'; OUT.mkdir(parents=True,exist_ok=True)
CW,CH=20,30
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
G={'d':h('538C46'),'g':h('6BAF5A'),'l':h('96CD7D')}
KINDS=['fern','daisy','tulip','cactus','lavender','sunflower','strawberry','clover','rose','mint','blossom','lemon','star','moon']   # same order as PlantKind
TALL=(10,16,23)
class Cell:
    def __init__(s): s.im=Image.new('RGBA',(CW,CH))
    def px(s,x,y,c):
        x,y=int(round(x)),CH-1-int(round(y))
        if 0<=x<CW and 0<=y<CH: s.im.putpixel((x,y),G.get(c,c) if isinstance(c,str) else c)
    def art(s,x,y,rows,pal):          # x,y = middle, bottom row
        w=max(map(len,rows))
        for j,r in enumerate(reversed(rows)):
            for i,ch in enumerate(r):
                if ch in pal: s.px(x-w//2+i,y+j,pal[ch])
def sprout(c):
    c.art(10,0,['ll.ll','.lgg.','..g..','..d..'],{'l':G['l'],'g':G['g'],'d':G['d']})
def stems(c,size,g,full,head,bud,leaf=1,tall=None):
    """Upright stems with a head on top; bigger plants have more of them."""
    H=(tall or TALL)[size]; top=max(3,H*g)
    spots=[[(9,1,0)],[(8,1,-1),(12,.72,2)],[(9,1,0),(5,.7,-2),(14,.8,3)]][size]
    for k,(x,f,lean) in reversed(list(enumerate(spots))):
        hh=max(2,top*f-(3 if full else 1)); n=int(hh)
        for i in range(n+1):
            xx=(9 if size!=1 else 10)+(x-(9 if size!=1 else 10))*min(1,(i/max(1,n))*1.6)
            c.px(xx,i,'d' if i%4==0 else 'g')
            if leaf and i in (3,8,13) and i<n-1:
                s=1 if (i+k)%2 else -1; c.px(xx+s,i+1,'l'); c.px(xx+2*s,i+2,'l'); c.px(xx+s,i,'g')
        if full: head(c,x,n+1)
        elif g>.7: bud(c,x,n+1)
def flower(rows,pal,bud):
    p={k:h(v) for k,v in pal.items()}
    return (lambda c,x,y:c.art(x,y,rows,p)),(lambda c,x,y:[c.px(x,y,h(bud)),c.px(x,y+1,h(bud)),c.px(x-1,y,'g'),c.px(x+1,y,'g')])
def blob(c,cx,cy,rx,ry,dark='d',mid='g',light='l'):
    for y in range(int(cy-ry),int(cy+ry)+1):
        for x in range(int(cx-rx),int(cx+rx)+1):
            r=((x-cx)/(rx+.3))**2+((y-cy)/(ry+.3))**2
            if r<=1:
                k=(x*7+y*5)%6
                c.px(x,y,light if (x-cx)*-.5+(y-cy)>ry*.35 and k<4 else dark if (y-cy)<-ry*.35 or k==0 else mid)
def bush(c,size,g,full,dots,cols=('d','g','l'),fruit=None):
    top=max(4,TALL[size]*.8*g); rx=min(9,2.4+top*.42); blob(c,9.5,top/2+1,rx,top/2,*cols); c.px(9,0,'d'); c.px(10,0,'d')
    if g>.7:
        for i in range(3+2*size):
            a=i*2.4+.6; r=.35+.5*((i*37)%10)/10
            x,y=9.5+math.cos(a)*rx*r,top/2+1+math.sin(a)*top/2*r
            if full: fruit(c,x,y)
            else: c.px(x,y,h(dots))
def tree(c,size,g,full,cols,fruit,trunk='8A5C3A',dark='6B452B'):
    H=TALL[size]*g; t=max(2,int(H*.42))
    for i in range(t+2):
        x=9+(1 if i>t*.5 else 0)
        c.px(x,i,h(dark)); c.px(x+1,i,h(trunk))
        if size and i==int(t*.7): c.px(x+2,i,h(trunk)); c.px(x+3,i+1,h(trunk)); c.px(x-1,i+1,h(dark))
    r=max(2,H*.30); blob(c,9.5+(1 if size else 0),t+r+.5,min(8.5,r*1.35),r,*cols)
    if size: blob(c,14,t+1.5,2.5,1.5,*cols); 
    if size==2: blob(c,4.5,t+2.5,2.6,1.7,*cols)
    if fruit and full:
        for i in range(2+2*size): a=i*2.2+.4; c.art(10+math.cos(a)*r*.85,t+r+math.sin(a)*r*.55,*fruit)
def draw(kind,size,col):
    c=Cell(); g=(0,.38,.66,.88,1)[col]; full=col==4
    if col==0: sprout(c); return c.im
    H=TALL[size]*g
    if kind=='fern':
        n=5+size*2
        for i in range(n):
            a=math.radians(90+(i-(n-1)/2)*(150/n)); L=H*(1-.25*abs(i-(n-1)/2)/n)
            for k in range(int(L*1.2)):
                t=k/(L*1.2); x=9.5+math.cos(a)*L*.62*t*(1+.25*t); y=math.sin(a)*L*t+L*.18*math.sin(t*3.1)-(L*.28*t*t if abs(i-(n-1)/2)>1 else 0)
                c.px(x,y,'d' if t<.35 else 'g' if t<.75 else 'l')
                if k%2 and t>.3: c.px(x+(1 if math.cos(a)>=0 else -1),y-1,'g')
        if full: c.px(9,H*1.02,'l'); c.px(10,H*1.02,'l')
    elif kind=='daisy': stems(c,size,g,full,*flower(['.www.','wwyww','wyyyw','wwyww','.www.'],{'w':'FFFFFF','y':'F2BE4E'},'F6F1E4'))
    elif kind=='tulip': stems(c,size,g,full,*flower(['p.p.p','ppqpp','pqqpp','ppppr','.prr.'],{'p':'F2899A','q':'FBC0CA','r':'D8657A'},'F2899A'))
    elif kind=='sunflower': stems(c,size,g,full,*flower(['..y.y..','.yyyyy.','yyKkKyy','.ykKky.','yyKkKyy','.yyyyy.','..y.y..'],{'y':'F7C548','K':'7A5236','k':'5A3A24'},'F2BE4E'))
    elif kind=='star': stems(c,size,g,full,*flower(['...b...','...b...','.bbcbb.','..cwc..','.bbcbb.','.b.b.b.'],{'b':'6FA8E8','c':'A9D4FF','w':'FFFFFF'},'6FA8E8'))
    elif kind=='moon': stems(c,size,g,full,*flower(['..www..','.wvvw..','wvv....','wvv...s','wvvv..w','.wvvww.','..www..'],{'w':'8E9BE6','v':'E9ECFF','s':'F2D24E'},'8E9BE6'))
    elif kind=='lavender':
        n=(2,4,5)[size]
        for i in range(n):
            k=i-(n-1)/2; L=H*(1-.09*abs(k)*(1+(i%2)*.5))
            for y in range(int(L)):
                x=9.5+k*(1.2+2.6*y/max(1,TALL[size]))
                if g>.7 and y>L*.5: c.px(x,y,h(('8E7CC3','B3A5E0')[y%2])); (full and y%2) and c.px(x+1,y,h('B3A5E0'))
                else: c.px(x,y,'g' if y%3 else 'd')
    elif kind=='cactus':
        w=(2,3,3)[size]; H=max(4,H-2)
        def col_(x0,y0,y1,w):
            for y in range(int(y0),int(y1)+1):
                for x in range(-w,w):
                    if y>=y1 and (x==-w or x==w-1): continue
                    c.px(x0+x,y,'l' if x==-w+1 else 'd' if x==w-1 or (x+y)%5==0 else 'g')
                    if (x*3+y*2)%7==0: c.px(x0+x,y,h('E8F4DA'))
        col_(10,0,H,w)
        if size and g>.5:
            col_(4,H*.45,H*.75,1); [c.px(x,H*.42,'d') for x in range(3,8)]
            if size==2: col_(16,H*.3,H*.62,1); [c.px(x,H*.28,'d') for x in range(13,17)]
        if full: c.art(10,int(H)+1,['p.p.','pyp.','.p..'],{'p':h('F2899A'),'y':h('F7D564')})
    elif kind=='strawberry': bush(c,size,g,full,'FFFFFF',fruit=lambda c,x,y:c.art(x,y,['.l.','rrr','rRr','.r.'],{'l':G['l'],'r':h('E0505E'),'R':h('FBC0CA')}))
    elif kind=='clover':
        n=(4,7,11)[size]
        for i in range(n):
            a=math.radians(20+140*i/(n-1)); r=H*(.62+.36*((i*5)%3)/2); x,y=9.5+math.cos(a)*min(7.5,r*.75),max(3,math.sin(a)*r)
            for t in range(int(y)): c.px(9.5+(x-9.5)*(t/y)**.7,t,'d')
            lucky=full and i==n//2
            c.art(x,y-1,['gl.lg','ggdgg','.gdg.'] if not lucky else ['yY.Yy','yyYyy','.yYy.'],{**G,'y':h('F7C548'),'Y':h('FFE7A0')})
    elif kind=='rose': bush(c,size,g,full,'D8505E',fruit=lambda c,x,y:c.art(x,y,['.rr.','rRrr','rrRd','.dd.'],{'r':h('D8505E'),'R':h('F08A94'),'d':h('A83A48')}))
    elif kind=='mint':
        for k,(x0,f) in enumerate([(9.5,1),(6,.75),(13,.8),(3.5,.5),(16,.55)][:1+2*size or 1]):
            L=H*f
            for y in range(int(L)):
                x=9.5+(x0-9.5)*min(1,y/max(1,L)*1.5); c.px(x,y,'d')
                if y%3==2:
                    for s in (-1,1): c.px(x+s,y,'l'); c.px(x+2*s,y,'g'); c.px(x+s,y+1,'l')
            c.px(x0,L,'l'); c.px(x0,L+1,'l')
            if full: c.px(x0,L+2,h('E6DDF6')); c.px(x0+1,L+1,h('E6DDF6')); c.px(x0-1,L+1,h('E6DDF6'))
    elif kind=='blossom': tree(c,size,g,full,(h('E58AA4'),h('F6AFC3'),h('FFD9E3')) if col>2 else ('d','g','l'),(['w'],{'w':h('FFFFFF')}))
    elif kind=='lemon': tree(c,size,g,full,('d','g','l'),(['.y.','yYy','.y.'],{'y':h('F2C832'),'Y':h('FFF0A0')}))
    return c.im
def sheet():
    S=Image.new('RGBA',(CW*5,CH*3*len(KINDS)))
    for k,n in enumerate(KINDS):
        for s in range(3):
            for c in range(5): S.paste(draw(n,s,c),(c*CW,(k*3+s)*CH))
    S.save(OUT/'plants.png'); return S
def art(name,rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,ch in enumerate(r):
            if ch in pal: im.putpixel((x,y),h(pal[ch]))
    im.save(OUT/(name+'.png')); return im
def desk():
    """Riko's desk, 196 x 68: a chalkboard for the time, the window (a hole), a shelf for the newest plants."""
    W,H,DY=196,68,60; GX,GY,GW,GH=92,9,40,27; im=Image.new('RGBA',(W,H)); d=ImageDraw.Draw(im)
    d.rectangle((0,0,W,H),fill=h('F7E9D2'))
    for x in range(0,W,12): d.rectangle((x,0,x+5,H),fill=h('F4E2C6'))
    for y in range(6,DY-3,13):
        for i,x in enumerate(range(2,W-3,12)):
            yy=y+(6 if i%2 else 0)
            if yy+1<DY:
                for a,b in ((0,0),(1,1),(2,0)): im.putpixel((x+a,yy+b),h('EBCFAE'))
    # the chalkboard
    d.rectangle((17,5,77,39),fill=h('A8734A')); d.rectangle((18,6,76,38),fill=h('C98F60')); d.rectangle((20,8,74,36),fill=h('3F5B4A')); d.rectangle((20,8,74,8),fill=h('34503F')); d.rectangle((20,8,20,36),fill=h('34503F'))
    d.rectangle((15,39,79,40),fill=h('DDAA7A')); d.line((15,41,79,41),fill=h('A8734A')); d.line((24,38,30,38),fill=h('FFFFFF')); d.line((33,38,36,38),fill=h('F5C6CF')); d.rectangle((64,37,71,38),fill=h('E9DCC8'))
    # the window
    d.rectangle((GX-3,GY-3,GX+GW+2,GY+GH+2),fill=h('C98F60'),outline=h('A8734A'))
    d.rectangle((GX-5,GY+GH+2,GX+GW+4,GY+GH+3),fill=h('DDAA7A')); d.line((GX-5,GY+GH+4,GX+GW+4,GY+GH+4),fill=h('A8734A'))
    d.rectangle((GX,GY,GX+GW-1,GY+GH-1),fill=(0,0,0,0))
    d.line((GX+GW//2,GY,GX+GW//2,GY+GH-1),fill=h('C98F60')); d.line((GX,GY+12,GX+GW-1,GY+12),fill=h('C98F60'))
    # the shelf
    d.rectangle((150,36,187,37),fill=h('C98F60')); d.line((150,36,187,36),fill=h('DDAA7A')); d.line((150,38,187,38),fill=h('98643A'))
    for x in (154,182): d.rectangle((x,39,x+1,41),fill=h('98643A'))
    # the desk
    d.rectangle((0,DY,W,H),fill=h('CF9A66')); d.line((0,DY,W,DY),fill=h('E2B583')); d.line((0,DY+3,W,DY+3),fill=h('B67F4E')); d.rectangle((0,DY+4,W,H),fill=h('98643A')); d.line((0,DY+4,W,DY+4),fill=h('8A5C3A'))
    for x in range(9,W-8,23): d.line((x,DY+2,x+6,DY+2),fill=h('B98A5B'))
    im.save(OUT/'desk.png')
    for on in (0,1):
        im=Image.new('RGBA',(15,20)); d=ImageDraw.Draw(im); a,b=('86AE74','6A925A')
        d.rectangle((2,18,10,19),fill=h(b)); d.line((6,17,9,9),fill=h(b)); d.line((9,9,6,5),fill=h(b))
        d.polygon([(3,3),(9,1),(13,8),(3,9)],fill=h(a)); d.line((3,9,13,8),fill=h('FFE9A8' if on else 'D8CDB8')); d.line((4,3,8,2),fill=h('AFD09D'))
        im.save(OUT/f'desklamp_{"on" if on else "off"}.png')
    gl=Image.new('RGBA',(44,44)); p=gl.load()
    for y in range(44):
        for x in range(44):
            r=(((x-22)/21)**2+((y-20)/22)**2)**.5
            if r<1: p[x,y]=(255,214,120,int(120*(1-r)//10*10+6))
    gl.save(OUT/'deskglow.png')
    M={'r':'E0766B','R':'C25B52','w':'F6F0E4','t':'A8693C','T':'8A5230'}
    art('mug','''
wtttw..
rrrrrrr
rwrwr.r
rrrrrrr
RrrrR..''',M)
    art('mug_spilled','''
.........
.........
.rrRrw...
.rwrrt...
.rrrrtttt
RRR.ttTtttt''',M)
    for f in range(3): art('steam%d'%f,('''
..w..
.w...
..w..
...w.''','''
.w...
..w..
...w.
..w..''','''
...w.
..w..
.w...
..w..''')[f],{'w':'FFFFFF'})
    art('pot','''
uuuuuuuuuuuu
TttttttttttT
.tttttttttu.
.tttttttttu.
.tttttttttu.
..ttttttuT..
..TttttttT..''',{'t':'CD845C','T':'AA6646','u':'E2A078'})
    art('soil','''
.kKkkKkkKk.''',{'k':'7A5236','K':'5E3D27'})
    im=Image.new('RGBA',(196,7)); d=ImageDraw.Draw(im)          # a garden shelf
    d.rectangle((0,0,195,3),fill=h('C98F60')); d.line((0,0,195,0),fill=h('DDAA7A')); d.line((0,4,195,4),fill=h('98643A'))
    for x in (18,176): d.rectangle((x,5,x+1,6),fill=h('98643A'))
    im.save(OUT/'shelf.png')
if __name__=='__main__':
    S=sheet(); desk()
    import sys
    if len(sys.argv)>1:
        z=Image.new('RGB',(7*(CW*3+4)*3+20,2*CH*3+20),(245,238,226)); 
        for k in range(len(KINDS)):
            for s in range(3):
                c=S.crop((4*CW,(k*3+s)*CH,5*CW,(k*3+s+1)*CH)).resize((CW*3,CH*3),0); z.paste(c,((k%7)*(CW*3+4)*3+s*CW*3+6,(k//7)*(CH*3+10)),c)
        z.save(sys.argv[1])
