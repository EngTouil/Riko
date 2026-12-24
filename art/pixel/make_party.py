"""Birthday and holiday things for the room and the branch -> assets/party.  Run: python make_party.py [preview.png] (needs Pillow)
Everything is drawn at 1 pixel per pixel; the app shows it 4 times bigger."""
from pathlib import Path
from PIL import Image, ImageDraw
import math, random, sys
OUT=Path(__file__).resolve().parents[2]/'assets'/'party'; OUT.mkdir(parents=True,exist_ok=True)
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def save(im,n): im.save(OUT/(n+'.png')); return im
def art(name,rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return save(im,name)

def rope(w,span,sag,color):
    """A string with bows. Gives the picture and the height of the string at every x."""
    im=Image.new('RGBA',(w,sag+9)); ys=[]
    for x in range(w):
        u=(x%span)/span*2-1; y=int(round(sag*(1-u*u))); ys.append(y); im.putpixel((x,y),h(color))
    return im,ys
def flags(name,w,span=49,sag=4):
    im,ys=rope(w,span,sag,'B98A5B'); d=ImageDraw.Draw(im); cols=('EE687A','FFD25C','68AAE2','8FC77E','B3A5E0')
    for i,x in enumerate(range(3,w-6,9)):
        y=ys[x+2]+1; c=h(cols[i%5])
        for k,(a,b) in enumerate(((0,5),(0,5),(1,4),(1,4),(2,3))): d.line((x+a,y+k,x+b,y+k),fill=c)
        d.line((x,y,x+5,y),fill=tuple(min(255,v+28) for v in c[:3])+(255,))
    return save(im,name)
MOON=(".gg.","gG..","g...","gG..",".gg."); STAR=("..g..",".gGg.","gGGGg",".gGg.","..g..")
def moons(name,w,span=49,sag=4):
    im,ys=rope(w,span,sag,'A9823E')
    for i,x in enumerate(range(6,w-6,14)):
        y=ys[x]+1; im.putpixel((x+1,y),h('A9823E')); im.putpixel((x+1,min(im.height-1,y+1)),h('A9823E'))
        for dy,r in enumerate(MOON if i%2==0 else STAR):
            for dx,c in enumerate(r):
                yy=y+2+dy
                if c!='.' and yy<im.height: im.putpixel((x-1+dx,yy),h({'g':'F2BE4E','G':'FFE08A'}[c]))
    return save(im,name)
def fanous():
    base='''
....k....
....k....
...kgk...
....g....
...ggg...
..ggggg..
.ggggggg.
.gaybyag.
.gaybyag.
.gaybyag.
.gaybyag.
.ggggggg.
..ggggg..
...ggg...
....g....'''
    for n,p in (('fanous_red',{'a':'F0887A','b':'F0887A'}),('fanous_teal',{'a':'6CC5BE','b':'6CC5BE'})): art(n,base,{'k':'7A5E30','g':'C9973E','y':'FFF0B0',**p})
def table():
    im=Image.new('RGBA',(26,15)); d=ImageDraw.Draw(im)
    d.rectangle((0,0,25,1),fill=h('C98F60')); d.line((0,2,25,2),fill=h('98643A'))
    d.rectangle((3,3,4,14),fill=h('A8734A')); d.rectangle((21,3,22,14),fill=h('A8734A')); d.line((4,3,4,14),fill=h('7C5030')); d.line((22,3,22,14),fill=h('7C5030')); d.line((5,9,20,9),fill=h('98643A'))
    save(im,'table')
def cake():
    art('cake','''
......cc......
......cC......
......cc......
...wwwwwwww...
..wwrwwrwwrw..
..pwppwpppwp..
..pppppppppP..
.wwwwwwwwwwww.
wwwrwwwrwwwrww
pwwppwwpppwwpP
pppppppppppppP
bbbbbbbbbbbbbB
.tttttttttttt.''',{'c':'9BD0F0','C':'EE687A','w':'FFF6EA','r':'EE687A','p':'F6B9C2','P':'E295A2','b':'B97F56','B':'98643A','t':'DCE6EE'})
    art('flame0','''
.y.
yoy
yoy
.w.''',{'y':'FFD25C','o':'FF9A4A','w':'FFF6D0'})
    art('flame1','''
y..
yy.
yoy
.w.''',{'y':'FFD25C','o':'FF9A4A','w':'FFF6D0'})
    art('smoke0','''
..s.
.s..
..s.
.s..''',{'s':'CFCBD2'})
    art('smoke1','''
.s..
..s.
.s..
..s.''',{'s':'CFCBD2'})
def sweets():
    art('sweets','''
......g..g......
.....hhh.ooo....
...ghhHhoOoog...
..ccchhhooobbb..
.cCcCcgpppbBbBb.
.ccccpPpPpbbbbb.
tttttttttttttttt
.TTTTTTTTTTTTTT.''',{'h':'E8B45C','H':'FFE0A0','o':'D98A4A','O':'F6C08A','c':'E9D2A6','C':'B98A45','b':'C98F60','B':'8FC77E','p':'F0A8B4','P':'FFD9DF','g':'8FC77E','t':'E8EEF4','T':'B9C6D2'})
def fireworks():
    for size,pre in ((17,''),(35,'big_')):
        c=size//2; sheet=Image.new('RGBA',(size*6,size*4))       # one row per color
        for k,(a,b) in enumerate((('FF7A8A','FFD9DF'),('FFD25C','FFF6D0'),('7FC4FF','E0F2FF'),('B79CFF','EFE6FF'))):
            for f in range(6):
                im=Image.new('RGBA',(size,size)); r=c*(.18,.45,.7,.88,.97,1)[f]; al=(255,255,255,230,150,70)[f]
                rays=16 if pre else 8
                for i in range(rays):
                    t=2*math.pi*i/rays
                    for q,col in (((1,a),(.93,a),(.8,b),(.62,a),(.4,b)) if pre and i%2==0 else ((1,b),(.72,a)) if pre else ((1,a),(.72,b),(.45,a))) if f>0 else ((1,b),):
                        if f>3 and q<.7: continue
                        x,y=int(round(c+math.cos(t)*r*q)),int(round(c+math.sin(t)*r*q+(f>2)*(f-2)*(1 if pre else .5)))
                        if 0<=x<size and 0<=y<size: im.putpixel((x,y),h(col)[:3]+(al,))
                        if pre and q==1 and 1<=f<4 and x+1<size and y+1<size:
                            for dx,dy in ((1,0),(0,1),(1,1)): im.putpixel((x+dx,y+dy),h(a)[:3]+(al,))
                if f<2: im.putpixel((c,c),h('FFFFFF'))
                sheet.paste(im,(f*size,k*size))
        save(sheet,pre+'fireworks')
flags('flags',196); moons('moons',196); flags('branch_flags',98,span=49,sag=4); moons('branch_moons',98,span=49,sag=3)
fanous(); table(); cake(); sweets(); fireworks()
if len(sys.argv)>1:
    A=OUT.parent; L=lambda n,d='party':Image.open(A/d/(n+'.png')).convert('RGBA')
    def room(kind):
        c=Image.new('RGBA',(196,74)); c.paste(L('sky_night','room'),(26,10)); 
        if kind=='ny':
            for k,f,x,y in ((0,3,26,8),(1,2,44,12),(2,4,36,4)): c.alpha_composite(L('fireworks').crop((f*17,k*17,f*17+17,k*17+17)),(x,y))
        c.alpha_composite(L('hills_winter_night','room'),(26,10)); r=L('room','room'); c.alpha_composite(r)
        for n,x,y in (('mirror',68,41),('plant',3,46),('perch',86,36),('lamp_on',138,13),('swing',116,0),('cushion',170,62),('bowl',120,62)): c.alpha_composite(L(n,'room'),(x,y))
        if kind in('ny','bd'): c.alpha_composite(L('flags'),(0,0))
        else: c.alpha_composite(L('moons'),(0,0)); c.alpha_composite(L('fanous_red'),(6,2)); c.alpha_composite(L('fanous_teal'),(92,2)); c.alpha_composite(L('fanous_red'),(158,2))
        if kind in('bd','eid'): c.alpha_composite(L('table'),(38,55))
        if kind=='bd': c.alpha_composite(L('cake'),(44,42)); c.alpha_composite(L('flame0'),(49,38))
        if kind=='eid': c.alpha_composite(L('sweets'),(43,47))
        return c
    def branch(kind):
        c=L('big_sky_night','branch'); 
        if kind=='ny':
            for k,f,x,y in ((0,3,40,2),(1,2,90,10),(3,4,118,0)): c.alpha_composite(L('big_fireworks').crop((f*35,k*35,f*35+35,k*35+35)),(x,y))
        for n in ('big_hills_winter_night','branch_winter','trunk_winter'): c.alpha_composite(L(n,'branch'))
        if kind=='ny': c.alpha_composite(L('branch_flags'),(28,59))
        else:
            c.alpha_composite(L('branch_moons'),(28,59))
            for n,x in (('fanous_red',34),('fanous_teal',76)): c.alpha_composite(L(n),(x,59))
        c.alpha_composite(L('leaves_winter','branch'),(144,26)); return c
    S=Image.new('RGBA',(196*4+4,74*2*3+4*2),(0,0,0,255)); S=Image.new('RGBA',(196*6+6,(74*3+6)*3))
    for i,c in enumerate((room('ny'),room('bd'),room('ram'),room('eid'),branch('ny'),branch('ram'))): S.paste(c.resize((588,222),0),(i%2*594,i//2*228))
    S.save(sys.argv[1])
