"""Riko as jointed pixel-art parts. Same colors and size as before. Faces left; feet on GROUND."""
import math
from functools import lru_cache
from PIL import Image
import bird_looks as looks
C={'A':(255,214,40),'B':(246,232,168),'C':(222,222,228),'D':(126,176,234),'E':(228,228,234),'F':(146,146,156),
   'G':(184,184,192),'H':(244,156,74),'I':(36,36,44),'J':(204,112,52),'K':(200,200,208),'L':(238,104,56),
   'M':(108,108,118),'N':(156,156,166),'O':(150,150,160),'P':(232,140,64),'Q':(112,112,122),'R':(196,112,48),'S':(255,214,41),
   'n':(126,150,226),'W':(92,112,190),'w':(248,248,252)}
W,H=56,46
GROUND=38          # row of the feet
CX=26              # anchor column (old anchor x=10)
OX,OY=CX-10,GROUND-21   # old sprite coordinates -> canvas

def grid(rows):
    rows=[r for r in rows.strip('\n').split('\n')]
    w=max(map(len,rows)); im=Image.new('RGBA',(w,len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c not in '. ': im.putpixel((x,y),C[c]+(255,))
    return im
HEAD={k:grid(v) for k,v in {
'L':"...BBB..\n..BBBBC.\n.DEEEEFG\nHHIEEEFG\nJHEEEKFG\n.JLEECGF\n..KEEGFF",
'up':"..BBBB..\n.DBBBBC.\nHHIEEEFG\nJHEEEEFG\n.JLEEKFG\n..EEECGF\n..KEEGFF",
'down':"....BB..\n..BBBBC.\n.BBEEEFG\n.DEEEEFG\nHHIEEKFG\nJHLEECGF\n.JKEEGFF",
'q':"..BBBB..\n.BBBBBC.\n.EEEEEEG\n.IDEEIEG\n.EHHEEEG\n.LHJELKG\n..EEEKGF",
'front':"..BBBB..\n.BBBBBB.\nGEEEEEEG\nGIEDDEIG\nGEEHHEEG\nGLEHJELG\n.KEEEEK.",
'open':"...BBB..\n..BBBBC.\nHHDEEEFG\nHHIEEEFG\n..LEEKFG\nJJEEECGF\n.JKEEGFF",
'back':"..BBBB..\n.BBBBBB.\nGEEEEEEG\nGEEEEEEG\nGEEEEEEG\nGKEEEEKG\n.KEEEEK.",
}.items()}
EYES={'open':[(2,3)],'back':[],'L':[(2,3)],'up':[(2,2)],'down':[(2,4)],'q':[(1,3),(5,3)],'front':[(1,3),(6,3)]}
CREST={'up':[(4,1),(4,2),(4,3),(4,4),(5,5),(6,5)],'rest':[(4,1),(4,2),(4,3),(5,4),(6,4),(7,3)],
 'dip':[(4,1),(4,2),(5,3),(6,3),(7,2)],'low':[(4,1),(5,2),(6,2),(7,2),(8,1)],'flat':[(5,1),(6,1),(7,0),(8,0),(9,-1)],
 'wind':[(4,1),(5,1),(6,2),(7,2),(8,2),(9,3)],'wind2':[(4,1),(5,1),(6,1),(7,2),(8,2),(9,2)]}
CREST_F={'rest':[(3,1),(4,1),(4,2),(4,3),(5,4)],'up':[(3,1),(4,1),(4,2),(4,3),(4,4),(5,5)]}
NIGHT=False         # True: a floppy nightcap instead of the crest
CAPS={'stand':["...nn...","..nnnW..",".nnnnnWw","wwwwww.w"],'up':["...nw...","...nW...","..nnnW..",".nnnnW..","wwwwww.."],
      'flop':["..nnnW..",".nnnnnWW","wwwwww.w",".......w"],'wind':["..nnnnW..","wwwwwnnWw"]}
CAP_FOR={'up':'up','rest':'stand','dip':'flop','low':'flop','flat':'flop','wind':'wind','wind2':'wind'}
PARTY=False         # True: a party hat
LOOK=None           # a hat or glasses from bird_looks.py
HATS={'stand':["...pp..","...pp..","...rr..","..yyy..","..rrrr.",".bbbbb.",".rrrrrr"],'back':["....pp.","....pp.","...rr..","..yyyy.",".bbbbb.",".rrrrrr"],'wind':[".....pp",".....pp","..ryyrr",".bbyrr.",".rrrrr."]}
HAT_FOR={'up':'stand','rest':'stand','dip':'back','low':'back','flat':'back','wind':'wind','wind2':'wind'}
HATC={'p':(255,244,214),'r':(238,104,122),'y':(255,210,92),'b':(104,170,226)}
def headwear(im,x0,y0,crest,front,flip,hw,head='L',eye=1,reading=0):
    hat=LOOK in looks.HATS
    if PARTY:
        rows=HATS[HAT_FOR[crest]]; ox=0 if front else 1
        for dy,r in enumerate(rows):
            for dx,ch in enumerate(r):
                cx=ox+dx; xx=x0+(hw-1-cx if flip else cx); yy=y0+dy-len(rows)+1
                if ch!='.' and 0<=xx<W and 0<=yy<H: im.putpixel((xx,yy),HATC[ch]+(255,))
        return
    if NIGHT:
        kind=CAP_FOR[crest]; rows=CAPS[kind]; band=next(i for i,r in enumerate(rows) if r.startswith('www')); ox=1 if kind in('wind','up') or front else 2
        for dy,r in enumerate(rows):
            for dx,ch in enumerate(r):
                cx=ox+dx; xx=x0+(hw-1-cx if flip else cx); yy=y0+dy-band
                if ch!='.' and 0<=xx<W and 0<=yy<H: im.putpixel((xx,yy),C[ch]+(255,))
        return
    for cx,up in () if hat and not looks.HATS[LOOK]['crest'] else (CREST_F.get(crest) or CREST_F['rest']) if front else CREST[crest]:
        xx=x0+(hw-1-cx if flip else cx); yy=y0-up
        if 0<=xx<W and 0<=yy<H: im.putpixel((xx,yy),C['A']+(255,))
    if hat: looks.hat(im,LOOK,x0,y0,head,crest,flip,hw)
    elif LOOK and EYES[head] and not reading: looks.glasses(im,LOOK,x0,y0,head,EYES[head],eye,flip,hw)      # he reads with his own glasses
# body without head, wing, tail, feet (top-left = old column 6, row 11)
BODY=grid(""".KEEGFFF...
KEGGGGGFF..
CGGGGGGGFF.
CGGGGGGGGF.
GGGGGGGGGF.
.GGGGGGGGF.
.GGGGGGGF..
..GGGGGFF..
..FFFGGGF..
...FFFFF...""")
FOLD=grid(""".MMM.
MNMMM
MMNMM
MNMMN
MMNM.
MNMM.
MMMM.""")
FOLD_LOOSE=grid(""".MMM..
MNMMM.
MMNMMM
MNMMNM
MMNMMM
.MNMM.
.MMM..""")
WING=grid("""MMMMM.....
MNMNMMMM..
MMNMNMMMMM
MMMNMMMMM.
.MMMMMM...""")
WING_S=grid("""MMMM...
MNMNMM.
MMNMMMM
.MMMM..""")
TAIL=grid("""OO..
.OQ.
.OQ.
.SS.
SSS.""")
TAILB=grid("""OO...
.OOQ.
..OQ.
..OSS
...SS""")
FBODY=grid("""..GEEEEG..
.MGEEEEGM.
MMGCEECGMM
MNGGCCGGNM
MMGGGGGGMM
MNGGGGGGNM
MMGGGGGGMM
.MFGGGGFM.
..FFGGFF..
...FFFF...""")

FLYB=grid("""....CGGGGFF.......
KEEGGGGGGGFFFOO...
KGGGGGGGGGGFFFQQOO
.GGGGGGGGGFFF.QQQSS
..FFFFFFFFF....QSS.""")
FLYW=grid("""MMMMMM......
MNMNMNMMMM..
MMNMNMNMMMMM
MMMNMNMMMMM.
.MMMMMMMM...
..MMMM......""")
FLYW_M=grid("""MMMMMMMM..
MNMNMNMMMM
MMMMMMMMM.""")
def flyer(y=0,pitch=0,wing='open',wa=0,far=None,head='L',hx=0,hy=0,crest='wind',eye=1,feet=None,straight=0):
    """Riko in the air, body level. pitch: degrees (+ = nose up). wa: wing angle (-80 up, 0 back, 70 down)."""
    im=Image.new('RGBA',(W,H)); c=(OX+13,OY+12+y); piv=(6,2)
    J=lambda p:tuple(c[i]+turn((p[0]-piv[0],p[1]-piv[1]),pitch)[i] for i in (0,1))
    if far is not None: place(im,_dark(FLYW),(1,2),J((6,1)),far+pitch)
    if feet:
        a=J((7,4)); 
        for d,cc in ((0,'P'),(3,'R')):
            for k in range(feet): im.putpixel((int(a[0]+d+(0 if straight else k//2)),int(a[1])+k),C[cc]+(255,))
    place(im,FLYB,piv,c,pitch)
    n=J((2,2)); x0,y0=int(round(n[0]-4+hx)),int(round(n[1]-6+hy)); hd=HEAD[head].copy()
    if eye==0: hd.putpixel(EYES[head][0],C['K']+(255,))
    _safe(im,hd,x0,y0)
    headwear(im,x0,y0,crest,False,False,hd.width,head,eye)
    if wing=='open': place(im,FLYW,(1,2),J((6,1)),wa+pitch)
    elif wing=='mid': place(im,FLYW_M,(1,1),J((6,1)),wa+pitch)
    return im

BBODY=grid("""..FGGGGF..
.MMGGGGMM.
MMMMGGMMMM
MNMMMMMMNM
MMNMMMMNMM
MNMMMMMMNM
MMMNMMNMMM
.MMMMMMMM.
..MMOOMM..
...FOOF...""")
def puffed(im):
    """Fluffed-up feathers: one pixel rounder on the sides."""
    o=Image.new('RGBA',(im.width+2,im.height+1)); o.paste(im,(1,0)); p=im.load(); w,h=im.size
    solid=lambda x,y:0<=x<w and 0<=y<h and p[x,y][3]
    for y in range(h+1):
        for x in range(-1,w+1):
            if not solid(x,y) and (solid(x-1,y) or solid(x+1,y) or (y==h and solid(x,y-1))): o.putpixel((x+1,y),C['C' if x<w/2-1 else 'F']+(255,))
    return o
BODYP=puffed(BODY)
FX={'heart':["h.h","hhh",".h."],'z':["zzzz","..z.",".z..","zzzz"],'zz':["zz","zz"],'bang':["b","b","b",".","b"],'feather':["ff.",".ff"],'feather2':[".ff","ff."],
    'tap':[".t","..","t.","..",".t"],'spark':[".s.","s.s",".s."],'lap':["kq.....","kq.....",".kq....",".kqg...",".kqg...",".kqqqqq","kkkkkkk"],'lap2':["kq.....","kq.....",".kq....",".kqG...",".kqG...",".kqqqqq","kkkkkkk"],'cup':["RRRRR","RwRwRR","RRRRR.",".RRR.."],'cupup':["RRR..","RwRR.","RRwRR",".RRR."],'steam':[".w.","w..",".w."],'steam2':["w..",".w.","w.."],'book':[".wwwBwww.","wnnwBwnnw","wwwwBwwww","RRRRRRRRR"],'book2':[".wwwBw...","wnnwBwww.","wwwwBwnnw","RRRRRRRRR"],'keyL':["MM"],'pebble':["pp","pr"],'dots':["b.b.b"],'crumb':["f"], 'foot0':["..ooo","..o..","..o..",".oo..",".o...",".o...",".o..."],'foot1':[".....",".ooo.","..o..","..oo.","...o.","..o..",".o..."]}
FXC={'w':(252,248,236),'n':(170,164,158),'B':(200,190,176),'R':(196,96,88),'h':(242,120,140),'z':(92,104,156),'b':(226,72,64),'f':(184,184,192),'p':(150,140,128),'r':(118,108,98),'t':(150,190,240),'s':(255,206,84),'k':(128,132,150),'q':(178,182,196),'g':(140,210,255),'G':(190,235,255),'M':(108,108,118),'o':(232,140,64)}
def fx(im,items):
    for n,x,y in items:
        for dy,r in enumerate(FX[n]):
            for dx,ch in enumerate(r):
                if ch!='.' and 0<=x+dx<W and 0<=y+dy<H: im.putpixel((x+dx,y+dy),FXC[ch]+(255,))
    return im
_keep=[]
def spin_all(im,ang,c):
    _keep.append(im); p,pv=rot(im,ang,c); o=Image.new('RGBA',im.size); o.paste(p,(int(c[0]-pv[0]),int(c[1]-pv[1]))); return o

def _s2x(im):
    w,h=im.size; p=im.load(); o=Image.new('RGBA',(w*2,h*2)); q=o.load()
    g=lambda x,y: p[x,y] if 0<=x<w and 0<=y<h else (0,0,0,0)
    for y in range(h):
        for x in range(w):
            e=p[x,y];b,d,f,k=g(x,y-1),g(x-1,y),g(x+1,y),g(x,y+1)
            q[2*x,2*y]=d if d==b and b!=f and d!=k else e
            q[2*x+1,2*y]=f if b==f and b!=d and f!=k else e
            q[2*x,2*y+1]=d if d==k and d!=b and k!=f else e
            q[2*x+1,2*y+1]=f if k==f and d!=k and b!=f else e
    return o
_big={}
def rot(im,ang,pivot):
    """Clean pixel rotation (scale up, rotate, pick the winner). Returns image and where the pivot landed. ang: degrees, + = clockwise."""
    ang=round(ang)
    key=(id(im),ang,pivot)
    if key in _big: return _big[key]
    if ang==0: r=(im,pivot)
    else:
        b=_s2x(_s2x(_s2x(im))); n=8; R=int(math.hypot(*im.size))+2; o=Image.new('RGBA',(2*R+1,2*R+1))
        a=math.radians(ang); ca,sa=math.cos(a),math.sin(a); bp=b.load()
        for y in range(2*R+1):
            for x in range(2*R+1):
                cnt={}
                for sy in (-.3,0,.3):
                    for sx in (-.3,0,.3):
                        dx,dy=x-R+sx,y-R+sy
                        u=(dx*ca+dy*sa+pivot[0]+.5)*n; v=(-dx*sa+dy*ca+pivot[1]+.5)*n
                        c=bp[int(u),int(v)] if 0<=u<b.width and 0<=v<b.height else (0,0,0,0)
                        cnt[c]=cnt.get(c,0)+1
                c=max(cnt,key=cnt.get)
                if c[3]: o.putpixel((x,y),c)
        r=(o,(R,R))
    _big[key]=r; return r
def place(im,part,pivot,at,ang=0,flip=False):
    if flip: part=_flip(part); pivot=(part.width-1-pivot[0],pivot[1])
    p,pv=rot(part,ang,pivot)
    im.alpha_composite(p,(int(round(at[0]-pv[0])),int(round(at[1]-pv[1])))) if at[0]-pv[0]>=0 and at[1]-pv[1]>=0 else _safe(im,p,int(round(at[0]-pv[0])),int(round(at[1]-pv[1])))
def _safe(im,p,x,y):
    t=Image.new('RGBA',im.size); t.paste(p,(x,y)); im.alpha_composite(t)
_fl={}
def _flip(p):
    if id(p) not in _fl: _fl[id(p)]=p.transpose(0)
    return _fl[id(p)]
def turn(v,ang):
    a=math.radians(ang); return v[0]*math.cos(a)-v[1]*math.sin(a), v[0]*math.sin(a)+v[1]*math.cos(a)

def riko(x=0,y=0,tilt=0,head='L',hx=0,hy=0,eye=1,crest='rest',wing='fold',wa=0,far=None,tail=0,tailp='A',
         feet=((8,0),(11,0)),body='side',flip_head=False,puff=0,fw=None,glasses=0,wing_over=0,dangle=None):
    """x,y: body offset. tilt: body lean in degrees (- = forward). wing: fold/loose/open/small + angle. feet: (old column, lift) or None."""
    im=Image.new('RGBA',(W,H)); hip=(OX+11+x,OY+19+y)
    J=lambda p:(hip[0]+turn((p[0]-11,p[1]-19),tilt)[0],hip[1]+turn((p[0]-11,p[1]-19),tilt)[1])
    # hanging legs: (angle from straight down, length) for each, + = towards the tail
    for i,(ang,ln) in enumerate((dangle or ())[::-1]):
        a=J((12-3*i,19)); s,c=math.sin(math.radians(ang)),math.cos(math.radians(ang)); col=C['P' if i else 'R']+(255,)
        for k in range(ln+1): qx,qy=int(round(a[0]+s*k)),int(round(a[1]+c*k)); im.putpixel((qx,qy),col)
        im.putpixel((qx-1,qy),col)
    # feet and legs (behind the body)
    if feet:
        for i,(fx,lift) in enumerate(feet[::-1]):
            col='P' if i else 'R'
            fy=GROUND-lift; top=int(hip[1])
            lx=OX+fx+1
            for yy in range(min(top,fy),fy): im.putpixel((min(W-1,lx),yy),C[col]+(255,))
            for d in (0,1): im.putpixel((OX+fx+d,fy),C[col]+(255,))
    if body=='back':
        _safe(im,BBODY,OX+7+x,OY+11+y); neck=(OX+11.0+x,OY+11+y); hp=(4,6); head='back'
        for d,yy in ((0,1),(1,1),(0,2),(1,2),(0,3),(1,3)): im.putpixel((OX+11+x+d,OY+20+y+yy),C['S' if yy>1 else 'Q']+(255,))
    elif body=='front':
        if fw is not None:
            place(im,WING_S,(1,1),(OX+15+x,OY+13+y),fw); place(im,WING_S,(1,1),(OX+8+x,OY+13+y),-fw,flip=True)
        if tail is not None:
            for d,yy in ((0,1),(1,1),(0,2),(1,2)): im.putpixel((OX+11+x+d,OY+20+y+yy),C['S' if yy>1 else 'O']+(255,))
        _safe(im,FBODY,OX+7+x,OY+11+y); neck=(OX+11.0+x,OY+11+y)
        hp=(4,6)
    else:
        if far is not None: place(im,_dark(WING),(1,2),J((11,13)),far+tilt)
        place(im,TAIL if tailp=='A' else TAILB,(0,0),J((14,19)),tail+tilt)
        place(im,BODYP if puff else BODY,(6,8) if puff else (5,8),hip,tilt)
        neck=J((8,11)); hp=(4,6)
    # head stays level
    hd=HEAD[head]; hw=hd.width; top=None
    hxx=neck[0]-hp[0]+hx; hyy=neck[1]-hp[1]+hy
    if flip_head: hd=_flip(hd); hxx=neck[0]-(hw-1-hp[0])+hx
    hxx,hyy=int(round(hxx)),int(round(hyy))
    for k in range(1,max(0,-hy)+1):       # stretched neck
        for d,c in ((2,'K'),(3,'E'),(4,'E'),(5,'G'),(6,'F')):
            dd=(hw-1-d) if flip_head else d
            im.putpixel((hxx+dd-0,hyy+6+k),C[c]+(255,))
    hd=hd.copy()
    for ex,ey in EYES[head]:
        exx=hw-1-ex if flip_head else ex
        if eye==0: hd.putpixel((exx,ey),C['K']+(255,))
        elif eye==.5: hd.putpixel((exx,ey),(120,118,126,255))
    def draw_crest(): headwear(im,hxx,hyy,crest,head in ('front','back'),flip_head,hw,head,eye,glasses)
    if glasses:
        for ex,ey in ((1,2),(2,2),(3,2),(4,2),(1,3),(1,4)): hd.putpixel((ex,ey),(150,96,62,255))
        hd.putpixel((3,3),(215,235,250,255))
    if eye==2:
        for ex,ey in ((2,3),(3,3),(2,4),(3,4)): hd.putpixel((ex,ey),C['I']+(255,))
        hd.putpixel((3,3),(255,255,255,255))
    over=flip_head and body=='side'
    if not over: _safe(im,hd,hxx,hyy); draw_crest()
    if body=='side':
        if wing=='fold': place(im,FOLD,(2,0),J((12,12)),tilt+wa)
        elif wing=='loose': place(im,FOLD_LOOSE,(2,0),J((12,12)),tilt+wa)
        elif wing=='open': place(im,WING,(1,2),J((11,13)),wa+tilt)
        elif wing=='small': place(im,WING_S,(1,1),J((11,13)),wa+tilt)
    if over and not wing_over: _safe(im,hd,hxx,hyy); draw_crest()
    return im
_dk={}
def _dark(p):
    if id(p) not in _dk:
        q=p.copy()
        for y in range(q.height):
            for x in range(q.width):
                c=q.getpixel((x,y))
                if c[3]: q.putpixel((x,y),(int(c[0]*.8),int(c[1]*.8),int(c[2]*.82),255))
        _dk[id(p)]=q
    return _dk[id(p)]
def sheet(frames,path,s=5,cols=10,bg=(255,252,247,255)):
    w,h=frames[0].size; r=(len(frames)+cols-1)//cols
    S=Image.new('RGBA',(cols*w*s,r*h*s),bg)
    for i,f in enumerate(frames): S.alpha_composite(f.resize((w*s,h*s),0),(i%cols*w*s,i//cols*h*s))
    S.save(path)

# ---- the white friend: the same bird, recolored
def _mix(c): return (int(c[0]*.8),int(c[1]*.8),int(c[2]*.82))
_FR={'C':(255,255,255),'G':(243,245,250),'F':(214,220,232),'M':(205,212,226),'N':(228,233,242),'B':(250,251,254),'E':(250,251,254),
     'K':(226,231,241),'A':(214,222,238),'L':(176,196,232),'O':(168,212,238),'Q':(124,178,216),'S':(124,178,216)}
FRIEND={C[k]:v for k,v in _FR.items()}; FRIEND.update({_mix(C[k]):_mix(v) for k,v in _FR.items() if k in 'MN'})
RIM=(190,200,220,255)
def whiten(im):
    o=im.copy(); p=im.load(); q=o.load()
    for y in range(H):
        for x in range(W):
            c=p[x,y]
            if c[3] and c[:3] in FRIEND: q[x,y]=FRIEND[c[:3]]+(255,)
            elif not c[3] and any(0<=x+a<W and 0<=y+b<H and p[x+a,y+b][3] and p[x+a,y+b][:3] in FRIEND for a,b in((1,0),(-1,0),(0,1),(0,-1))): q[x,y]=RIM
    return o
