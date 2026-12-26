"""Riko's room for the Home page -> assets/room.  Run: python make_room.py (needs Pillow)
Everything is drawn at 1 pixel per pixel; the app shows it 4 times bigger. The room is 196 x 74."""
from pathlib import Path
from PIL import Image, ImageDraw
import random
OUT=Path(__file__).resolve().parents[2]/'assets'/'room'; OUT.mkdir(parents=True,exist_ok=True)
W,H=196,74; FLOOR=58
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w,hh): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def save(im,n): im.save(OUT/(n+'.png'))
def art(rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return im
GX,GY,GW,GH=26,10,40,27        # the glass of the window

def hole(im):                  # the glass of the window
    px=im.load()
    for y in range(GY,GY+GH):
        for x in range(GX,GX+GW): px[x,y]=(0,0,0,0)
def wall():
    im,d=new(W,FLOOR)
    d.rectangle((0,0,W,FLOOR),fill=h('F7E9D2'))
    for x in range(0,W,12): d.rectangle((x,0,x+5,FLOOR),fill=h('F4E2C6'))
    for y in range(6,46,13):
        for i,x in enumerate(range(2,W-3,12)):
            yy=y+(6 if i%2 else 0); im.putpixel((x,yy),h('EBCFAE')); im.putpixel((x+1,yy+1),h('EBCFAE')); im.putpixel((x+2,yy),h('EBCFAE'))
    d.rectangle((0,47,W,FLOOR-1),fill=h('E9CFA8')); d.line((0,46,W,46),fill=h('D3AE7F')); d.line((0,47,W,47),fill=h('F5E1C2'))
    for x in range(8,W,16): d.rectangle((x,50,x+10,55),outline=h('DBBB8E'))
    d.line((0,FLOOR-1,W,FLOOR-1),fill=h('B98A5B')); hole(im); save(im,'room_wall')
def planks(name,shades,seam):
    im,d=new(W,H)
    for y in range(FLOOR,H):
        r=(y-FLOOR)//4; d.line((0,y,W,y),fill=h(shades[r%4]))
    for r,y in enumerate(range(FLOOR,H,4)):
        d.line((0,y,W,y),fill=h(seam))
        for x in range((r*17)%30,W,30): d.line((x,y,x,min(H-1,y+3)),fill=h(seam))
    save(im.crop((0,FLOOR,W,H)),name)
def rug():
    im,d=new(W,H); d.ellipse((74,62,136,72),fill=h('D98C86')); d.ellipse((77,63,133,71),fill=h('EBA9A0')); d.ellipse((82,64,128,70),outline=h('F7D9CF'))
    save(im.crop((74,62,137,73)),'room_rug')
def window():
    # frame, cross bars, sill; the glass is a hole
    im,d=new(W,FLOOR)
    d.rectangle((GX-4,GY-4,GX+GW+3,GY+GH+3),fill=h('A8734A')); d.rectangle((GX-3,GY-3,GX+GW+2,GY+GH+2),fill=h('C98F60'))
    d.rectangle((GX-7,GY+GH+3,GX+GW+6,GY+GH+5),fill=h('DDAA7A')); d.line((GX-7,GY+GH+6,GX+GW+6,GY+GH+6),fill=h('A8734A'))
    hole(im); px=im.load()
    d.line((GX+GW//2,GY,GX+GW//2,GY+GH-1),fill=h('C98F60')); d.line((GX,GY+12,GX+GW-1,GY+12),fill=h('C98F60'))
    save(im.crop((0,0,88,FLOOR)),'room_window')
def curtains(name,cols,edge=None):
    """Always the same shape, so the light in the room fits all of them. cols: three stripes."""
    im,d=new(W,FLOOR); px=im.load()
    # curtains
    for s in (0,1):
        for y in range(GY-6,GY+GH+2):
            w=11-(y-GY)//5 if y<GY+14 else 6+(y-GY-14)//6
            for i in range(w):
                x=GX-6+i if s==0 else GX+GW+5-i; px[x,y]=h(edge if edge and i==w-1 else cols[(i+y//30)%3])
    d.rectangle((GX-9,GY-8,GX+GW+8,GY-7),fill=h('8A5C3A'))
    if name=='room_curtains': save(im.crop((0,0,88,FLOOR)),name)
    return im.crop((0,0,88,FLOOR))
def shelf():
    im,d=new(W,H)
    d.rectangle((158,31,190,32),fill=h('C08552')); d.line((158,33,190,33),fill=h('98643A')); d.line((162,34,162,36),fill=h('98643A')); d.line((186,34,186,36),fill=h('98643A'))
    for x,w,hh,c in ((160,2,8,'C96F66'),(162,3,9,'7FA7C9'),(165,2,7,'E5B95C'),(167,2,8,'86AE74')): d.rectangle((x,31-hh,x+w-1,30),fill=h(c)); d.line((x,31-hh+2,x+w-1,31-hh+2),fill=(255,255,255,90))
    save(im.crop((158,22,191,37)),'room_shelf')
def picture():
    im,d=new(W,H); PX=-42; d.rectangle((116+PX,12,130+PX,23),fill=h('A8734A')); d.rectangle((117+PX,13,129+PX,22),fill=h('DCEBF3')); d.ellipse((120+PX,15,125+PX,21),fill=h('B9B9C4')); im.putpixel((120+PX,17),h('E88B3C')); im.putpixel((122+PX,16),h('2F2D38')); d.line((123+PX,14,124+PX,13),fill=h('F2D24E'))
    save(im.crop((74,12,89,24)),'room_picture')
def scene():                  # the empty room: only what the light needs to know
    im=Image.new('RGBA',(W,H)); L=lambda n:Image.open(OUT/(n+'.png'))
    im.alpha_composite(L('room_wall')); im.alpha_composite(L('room_floor'),(0,FLOOR)); im.alpha_composite(L('room_window')); im.alpha_composite(L('room_curtains')); return im

def perch():
    im,d=new(28,32); d.rectangle((13,3,14,29),fill=h('A8734A')); d.line((14,3,14,29),fill=h('8A5C3A'))
    d.rectangle((1,0,26,2),fill=h('C98F60')); d.line((1,2,26,2),fill=h('98643A')); d.rectangle((0,0,1,2),fill=h('98643A')); d.rectangle((26,0,27,2),fill=h('98643A'))
    d.rectangle((6,29,21,31),fill=h('A8734A')); d.line((6,31,21,31),fill=h('7C5030')); save(im,'perch')

PL={'d':'538C46','g':'6BAF5A','l':'96CD7D','t':'CD845C','T':'AA6646','u':'E2A078','k':'7A5236'}
def plant():
    a='''
......l.........
.....lg....l....
..l..gg...lg....
.lgl.gd..lgg.l..
..ggl.g..gd.lgg.
..dgg.gl.g.lggd.
...dggdggggggd..
.l..ddg.ggdd....
.ggl..dgg....ll.
..dgglgg..llggd.
....dggglggdd...
......dggd......
.......gg.......
.......gd.......
...uuuuuuuuuu...
...TttttttttT...
....tttttttT....
....tttttttT....
....tttttttT....
.....ttttttT....
.....TTTTTT.....'''
    save(art(a,PL),'plant')
def lamp():
    for on in (0,1):
        im,d=new(20,54); s=('E9D9BC','CDB894') if not on else ('FFE9A8','F7CF72')
        for y in range(12): d.line((5-y//3,y,14+y//3,y),fill=h(s[0])); 
        for y in range(12): d.line((12+y//4,y,14+y//3,y),fill=h(s[1]))
        d.line((2,11,17,11),fill=h('B98A5B')); d.line((6,0,13,0),fill=h('B98A5B'))
        d.rectangle((9,12,10,50),fill=h('7C6A5A')); d.line((10,12,10,50),fill=h('5E4F43')); d.rectangle((4,51,15,53),fill=h('7C6A5A')); d.line((4,53,15,53),fill=h('5E4F43'))
        d.line((14,12,14,17),fill=h('C9A24E')); save(im,'lamp_on' if on else 'lamp_off')
def bowl():
    im=art('''
.kkkkkkkkkkkk.
kbbbbbbbbbbbbk
kBbbbbbbbbbbWk
.kBbbhbhbbbWk.
.kBBbbhbbbbbk.
..kkkkkkkkkk..''',{'k':'3F6E8F','b':'6FA8CC','B':'5B93B8','W':'8FC2E0','h':'F2899A'}); save(im,'bowl')
    T={'seed':('''
..ss.s..
.ssSss..
sSsssSs.''',{'s':'D9B26A','S':'B98A45'}),'berry':('''
...g....
.rrgrr..
.rRrrW..
..rrr...''',{'r':'D8505E','R':'B23A48','W':'F08A94','g':'6BAF5A'}),'apple':('''
...k....
..rrgr..
.rwwwwr.
..wwww..''',{'r':'D8505E','w':'FBEFD2','g':'6BAF5A','k':'7A5236'}),'biscuit':('''
.cccc...
ccCccCc.
cCcccc..
.ccCcc..''',{'c':'DDA765','C':'A87440'}),'sunflower':('''
.y.yy.y.
yyKKKyy.
.yKkKy..
yy.y.yy.''',{'y':'F2BE4E','K':'7A5236','k':'5A3A24'}),'corn':('''
..yyy...
.yYyYy..
gyyYyyg.
.gggg...''',{'y':'F7D564','Y':'E0B33E','g':'6BAF5A'})}
    for n,(a,p) in T.items(): save(art(a,p),'treat_'+n)
def cushion():
    save(art('''
...pppppppppppp...
.ppPPPPPPPPPPPPpp.
pPPPPPPPPbPPPPPPPp
pPPPPPPPbbbPPPPPPp
.ppPPPPPPbPPPPPpp.
...DDDDDDDDDDDD...''',{'p':'8E7CC3','P':'B3A5E0','b':'F2D9F0','D':'6F5FA3'}),'cushion')
def swing():
    im,d=new(18,33); d.line((3,0,3,29),fill=h('C9A877')); d.line((14,0,14,29),fill=h('C9A877'))
    for y in range(1,30,3): im.putpixel((3,y),h('A5834F')); im.putpixel((14,y),h('A5834F'))
    d.rectangle((0,29,17,31),fill=h('C98F60')); d.line((0,31,17,31),fill=h('98643A')); save(im,'swing')
def mirror():
    im,d=new(13,27); d.ellipse((0,0,12,20),fill=h('B98A4B')); d.ellipse((1,1,11,19),fill=h('E3BB6C')); d.ellipse((2,2,10,18),fill=h('CFE6F0'))
    d.line((4,8,7,5),fill=h('FFFFFF')); d.line((4,11,9,6),fill=h('EFF8FC')); d.rectangle((5,20,7,24),fill=h('B98A4B')); d.rectangle((2,24,10,26),fill=h('A5783E')); save(im,'mirror')
def shade(name,scene,glass,lamp,reach,floor):
    """The light in a room (see RoomLight). open: where the dark lies, all but the glass of the window.
    glass: the rest, for things in front of the glass. lit: how dark it stays with the lamp on, far away from it. moon: moonlight around the window and on the floor."""
    w,hh=scene.size; gx,gy,gw,gh=glass; cx,cy=gx+gw/2,gy+gh/2
    op,glass_,lit,moon=(Image.new('RGBA',(w,hh)) for _ in range(4)); a,g,b,m=op.load(),glass_.load(),lit.load(),moon.load(); s=scene.load()
    for y in range(hh):
        for x in range(w):
            hole=s[x,y][3]==0
            a[x,y]=(255,255,255,70 if hole else 255); g[x,y]=(255,255,255,185 if hole else 0)
            r=min(1,(((x-lamp[0])/reach)**2+((y-lamp[1])/(reach*.8))**2)**.5)
            b[x,y]=(255,255,255,8+int(r*20)*8)
            if hole: continue
            r=(((x-cx)/(gw*.95))**2+((y-cy)/(gh*1.05))**2)**.5
            k=int(max(0,1-r)*8)*7
            if floor and floor<=y<hh-1:                    # the window falls on the floor, slanted, with its bars
                u=(x-(gx+6+(y-floor)*1.6))/(gw+6); v=(y-floor)/(hh-1-floor)
                if 0<=u<1 and abs(u-.5)>.03 and abs(v-.45)>.05: k=max(k,44)
            if k: m[x,y]=(158,184,240,k)
    save(op,name+'_open'); save(glass_,name+'_glass'); save(lit,name+'_lit'); save(moon,name+'_moon')

def shades():
    shade('room',scene(),(GX,GY,GW,GH),(148,24),105,FLOOR+1)
    shade('desk',Image.open(OUT.parent/'garden'/'desk.png'),(92,9,40,27),(29,49),165,0)

def glow():
    im=Image.new('RGBA',(84,70)); p=im.load()
    for y in range(70):
        for x in range(84):
            r=(((x-42)/40)**2+((y-22)/44)**2)**.5
            if r<1: p[x,y]=(255,214,120,int(115*(1-r)//10*10+6))
    save(im,'glow')

# ---------------- outside
SKY={'day':('8CC8EE','D8F0FA'),'dawn':('8FA6D8','FBD3B8'),'sunset':('7F86C4','F9B27C'),'night':('151B3F','34407A'),'gray':('A9B7C4','D6DEE4'),'graynight':('1C2136','3A4258')}
def sky():
    for n,(a,b) in SKY.items():
        im,d=new(GW,GH); A,B=h(a),h(b)
        for y in range(GH):
            t=(y//3*3)/(GH-3); d.line((0,y,GW,y),fill=tuple(int(A[i]+(B[i]-A[i])*t) for i in range(3))+(255,))
        if n=='night':
            random.seed(4)
            for _ in range(16): im.putpixel((random.randrange(GW),random.randrange(17)),h(random.choice(('FFFFFF','CFD8FF','FFF1C4'))))
        save(im,'sky_'+n)
    for n,(far,near,dot) in {'spring':('8FC77E','6FB061','F5B8CC'),'summer':('A6C46A','86AD52','F2D24E'),'autumn':('D9A25A','B97B42','C9543C'),'winter':('E3EBF2','CFDCE8','FFFFFF')}.items():
        im,d=new(GW,GH); d.ellipse((-14,17,24,46),fill=h(far)); d.ellipse((12,19,58,50),fill=h(near))
        random.seed(2)
        for _ in range(9):
            x=random.randrange(GW)
            for y in range(GH-1,0,-1):
                if im.getpixel((x,y))[3]==0: break
            yy=random.randrange(min(y+2,GH-1),GH); im.putpixel((x,yy),h(dot))
        # a tree
        d.line((31,17,31,21),fill=h('7A5236'))
        if n=='winter': d.line((31,14,31,20),fill=h('7A5236')); d.line((29,14,31,16),fill=h('7A5236')); d.line((33,13,31,16),fill=h('7A5236'))
        else: d.ellipse((28,11,34,17),fill=h({'spring':'F2A8BF','summer':'5E9A4C','autumn':'D8763E'}[n]))
        save(im,'hills_'+n)
        p=im.load()                         # the same hills under the moon
        for y in range(GH):
            for x in range(GW):
                r,g,b,a=p[x,y]; p[x,y]=(int(r*.27+6),int(g*.30+8),int(b*.36+18),a)
        save(im,'hills_'+n+'_night')
    im,d=new(9,9); d.ellipse((0,0,8,8),fill=h('FFE08A')); d.ellipse((1,1,7,7),fill=h('FFD25C')); save(im,'sun')
    im,d=new(8,8); d.ellipse((0,0,7,7),fill=h('F4F0D8')); d.ellipse((3,-1,9,6),fill=(0,0,0,0)); save(im,'moon')
    for n,c,e in (('cloud','FFFFFF','E3EDF4'),('cloud_dark','8794A1','74808D')):
        im,d=new(17,7); d.ellipse((0,3,7,6),fill=h(c)); d.ellipse((4,0,11,6),fill=h(c)); d.ellipse((9,2,16,6),fill=h(c)); d.line((2,6,14,6),fill=h(e)); save(im,n)
    for f in range(4):
        im,d=new(GW,GH); random.seed(7)
        for _ in range(20):
            x,y=random.randrange(GW),random.randrange(GH); y=(y+f*7)%GH; x=(x-f)%GW
            for k in range(3):
                if y+k<GH: im.putpixel((x,y+k),(190,215,240,210))
        save(im,'rain%d'%f)
    for f in range(8):
        im,d=new(GW,GH); random.seed(9)
        for i in range(20):
            x,y=random.randrange(GW),random.randrange(GH); y=int(y+f*GH/8)%GH; x=(x+(0,1,1,0,0,-1,-1,0)[(f+i)%8])%GW; im.putpixel((x,y),(255,255,255,235))
        save(im,'snow%d'%f)
    P={'g':'8E96A8','G':'6B7386','w':'B9C0CE','p':'7A9C8A','o':'E88B3C','k':'2F2D38','r':'D0705E'}
    save(art('''
....GG.......
.ggGGGg......
kppggggggGG..
opgggwwggGGG.
..ggggggG....''',P),'pigeon0')
    save(art('''
.gg..........
kppggggggGG..
opgggwwggGGG.
..gGGGggG....
....GGG......''',P),'pigeon1')
    save(art('''
..ggg........
.gkgg........
oogpp........
..gpggg......
..ggggggg....
..ggwwwggGG..
...gggggGGGG.
....rr.......''',P),'pigeon_sit')
GREEN=('9CC08B','AFD09D','8FB57E')
curtains('room_curtains',GREEN)
planks('room_floor',('CF9A66','C9925D','D3A06C','C58D59'),'B67F4E')
for f in (wall,rug,window,shelf,picture,perch,plant,lamp,bowl,cushion,swing,mirror,glow,shades,sky): f()
if __name__=='__main__':
    # a look at the whole room as it is on the first day
    import sys
    if len(sys.argv)>1:
        L=lambda n:Image.open(OUT/(n+'.png')); c=scene()
        for n,x,y in (('room_rug',74,62),('room_shelf',158,22),('room_picture',74,12)): c.alpha_composite(L(n),(x,y))
        c.save(sys.argv[1])
