"""Letters, treasures and rare moments -> assets/surprises.  Run: python make_surprises.py (needs Pillow)
1 pixel per pixel, shown 4 times bigger."""
from pathlib import Path
from PIL import Image, ImageDraw
import math
OUT=Path(__file__).resolve().parents[2]/'assets'/'surprises'; OUT.mkdir(parents=True,exist_ok=True)
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w,hh): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def save(im,n): im.save(OUT/(n+'.png'))
def art(rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return im
def envelope(name,seal,deep):
    save(art('''
.eeeeeeeeeeeee.
ewwwwwwwwwwwwwe
elwwwwwwwwwwwle
ewlwwwwwwwwwlwe
ewwlwwwwwwwlwwe
ewwwlwsssRlwwwe
ewwwwlsSsRwwwwe
ewwwwwsssRwwwwe
ewwwwwwRRwwwwwe
emmmmmmmmmmmmme
.eeeeeeeeeeeee.
''',dict(e='B99A78',w='FFF6E4',l='DCC4A2',m='EEDCC0',s=seal,S='FFD9D2' if seal!='7FB2DC' else 'DDF0FF',R=deep)),name)
def parcel():
    save(art('''
....rr...rr....
...rDrr.rrDr...
...rrrRRRrrr...
.eeeeerrReeeee.
ellllllrRlllllE
ebbbbbbrRbbbbbE
eEEEEEErREEEEEE
.ebbbbbrRbbbbE.
.ebbbbbrRbbbbE.
.errrrrrRrrrrE.
.eRRRRRRRRRRRE.
.ebbbbbrRbbbbE.
.eddddddRddddE.
.eEEEEEEEEEEEE.
''',dict(e='A9744A',E='96643C',l='EBC398',b='D9A877',d='C28F5F',r='E9808A',R='C75F6B',D='A84A56')),'s_parcel')
def letterbox():
    save(art('''
..bbbbbbbbbb..
.bllllllllllb.
blrrrrrrrrrrdb
blrrrrrrrrrrdb
blrKKKKKKKKrdb
blrrrrrrrrrrdb
blrrrwrrwrrrdb
blrrrwwwwrrrdb
blrrrrwwrrrrdb
bddddddddddddb
.bb........bb.
''',dict(b='8A4B45',l='F0A59C',r='DB7F77',d='B8625C',K='5E2F2C',w='FFF4E2')),'s_letterbox')
def chest():
    p=dict(b='6B4027',l='C98F60',L='E3B488',d='A9704A',y='F2C94C',Y='FFE9A0',k='3B2415',g='FFF1B0',r='E9808A',c='86BCE8')
    save(art('''
..bbbbbbbbb..
.bLLLyLLLLLb.
bLllllllllllb
blllllllllldb
byyyyyyyyyyyb
blllllYlllldb
bllllyklllldb
bllllyylllldb
blllllllllldb
bdddddddddddb
.bbbbbbbbbbb.
''',p),'s_chest0')
    save(art('''
.bbbbbbbbbbb.
bLLLLLLLLLLLb
bdddddddddddb
bkkkkkkkkkkkb
bkkgkcckkrkkb
bkgYgcYkrrykb
byyyyyyyyyyyb
bllllyylllldb
blllllllllldb
bdddddddddddb
.bbbbbbbbbbb.
''',p),'s_chest1')
T={}
def t(name,rows,pal): T[name]=art(rows,pal)
def treasures():
    t('button','''
..rrr..
.rRRRd.
rRkRkRd
rRRRRRd
.dkRkd.
..ddd..
'''.replace('k','K'),dict(r='F7B7BF',R='EE8794',d='C9606E',K='7E2F3B'))
    t('feather','''
....bbb
...bBBb
..bBwB.
.bBwBb.
.bwBb..
w.bb...
''',dict(b='4E86BD',B='86BCE8',w='E8F5FF'))
    t('shell','''
...p...
.pPwPp.
pPwPwPp
dPwPwPd
.dPwPd.
..ddd..
''',dict(p='F2B79C',P='F9D3BE',w='FFF3EA',d='D38E72'))
    t('stone','''
..bbb..
.bwBBb.
bwBBBBb
bBBBBdb
.bBddb.
..bbb..
''',dict(b='3E68A8',B='6C9BE0',w='D7E8FF',d='527FC4'))
    t('key','''
.yy....
y..y...
y..yyyy
.yy.y.y
....d.d
.......
''',dict(y='F2C94C',d='C99A2E'))
    t('coin','''
..yyy..
.yYYYd.
yYYdYYd
yYYdYYd
.dYYYd.
..ddd..
''',dict(y='FFE9A0',Y='F2C14E',d='B9852B'))
    t('marble','''
..ggg..
.gwcCg.
gwcppCg
gccpCCg
.gCCCg.
..ggg..
''',dict(g='4F9C8D',w='FFFFFF',c='B9EBDD',C='7FCDB9',p='F29BB2'))
    t('acorn','''
...s...
.bbbbb.
bBbBbBb
.nNNNn.
.nNNNn.
...n...
''',dict(s='6B4A2B',b='8A6238',B='A97C4B',n='B9783C',N='E3A662'))
    t('star','''
...y...
...yy..
yyYYyyy
.yYYYy.
.yYyYy.
.y...y.
''',dict(y='F6D568',Y='FFF1B0'))
    t('leaf','''
....yy.
..yyYy.
.yYyYy.
.yYYyy.
.oyyy..
o......
''',dict(y='E9A93A',Y='FFD978',o='A5702A'))
    t('cap','''
.r.r.r.
rRRRRRr
RwRRRRd
RRRRRRd
dRRRRdd
.d.d.d.
''',dict(r='D66B62',R='EC8C82',w='FFE3DE',d='A94A44'))
    t('moon','''
..mmm..
.mMMMm.
mMMdMMm
mMMMMdm
.mdMMm.
..mmm..
''',dict(m='B9C4E6',M='F0F4FF',d='C9D3F0'))
    for n,im in T.items():
        save(im,'t_'+n)
        dark=Image.new('RGBA',im.size)
        for x in range(im.width):
            for y in range(im.height):
                if im.getpixel((x,y))[3]: dark.putpixel((x,y),h('8F7B6C'))
        save(dark,'t_'+n+'_dark')
def butterfly():
    p=dict(o='E88A3C',O='FFC06A',k='5A3A2C',w='FFF2D8')
    save(art('''
oo...oo
oOo.oOo
oOOkOOo
.oOkOo.
.owkwo.
..o.o..
''',p),'s_butterfly0')
    save(art('''
..o.o..
..oOo..
..OkO..
..OkO..
..wkw..
.......
''',p),'s_butterfly1')
def star():
    im,d=new(13,8)
    for i in range(11): im.putpixel((i,round(i*.5)),(255,240,190,40+i*18))
    for x,y in ((10,6),(12,6),(11,5),(11,7)): im.putpixel((x,y),h('FFE9A6'))
    im.putpixel((11,6),h('FFFFFF')); save(im,'s_star')
    for i,(r,a) in enumerate(((1,255),(3,220),(5,120))):
        im,d=new(13,13)
        for k in range(8):
            x,y=6+round(math.cos(k*math.pi/4)*r),6+round(math.sin(k*math.pi/4)*r); im.putpixel((x,y),h('FFE9A6' if k%2 else 'FFFFFF')[:3]+(a,))
        if i==0: im.putpixel((6,6),h('FFFFFF'))
        save(im,f's_wish{i}')
def sparkle():
    save(art('..w..\n..w..\nwwWww\n..w..\n..w..',dict(w='FFE9A6',W='FFFFFF')),'s_sparkle0'); save(art('.....\n..w..\n.wWw.\n..w..\n.....',dict(w='FFE9A6',W='FFFFFF')),'s_sparkle1')
def rainbow():
    C=('F08A84','F5B26B','F7E08A','9CD69A','86BDEB','B79BDE')
    for name,w,hh,cx,cy,R,band in (('rainbow',40,27,17,27,22,1.25),('big_rainbow',196,74,80,78,64,2.6)):
        im=Image.new('RGBA',(w,hh)); p=im.load()
        for y in range(hh):
            for x in range(w):
                r=math.hypot(x-cx,(y-cy)*1.02); i=int((R-r)//band)
                if 0<=i<6: p[x,y]=h(C[i])[:3]+(165 if name=='rainbow' else 140,)
        save(im,name)
envelope('s_letter','E9808A','C75F6B'); envelope('s_letter_friend','7FB2DC','5A8DBB'); parcel(); letterbox(); chest(); treasures(); butterfly(); star(); sparkle(); rainbow()
