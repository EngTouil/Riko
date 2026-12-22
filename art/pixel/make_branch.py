"""The Flock page: a branch outside where Riko and his friend live -> assets/branch.  Run: python make_branch.py (needs Pillow)
The scene is 196 x 74 small pixels; the app shows it 4 times bigger. The birds stand on y = 55."""
from pathlib import Path
from PIL import Image, ImageDraw
import random, math, sys
OUT=Path(__file__).resolve().parents[2]/'assets'/'branch'; OUT.mkdir(parents=True,exist_ok=True)
W,H,TOP=196,74,55
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w=W,hh=H): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def save(im,n): im.save(OUT/(n+'.png')); return im
SKY={'day':('8CC8EE','DDF2FA'),'dawn':('8FA6D8','FBD3B8'),'sunset':('7F86C4','F9B27C'),'night':('121836','34407A'),'gray':('A9B7C4','D6DEE4'),'graynight':('1A1F33','3A4258')}
def moonlit(im):
    p=im.load()
    for y in range(im.height):
        for x in range(im.width):
            r,g,b,a=p[x,y]; p[x,y]=(int(r*.27+6),int(g*.30+8),int(b*.36+18),a)
    return im
def sky():
    for n,(a,b) in SKY.items():
        im,d=new(); A,B=h(a),h(b)
        for y in range(H): t=(y//4*4)/(H-4); d.line((0,y,W,y),fill=tuple(int(A[i]+(B[i]-A[i])*t) for i in range(3))+(255,))
        if n=='night':
            random.seed(11)
            for _ in range(70): im.putpixel((random.randrange(W),random.randrange(50)),h(random.choice(('FFFFFF','CFD8FF','FFF1C4','8E9BE0','8E9BE0'))))
        save(im,'big_sky_'+n)
    P={'spring':('B4D6A6','8FC77E','6FB061','F5B8CC','F2A8BF'),'summer':('BFD79A','A6C46A','86AD52','F2D24E','5E9A4C'),'autumn':('E6C48E','D9A25A','B97B42','C9543C','D8763E'),'winter':('EEF3F8','E3EBF2','CFDCE8','FFFFFF','9FB4B0')}
    for n,(far,mid,near,dot,tree) in P.items():
        im,d=new(); random.seed(5)
        d.ellipse((40,44,150,110),fill=h(far)); d.ellipse((130,47,230,110),fill=h(far))
        d.ellipse((-40,51,70,120),fill=h(mid)); d.ellipse((90,55,240,130),fill=h(mid)); d.ellipse((30,62,140,130),fill=h(near)); d.rectangle((0,71,W,H),fill=h(near))
        for x,y,s in ((22,51,4),(33,53,3),(150,55,4),(161,55,3),(176,57,5),(118,58,3)):
            d.line((x,y-1,x,y+3),fill=h('7A5236'))
            if n=='winter': d.line((x-2,y-4,x,y-1),fill=h('7A5236')); d.line((x+2,y-5,x,y-2),fill=h('7A5236')); d.line((x,y-5,x,y),fill=h('7A5236'))
            else: d.ellipse((x-s,y-2*s,x+s,y),fill=h(tree))
        for _ in range(46):
            x,y=random.randrange(W),random.randrange(56,H)
            if im.getpixel((x,y))[3]: im.putpixel((x,y),h(dot))
        save(im,'big_hills_'+n); save(moonlit(im.copy()),'big_hills_'+n+'_night')
    im,d=new(15,15); d.ellipse((0,0,14,14),fill=h('FFE59A')); d.ellipse((2,2,12,12),fill=h('FFD25C')); save(im,'big_sun')
    im,d=new(13,13); d.ellipse((0,0,12,12),fill=h('F4F0D8')); d.ellipse((5,-2,15,9),fill=(0,0,0,0)); save(im,'big_moon')
    for n,c,e in (('big_cloud','FFFFFF','E3EDF4'),('big_cloud_dark','8794A1','74808D')):
        im,d=new(30,11); d.ellipse((0,5,12,10),fill=h(c)); d.ellipse((6,0,19,10),fill=h(c)); d.ellipse((15,3,29,10),fill=h(c)); d.line((4,10,25,10),fill=h(e)); save(im,n)
    for f in range(4):
        im,d=new(); random.seed(7)
        for _ in range(90):
            x,y=random.randrange(W),random.randrange(H); y=(y+f*H//4)%H; x=(x-f)%W
            for k in range(3):
                if y+k<H: im.putpixel((x,y+k),(190,215,240,200))
        save(im,'big_rain%d'%f)
    for f in range(8):
        im,d=new(); random.seed(9)
        for i in range(80):
            x,y=random.randrange(W),random.randrange(H); y=int(y+f*H/8)%H; x=(x+(0,1,1,0,0,-1,-1,0)[(f+i)%8])%W; im.putpixel((x,y),(255,255,255,235))
        save(im,'big_snow%d'%f)
LEAF={'spring':('538C46','6BAF5A','96CD7D','F5B8CC'),'summer':('3F7A3A','569A4A','7DBB62','96CD7D'),'autumn':('A8482E','D0703A','E8A24A','F2C75E'),'winter':('3E6656','568272','7FA596','FFFFFF')}
def cluster(im,cx,cy,rx,ry,pal,seed,snow=False):
    """A bunch of leaves: overlapping little leaf shapes, light on top."""
    random.seed(seed); dark,mid,light,dot=[h(c) for c in pal]; pts=[]
    for _ in range(int(rx*ry*1.1)):
        a,r=random.random()*6.283,random.random()**.5; pts.append((cx+math.cos(a)*rx*r,cy+math.sin(a)*ry*r))
    for i,(x,y) in enumerate(sorted(pts,key=lambda p:p[1]-cy+random.random()*4,reverse=True)):
        u=(y-cy)/ry; c=light if u<-.25 and random.random()<.7 else dark if u>.35 and random.random()<.75 else mid
        s=random.choice((-1,1)); x,y=int(x),int(y)
        for dx,dy in ((0,0),(s,0),(2*s,1),(s,1),(0,-1)):
            if 0<=x+dx<im.width and 0<=y+dy<im.height: im.putpixel((x+dx,y+dy),c)
    for _ in range(int(rx*ry/9)):
        a,r=random.random()*6.283,random.random()**.5*.9; x,y=int(cx+math.cos(a)*rx*r),int(cy+math.sin(a)*ry*r*(.9 if not snow else .5)-(ry*.4 if snow else 0))
        for dx,dy in ((0,0),(1,0),(0,1),(1,1)) if not snow else ((0,0),(1,0),(2,0),(1,-1)):
            if 0<=x+dx<im.width and 0<=y+dy<im.height and im.getpixel((x+dx,y+dy))[3]: im.putpixel((x+dx,y+dy),dot)
def branch():
    B,D,L=h('8A5C3A'),h('6B452B'),h('A97649')
    for n,pal in LEAF.items():
        winter=n=='winter'
        im,d=new()                                   # the branch: thick on the left, thin on the right
        for x in range(W):
            t=x/W; thick=9-6*t+ (1 if (x//13)%3==0 else 0); y0=TOP+(1 if x>158 else 0)+(1 if x>176 else 0)
            for y in range(y0,int(y0+thick)): im.putpixel((x,y),L if y==y0 else D if y>=y0+thick-2 else B)
        for x in range(6,W-5,11):
            y=TOP+2+(x*7)%3
            for k in range(4): im.putpixel((x+k,y),D)
        for x,y,x2,y2 in ((60,TOP+7,52,TOP+13),(112,TOP+5,121,TOP+11),(146,TOP+4,152,TOP+9)): d.line((x,y,x2,y2),fill=D)
        d.ellipse((26,TOP+2,31,TOP+6),fill=D); d.ellipse((27,TOP+3,30,TOP+5),fill=B)
        for cx,cy,rx,ry,s in ((52,TOP+15,7,4,3),(122,TOP+13,6,4,4),(153,TOP+11,5,3,5)): cluster(im,cx,cy,rx,ry,pal,s,winter)
        if winter:
            random.seed(1)
            for x in range(W):
                y0=TOP+(1 if x>158 else 0)+(1 if x>176 else 0)
                if (x//9)%4!=1: im.putpixel((x,y0),h('FFFFFF')); (x%5<3) and im.putpixel((x,y0+1),h('E3EBF2'))
        save(im,'branch_'+n)
        im,d=new()                                   # the trunk and the leaves above: they don't move
        for y in range(H):
            w=13+(1 if y//7%2 else 0)+(3 if y>58 else 0)
            for x in range(w): im.putpixel((x,y),D if x>=w-2 or (x*5+y*3)%17==0 else L if x==3 or x==4 and y%9<4 else B)
        cluster(im,14,3,26,9,pal,21,winter); cluster(im,48,-1,16,7,pal,22,winter); cluster(im,2,17,12,7,pal,23,winter); cluster(im,176,-3,24,8,pal,24,winter)
        save(im,'trunk_'+n)
        im,d=new(52,40); d.ellipse((13,10,46,33),fill=h(pal[0])); d.ellipse((6,20,24,33),fill=h(pal[0])); cluster(im,30,21,20,15,pal,31,winter); cluster(im,14,26,11,9,pal,32,winter); save(im,'leaves_'+n)      # a bush at the end of the branch, to hide behind
        im,d=new(2,2); d.rectangle((0,0,1,1),fill=h({'spring':'F5B8CC','summer':'7DBB62','autumn':'E8A24A','winter':'FFFFFF'}[n])); im.putpixel((1,0),h({'spring':'FFD9E3','summer':'96CD7D','autumn':'D0703A','winter':'E3EBF2'}[n])); save(im,'petal_'+n)
def art(name,rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return save(im,name)
def small():
    K={'k':'3A2F2C','K':'5A4A44','y':'FFE9A8','Y':'FFD25C','g':'8C8478','r':'D8483E','R':'F07A6A','b':'2F2D38','w':'FFFFFF'}
    for on in (0,1):
        k=dict(K); 
        if not on: k['y'],k['Y']='A39B8A','8C8478'
        art('lantern_'+('on' if on else 'off'),'''
....k....
....k....
...kkk...
..kKKKk..
.kkkkkkk.
.kyyyyyk.
.kyYYYyk.
.kyYYYyk.
.kyYYYyk.
.kyyyyyk.
.kkkkkkk.
...kKk...''',k)
    art('ladybug0','''
.rbr..
rRrbr.
brrrbb
.b..b.''',K)
    art('ladybug1','''
.rbr..
rRrbr.
brrrbb
b..b..''',K)
    art('heart','''
.rr.rr.
rRrrrrr
rrrrrrr
.rrrrr.
..rrr..
...r...''',{'r':'E8737F','R':'FBC0CA'})
    im,d=new(70,60); p=im.load()
    for y in range(60):
        for x in range(70):
            r=(((x-35)/34)**2+((y-30)/29)**2)**.5
            if r<1: p[x,y]=(255,206,110,int(130*(1-r)//10*10+6))
    save(im,'lanternglow')
    op,gl,lit,moon=(Image.new('RGBA',(W,H)) for _ in range(4)); a,g,b=op.load(),gl.load(),lit.load()      # see RoomLight: here everything is "glass"
    for y in range(H):
        for x in range(W):
            a[x,y]=(255,255,255,60); g[x,y]=(255,255,255,195)
            r=min(1,(((x-132)/84)**2+((y-52)/60)**2)**.5); b[x,y]=(255,255,255,8+int(r*20)*11)
    for n,i in (('open',op),('glass',gl),('lit',lit),('moon',moon)): save(i,'branch_'+n)
sky(); branch(); small()
if len(sys.argv)>1:
    out=Image.new('RGBA',(W*3*2+6,(H*3+6)*4))
    for i,(n,s,t) in enumerate((('spring','day',''),('spring','night','_night'),('summer','sunset',''),('summer','night','_night'),('autumn','day',''),('autumn','graynight','_night'),('winter','gray',''),('winter','night','_night'))):
        I=lambda q:Image.open(OUT/(q+'.png')).convert('RGBA'); c=I('big_sky_'+s); c.alpha_composite(I('big_hills_'+n+t)); c.alpha_composite(I('branch_'+n)); c.alpha_composite(I('trunk_'+n)); c.alpha_composite(I('leaves_'+n),(144,26))
        if t: c.alpha_composite(I('lantern_on'),(128,TOP+4))
        if i==0: c.alpha_composite(I('ladybug0'),(90,TOP-4))
        out.paste(c.resize((W*3,H*3),0),((i%2)*(W*3+6),(i//2)*(H*3+6)))
    out.save(sys.argv[1])
