"""Furniture you can buy for Riko's room -> assets/furniture.  Run: python make_furniture.py (needs Pillow)
1 pixel per pixel, shown 4 times bigger. Walls are 196 x 58 with a hole for the window, floors 196 x 16."""
from pathlib import Path
from PIL import Image, ImageDraw
import math, sys
OUT=Path(__file__).resolve().parents[2]/'assets'/'furniture'; OUT.mkdir(parents=True,exist_ok=True)
W,WALL,FL=196,58,16
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w,hh): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def save(im,n): im.save(OUT/('f_'+n+'.png'))
def art(rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return im
def wall(im,n):
    p=im.load()
    for y in range(10,37):
        for x in range(26,66): p[x,y]=(0,0,0,0)
    save(im,n)

# ---------------- wallpapers
def wall_sage():
    im,d=new(W,WALL); d.rectangle((0,0,W,WALL),fill=h('DCE3CB'))
    for x in range(0,W,10): d.rectangle((x,0,x+4,46),fill=h('CFD9BB')); d.line((x+7,0,x+7,46),fill=h('E8EDDB'))
    d.rectangle((0,47,W,56),fill=h('F3EBDA')); d.line((0,46,W,46),fill=h('B9A987')); d.line((0,47,W,47),fill=h('FFFAEE'))
    for x in range(4,W,14): d.line((x,49,x,55),fill=h('E0D4BC'))
    d.line((0,57,W,57),fill=h('B9A987')); wall(im,'wall_sage')
def wall_leaves():
    im,d=new(W,WALL); d.rectangle((0,0,W,WALL),fill=h('F3E7D0'))
    leaf=(('g',0,2),('g',1,1),('g',1,2),('l',2,0),('l',2,1),('s',2,2),('s',3,3),('s',3,4),('g',4,2),('g',5,1),('g',5,2),('l',4,1),('b',3,-2),('b',2,-2))
    col={'g':h('A9BE8C'),'l':h('BFD0A3'),'s':h('C2AE86'),'b':h('DFA08A')}
    for r,y in enumerate(range(4,44,11)):
        for x in range(3+(r%2)*9,W-6,18):
            for c,a,b in leaf:
                if 0<=y+b<46: im.putpixel((x+a,y+b),col[c])
    d.rectangle((0,47,W,56),fill=h('C99A6B')); d.line((0,46,W,46),fill=h('8F6440')); d.line((0,47,W,47),fill=h('E0B788'))
    for x in range(0,W,11): d.line((x,48,x,56),fill=h('B07F52')); d.line((x+1,48,x+1,56),fill=h('D6AB7D'))
    d.line((0,57,W,57),fill=h('8F6440')); wall(im,'wall_leaves')
def wall_panels():
    im,d=new(W,WALL); tones=('CFA072','C89868','D4A87B','C49262','CDA070')
    for i,x in enumerate(range(0,W,9)):
        d.rectangle((x,0,x+8,WALL),fill=h(tones[i*3%5])); d.line((x,0,x,WALL),fill=h('A87848')); d.line((x+1,0,x+1,WALL),fill=h('DDB78D'))
        g=(i*7)%5+2
        for y in range((i*13)%19,WALL,19): d.line((x+g,y,x+g,y+8),fill=h('BB8A5A'))
        if i%4==1: yy=(i*23)%40+4; d.rectangle((x+4,yy,x+5,yy+2),fill=h('A06E42')); im.putpixel((x+4,yy+1),h('7F5432'))
    d.rectangle((0,45,W,47),fill=h('B07D4E')); d.line((0,45,W,45),fill=h('E2BE94')); d.line((0,48,W,48),fill=h('8E6039'))
    d.line((0,56,W,56),fill=h('B07D4E')); d.line((0,57,W,57),fill=h('7F5432')); wall(im,'wall_panels')
def wall_logs():
    im,d=new(W,WALL); rows=[(0,'B9814F'),(10,'B27A49'),(20,'BD8755'),(30,'B07746'),(40,'BA8350'),(50,'AE7544')]
    for i,(y,c) in enumerate(rows):
        d.rectangle((0,y,W,y+9),fill=h(c)); d.line((0,y+1,W,y+1),fill=h('D3A06E')); d.line((0,y+2,W,y+2),fill=h('C79160'))
        d.line((0,y+7,W,y+7),fill=h('9C6638')); d.line((0,y+8,W,y+8),fill=h('8A5830')); d.line((0,y+9,W,y+9),fill=h('E6D3B0'))
        for x in range((i*41)%50,W,50): d.line((x,y+4,x+14,y+4),fill=h('A56E3F')); d.line((x+20,y+5,x+29,y+5),fill=h('A56E3F'))
        x=(i*67+90)%W; d.ellipse((x,y+3,x+4,y+6),fill=h('9C6638')); d.line((x+1,y+4,x+3,y+4),fill=h('7C4D29'))
        x=(i*83)%60+(i%2)*100; d.line((x,y+1,x,y+8),fill=h('80502B'))
    d.line((0,56,W,56),fill=h('8A5830')); d.line((0,57,W,57),fill=h('6E4424')); wall(im,'wall_logs')

# ---------------- floors
def planks(n,tones,seam,shine):
    im,d=new(W,FL)
    for r,y in enumerate(range(0,FL,4)):
        x0=-((r*23)%34); i=r
        for x in range(x0,W,34):
            c=tones[i%len(tones)]; i+=2; d.rectangle((x,y,x+33,y+3),fill=h(c)); d.line((x+5,y+2,x+16,y+2),fill=h(shine)); d.line((x,y,x,y+3),fill=h(seam))
        d.line((0,y,W,y),fill=h(seam))
    save(im,n)
def floors():
    planks('floor_light',('E6C79C','E0BF92','EACDA5'),'C9A272','EFD6B1')
    planks('floor_dark',('8F5F3E','87583A','976745'),'64402A','A2714D')
    im,d=new(W,FL); A,B=h('CB9560'),h('C28C57')                   # herringbone
    for y in range(FL):
        for x in range(W):
            k=(x//8)%2; v=(y+(x%8 if k else 7-x%8)); t=(v//4)%2; edge=v%4==0
            im.putpixel((x,y),h('AE7945') if edge else (A if (t^k) else B) if True else A)
    for x in range(0,W,8): d.line((x,0,x,FL),fill=h('B27C49'))
    d.line((0,0,W,0),fill=h('8D5D33')); save(im,'floor_herring')
    im,d=new(W,FL)                                               # squares of little strips, light and dark
    for r in range(2):
        for i,x in enumerate(range(0,W,8)):
            y=r*8; dark=(i+r)%2; a,b,e=(('B98350','B17A48','A06C3E') if dark else ('D3A06C','CD9964','BC8855'))
            d.rectangle((x,y,x+7,y+7),fill=h(a))
            for k in (2,5): (d.line((x+k,y,x+k,y+7),fill=h(e)) if dark else d.line((x,y+k,x+7,y+k),fill=h(e)))
            if dark: d.rectangle((x+3,y,x+4,y+7),fill=h(b))
            else: d.rectangle((x,y+3,x+7,y+4),fill=h(b))
            d.line((x,y,x+7,y),fill=h('8E5F37')); d.line((x,y,x,y+7),fill=h('8E5F37'))
    save(im,'floor_parquet')

# ---------------- lights
def lantern():
    for on in (0,1):
        p={'k':'5A4034','K':'7A5A48','w':'A8734A','g':'FFE08A' if on else 'CFDDE0','G':'FFF6CF' if on else 'E4EDEE','f':'FF9F40' if on else 'F4EBD8','c':'F4EBD8','o':'FFC658' if on else 'BCCDD2'}
        save(art('''
....kkk....
...k...k...
...k...k...
...kkkkk...
..KwwwwwK..
.kkkkkkkkk.
..kggGggk..
..kgGGGgk..
..koGfGok..
..kogfgok..
..koccogk..
..kooccok..
.kkkkkkkkk.
.wwwwwwwww.
.KKKKKKKKK.''',p),'lantern_on' if on else 'lantern_off')
def pendant():
    for on in (0,1):
        im,d=new(25,29); a,b,c=('FFE9A8','F9D478','E8B04E') if on else ('E2C79C','CFAF80','B08D5E')
        d.line((12,0,12,13),fill=h('7C6A5A')); d.rectangle((9,0,15,1),fill=h('8A5C3A')); d.rectangle((10,12,14,14),fill=h('A8734A'))
        for y in range(9):
            w=4+y; d.line((12-w,15+y,12+w,15+y),fill=h(a if y%3 else b)); d.line((12+w-max(1,w//3),15+y,12+w,15+y),fill=h(b if y%3 else c))
        for x in range(1,24,3): d.line((x,22,x,23),fill=h(c))
        d.line((0,24,24,24),fill=h('A8734A')); d.rectangle((10,25,14,26),fill=h('FFF6CF' if on else 'EEE6D8')); d.line((11,27,13,27),fill=h('FFE08A' if on else 'D6CCBB')); save(im,'pendant_on' if on else 'pendant_off')
def fireplace():
    fire=[['..r....r..','.rr.r..rr.','.roorrror.','roooooorrr','rooyyoooor','.oyyyyyoo.','.oywwyyo..'],
          ['...r..r...','.r.rr.rr..','.rroorroor','rroooooorr','.ooyyyoooo','.oyyyyyoo.','..oywwyyo.'],
          ['....r...r.','..rrr..r..','r.roorrrr.','rrooooooor','roooyyyoor','.ooyyyyyo.','..yywwyo..']]
    P={'r':'E8603C','o':'F78F3A','y':'FFC84E','w':'FFF1B8'}
    for n in ('off','on0','on1','on2'):
        im,d=new(40,38); d.rectangle((3,5,36,35),fill=h('C9B8A4'))
        for r,y in enumerate(range(5,35,5)):                     # stones
            for i,x in enumerate(range(3-(r%2)*4,37,8)):
                a,b=max(3,x),min(36,x+7); 
                if b-a>1: d.rectangle((a,y,b,y+4),fill=h(('C7B5A0','BBA893','D2C2AE','C0AE9A')[(i*3+r)%4])); d.line((a,y+4,b,y+4),fill=h('9C8975')); d.line((b,y,b,y+4),fill=h('9C8975')); d.line((a,y,b-1,y),fill=h('DED0BE'))
        d.rectangle((9,15,30,33),fill=h('6F5A4A')); d.rectangle((11,13,28,14),fill=h('6F5A4A')); d.rectangle((10,16,29,33),fill=h('4A3A34' if n=='off' else '6B3A2A')); d.rectangle((12,14,27,15),fill=h('4A3A34' if n=='off' else '5A3228'))
        d.rectangle((0,2,39,5),fill=h('A8734A')); d.line((0,2,39,2),fill=h('D09A68')); d.line((0,5,39,5),fill=h('7C5030')); d.line((3,6,36,6),fill=h('8A7866'))
        d.rectangle((1,34,38,37),fill=h('A89784')); d.line((1,34,38,34),fill=h('D2C2AE')); d.line((1,37,38,37),fill=h('83725F'))
        for x,y,w in ((13,31,14),(15,29,10)): d.rectangle((x,y,x+w-1,y+1),fill=h('8A5C3A')); d.line((x,y+1,x+w-1,y+1),fill=h('5E3C24')); d.line((x,y,x,y+1),fill=h('D8AE80')); d.line((x+w-1,y,x+w-1,y+1),fill=h('D8AE80'))
        d.line((11,33,28,33),fill=h('3A2C28'))
        if n!='off':
            f=fire[int(n[2])]; big=art('\n'.join(f),P); big=big.resize((14,13),0) if False else big
            im.alpha_composite(big,(15,22)); 
            for x,y,c in ((14,27,'F78F3A'),(14,28,'F78F3A'),(25,28,'E8603C'),(13,29,'E8603C')): im.putpixel((x,y),h(c))
            d.line((12,32,27,32),fill=h('F78F3A')); d.line((15,32,23,32),fill=h('FFC84E'))
        save(im,'fire_'+n)

# ---------------- places to sit and sleep
def perches():
    im,d=new(32,36)                                               # a real branch
    d.rectangle((15,3,17,32),fill=h('8E6440')); d.line((17,4,17,32),fill=h('6E4A2C')); d.line((15,8,15,28),fill=h('A97C54'))
    d.line((2,2,29,2),fill=h('8E6440')); d.line((1,1,30,1),fill=h('A97C54')); d.line((3,0,27,0),fill=h('B98C62')); d.line((4,3,28,3),fill=h('6E4A2C'))
    d.line((17,17,23,11),fill=h('8E6440')); d.line((17,18,23,12),fill=h('6E4A2C')); d.line((15,23,10,18),fill=h('8E6440'))
    for x,y in ((23,10),(25,9),(24,12),(9,17),(7,18),(29,4),(3,4)): d.rectangle((x,y,x+1,y+1),fill=h('6BAF5A')); im.putpixel((x,y),h('96CD7D'))
    d.ellipse((8,31,24,35),fill=h('8E6440')); d.ellipse((9,31,23,33),fill=h('C79A6C')); d.ellipse((12,31,20,33),outline=h('A97C54')); save(im,'perch_branch')
    im,d=new(28,34); G,L,D='E8B93E','FFE68A','B07F22'             # the golden one
    d.rectangle((13,5,14,31),fill=h(G)); d.line((14,5,14,31),fill=h(D)); d.line((13,6,13,26),fill=h(L))
    d.rectangle((2,2,25,4),fill=h(G)); d.line((3,2,24,2),fill=h(L)); d.line((2,4,25,4),fill=h(D))
    for x in (0,25): d.ellipse((x,1,x+2,5),fill=h(G)); im.putpixel((x+1,2),h('FFF8D8')); im.putpixel((x+1,5),h(D))
    d.ellipse((11,14,16,19),fill=h(G)); d.line((12,15,13,15),fill=h('FFF8D8')); d.line((12,18,15,18),fill=h(D))
    d.point([(12,16),(13,16),(14,16),(15,16),(13,17),(14,17)],fill=h('D8505E'))
    d.rectangle((8,30,19,31),fill=h(G)); d.line((8,30,19,30),fill=h(L)); d.rectangle((5,32,22,33),fill=h(G)); d.line((5,32,22,32),fill=h(L)); d.line((5,33,22,33),fill=h(D)); save(im,'perch_gold')
def ring():
    im,d=new(25,36); d.line((12,0,12,9),fill=h('C9A877'))
    for y in range(1,9,3): im.putpixel((12,y),h('A5834F'))
    d.ellipse((0,9,24,34),outline=h('8A5C3A')); d.ellipse((1,10,23,33),outline=h('C98F60')); d.ellipse((2,11,22,32),outline=h('98643A'))
    d.rectangle((4,29,20,31),fill=h('C98F60')); d.line((4,29,20,29),fill=h('DDAA7A')); d.line((4,31,20,31),fill=h('98643A'))
    for x,y in ((11,8),(13,8),(10,10),(14,10)): d.rectangle((x,y,x+1,y),fill=h('6BAF5A'))
    d.rectangle((11,9,13,10),fill=h('E88B7A')); save(im,'swing_ring')
def beds():
    im,d=new(26,11)
    d.ellipse((2,0,23,6),fill=h('7C5030')); d.ellipse((4,1,21,5),fill=h('F2E2C2')); d.ellipse((7,2,18,5),fill=h('FFF6E2'))
    for y in range(3,11):
        w=(12,13,13,12,12,11,10,8)[y-3]
        for x in range(13-w,13+w): 
            if y<5 and 4+(5-y)<=x<=21-(5-y): continue
            im.putpixel((x,y),h(('B98C5A','A2743F','CFA673','8E6236')[(x*3+y*5+(x*y)%3)%4]))
    for x,y in ((0,4),(25,5),(1,8),(24,8)): im.putpixel((x,y),h('CFA673'))
    save(im,'nest'); im.paste((0,0,0,0),(0,0,26,4)); d.rectangle((4,4,21,4),fill=(0,0,0,0)); save(im,'nest_front')     # the front edge, when somebody sits inside
    im,d=new(38,22); w,l,k='B07D4E','D3A06E','7C5030'              # a little wooden bed
    d.rectangle((0,1,3,21),fill=h(w)); d.line((0,1,0,21),fill=h(l)); d.line((3,2,3,21),fill=h(k)); d.ellipse((0,0,3,3),fill=h(l))
    d.rectangle((34,7,37,21),fill=h(w)); d.line((34,7,34,21),fill=h(l)); d.line((37,8,37,21),fill=h(k)); d.ellipse((34,6,37,9),fill=h(l))
    d.rectangle((4,5,33,12),fill=(0,0,0,0)); d.rectangle((4,14,33,18),fill=h(w)); d.line((4,14,33,14),fill=h(l)); d.line((4,18,33,18),fill=h(k))
    d.rectangle((4,10,33,13),fill=h('FBF3E4')); d.rectangle((14,9,33,16),fill=h('7FA77A')); d.line((14,9,33,9),fill=h('9CC08B')); d.line((14,16,33,16),fill=h('64895F'))
    for x in range(16,33,6): d.rectangle((x,9,x+1,16),fill=h('F3E7D0'))
    d.line((14,12,33,12),fill=h('F3E7D0')); d.rectangle((14,9,15,15),fill=h('F3E7D0'))
    d.rectangle((4,7,12,10),fill=h('FFFFFF')); d.line((5,6,11,6),fill=h('FFFFFF')); d.line((4,10,12,10),fill=h('DDD3C2')); save(im,'bed')

# ---------------- rugs, pictures, toys
def rugs():
    im,d=new(48,11)
    for i,c in enumerate(('A8734A','F0DDB8','C98F60','F5E8CC','86AE74','F5E8CC')):
        d.ellipse((i*4,i if i<5 else 5,47-i*4,10-i if i<5 else 5),fill=h(c))
    save(im,'rug_braid')
    im,d=new(84,12)
    for y in range(12):
        s=(11-y)//2; x0,x1=s,83-s; d.line((x0,y,x1,y),fill=h(('C96F55','C96F55','F0DDB8','7FA77A','F0DDB8','E5B95C','E5B95C','F0DDB8','7FA77A','F0DDB8','C96F55','C96F55')[y]))
        if y in (3,8):
            for x in range(x0+3,x1-2,6): im.putpixel((x,y),h('F0DDB8')); im.putpixel((x+1,y),h('F0DDB8'))
        for x in (x0-1,x1+1):
            if y%2 and 0<=x<84: im.putpixel((x,y),h('F0DDB8'))
    save(im,'rug_stripes')
def pictures():
    im,d=new(23,17); d.rectangle((0,0,22,16),fill=h('8A5C3A')); d.rectangle((1,1,21,15),fill=h('C98F60')); d.rectangle((2,2,20,14),fill=h('F9D9A8')); d.rectangle((2,2,20,5),fill=h('F6BE94'))
    d.ellipse((13,4,16,7),fill=h('FFF1C4')); d.polygon([(2,12),(8,5),(14,12)],fill=h('8C9DB8')); d.polygon([(6,7),(8,5),(10,7)],fill=h('FFFFFF')); d.polygon([(10,13),(16,8),(20,12),(20,13)],fill=h('6F84A3')); d.rectangle((2,12,20,14),fill=h('6BAF5A')); d.line((2,12,20,12),fill=h('86C274')); save(im,'pic_hills')
    im,d=new(21,24); d.ellipse((0,0,20,23),fill=h('8A5C3A')); d.ellipse((1,1,19,22),fill=h('D3A06E')); d.ellipse((2,2,18,21),fill=h('8A5C3A')); d.ellipse((3,3,17,20),fill=h('EAF0DC'))
    def bird(x,y,f,body,dark,face,cheek,crest):                  # two friends on a branch
        px=lambda a,b,c: im.putpixel((x+a*f,y+b),h(c))
        for b,(a0,a1) in enumerate(((0,1),(-1,2),(-1,2),(-1,2),(-1,3),(-1,3),(0,3))):
            for a in range(a0,a1+1): px(a,b,face if b<3 else body)
        px(1,-1,crest); px(2,-2,crest); px(0,1,'2F2D38'); px(1,2,cheek); px(-2,1,'C9B48C'); px(3,5,dark); px(3,6,dark); px(4,7,dark)
    bird(8,8,-1,'A9ABB8','7E8090','F6E08A','EE8A66','F2CC4E'); bird(12,8,1,'F6F3EC','D5D0C6','FFFFFF','F4A8A0','F2D98A')
    d.line((5,15,15,15),fill=h('A8734A')); d.line((6,16,14,16),fill=h('7C5030')); d.rectangle((10,5,10,5),fill=h('E8707C')); im.putpixel((9,4),h('E8707C')); im.putpixel((11,4),h('E8707C')); im.putpixel((10,4),h('E8707C')); save(im,'pic_friends')
def toys():
    save(art('''
..rrrww..
.rrrwwww.
rrrrwwwbb
rrRwwwbbb
yyyyWbbbb
yyyygggbB
yyygggggB
.yYgggGG.
..YYGGG..''',{'r':'E07A6A','R':'C9604F','w':'FFF7E6','W':'E8DCC4','b':'7FA7C9','B':'648CAF','y':'F2C95C','Y':'D6A93E','g':'86AE74','G':'6A935A'}),'ball')
    save(art('''
wwwwwwwwwww
kkkkkkkkkkk
w....s....k
w...ggg...k
w..gLgGG..k
w..gLgGG..k
w..gggGG..k
w.gLggGGG.k
w.ggggGGD.k
w.DDDDDDD.k
w....d....k
w.........k
w.........k
wwwwwwwwwww
kkkkkkkkkkk''',{'w':'C98F60','k':'8A5C3A','s':'C9A877','g':'F0C650','G':'DDA935','L':'FFF1B8','D':'B07F22','d':'7C5030'}),'bell')
    save(art('''
....kk.................
...mwwk................
..mwwwwk...............
..mwewwwk..............
.mmwwwwwk..............
.mmwwkwwk...........mm.
..mmwwkk...rrrr....mmm.
..mmwwwk.rrrrrrrr.mmm..
...mwwwwrrrRRRRrrwwm...
....wwwwwrrrrrrrwwww...
....wwwwwwwwwwwwwwwwk..
.....wwwwwwwwwwwwwwwk..
.....wwWWWWWWWWWWwwk...
.....wwk........wwk....
....wwk.........wwk....
b...wwk..........wwk..b
bb..wk............wk.bb
.bbbbbbbbbbbbbbbbbbbbb.
...BBBBBBBBBBBBBBBBB...''',{'w':'DDB07C','W':'BE8C58','k':'8A5C3A','m':'7C5030','e':'2F2D38','r':'D8705E','R':'F2A08C','b':'A8734A','B':'7C5030'}),'horse')
def clock():
    im,d=new(17,27); d.polygon([(8,0),(0,7),(16,7)],fill=h('8A5C3A')); d.polygon([(8,2),(3,7),(13,7)],fill=h('B07D4E')); d.rectangle((7,4,9,7),fill=h('4A3A34')); im.putpixel((8,5),h('F2C95C')); im.putpixel((8,6),h('F2C95C'))
    d.rectangle((2,8,14,20),fill=h('B07D4E')); d.line((2,8,2,20),fill=h('D3A06E')); d.line((14,8,14,20),fill=h('8A5C3A')); d.line((2,20,14,20),fill=h('7C5030'))
    d.ellipse((3,9,13,19),fill=h('7C5030')); d.ellipse((4,10,12,18),fill=h('FFF7E6'))
    for x,y in ((8,10),(12,14),(8,18),(4,14)): im.putpixel((x,y),h('B07D4E'))
    d.line((6,21,6,24),fill=h('C9A24E')); d.line((10,21,10,23),fill=h('C9A24E')); d.rectangle((5,24,7,26),fill=h('8A5C3A')); d.rectangle((9,23,11,25),fill=h('8A5C3A'))
    for x,y in ((1,8),(15,8),(1,12),(15,12)): im.putpixel((x,y),h('6BAF5A'))
    save(im,'clock')
def glows():
    for n,w,hh,cx,cy,rx,ry,c,a in (('glow_lantern',56,48,28,24,27,23,(255,196,104),120),('glow_pendant',96,72,48,22,46,48,(255,218,132),110),('glow_fire',104,66,52,40,50,38,(255,156,78),125)):
        im=Image.new('RGBA',(w,hh)); p=im.load()
        for y in range(hh):
            for x in range(w):
                r=math.hypot((x-cx)/rx,(y-cy)/(ry if y>cy or n!='glow_pendant' else ry*.42))
                if r<1: p[x,y]=c+(int(a*(1-r)//10*10+5),)
        save(im,n)
# ---------------- second delivery: curtains, bowls, plants, music and gadgets
def curtains_():
    from make_room import curtains
    for n,c,e in (('cream',('F3E7CF','FAF1DE','E6D6B8'),'C9A877'),('rose',('DE9A94','EBB0A8','CE867F'),'F7E3D8'),('checks',('C4694F','D98A6C','B2573F'),'F3E7D0')):
        im=curtains(n,c,e)
        if n=='checks':                                            # like a picnic cloth
            p=im.load(); red={h(x) for x in c}
            for y in range(im.height):
                for x in range(im.width):
                    if p[x,y] in red and (y//2)%3==0: p[x,y]=h('F3E7D0') if (x//2)%2 else h('E2B79E')
        save(im,'curtain_'+n)
def bowls():
    B="""
.kkkkkkkkkkkk.
kbbbbbbbbbbbbk
kBbbbbbbbbbbWk
.kBbbbbbbbbWk.
.kBBbbbbbbbbk.
..kkkkkkkkkk.."""
    im=art(B,{'k':'6E4424','b':'B07D4E','B':'94633A','W':'D3A06E'}); [im.putpixel((x,3),h('8A5C3A')) for x in range(3,11)]; [im.putpixel((x,2),h('C08C5A')) for x in (4,5,8,9)]; save(im,'bowl_wood')
    im=art(B,{'k':'A85C78','b':'F6D3DC','B':'E6B4C2','W':'FFF0F4'})
    for x,c in ((3,'FFFFFF'),(7,'F2C95C'),(10,'FFFFFF')): im.putpixel((x,3),h('E8707C' if c=='FFFFFF' else 'E8983C')); [im.putpixel((x+a,3+b),h(c)) for a,b in ((1,0),(-1,0),(0,1),(0,-1)) if im.getpixel((x+a,3+b))[:3]!=h('A85C78')[:3]]
    save(im,'bowl_flower')
    im=art(B,{'k':'9A6A16','b':'E8B93E','B':'C8942A','W':'FFF3B8'}); [im.putpixel((x,2),h('FFE68A')) for x in range(3,9)]; im.putpixel((6,3),h('D8505E')); im.putpixel((7,3),h('D8505E')); im.putpixel((6,4),h('A83444')); im.putpixel((7,4),h('A83444')); im.putpixel((3,3),h('5B93B8')); im.putpixel((10,3),h('5B93B8')); save(im,'bowl_gold')
def plants_():
    save(art("""
.....f......
....fyf.....
....gfg.....
...gGlgG....
...gGlgG.g..
.g.wGlgw.gg.
gg.gGlgG.gl.
gl.gwlwG.gl.
glgggGlgGgg.
.ggggGlgGg..
...gwlgwG...
...gGlgG....
...gGlgG....
..uuuuuuuu..
..TttttttT..
...tttttT...
...tkktkT...
...tttttT...
....TTTT....""",{'f':'F29AB4','y':'FFD25C','g':'6BAF5A','G':'4F8A44','l':'96CD7D','w':'E8F2D0','u':'E2A078','t':'CD845C','T':'AA6646','k':'F0D2B0'}),'cactus')
    save(art("""
.......s.......
.......s.......
......s.s......
.....s...s.....
....s.....s....
...s..ll...s...
..s.lggggl..s..
.s.lgGggGgl..s.
.sgggGgglggglg.
.lgGgglgggGgggl
uuuuuuuuuuuuuuu
.tttttttttttTT.
.gtttttttttTTg.
lg.tttttttTT.gl
g...TTTTTTT..gg
gl..g..g.g....g
.g.lg.gl.gl..lg
.gl.g.g...g..g.
..g.gl....gl.g.
..l..g.....g...
.....l.....l...""",{'s':'C9A877','l':'A5D88C','g':'6BAF5A','G':'4F8A44','u':'E0B788','t':'B07D4E','T':'8A5C3A'}),'hangplant')
    save(art("""
.....yyyy......
...yyYyyYyy....
..yYykkkkyYy...
..yykKkkKkyy...
.yYkkKkKkkkYy..
.yykKkkkKkkyy..
..yykkKkkkyy...
..yYykkkkyYy...
...yyYyyYyy....
.....yyyy......
......gG.......
......gG..ll...
......gG.lggl..
.ll...gGlgGg...
lggl..gGgg.....
.gGgl.gG.......
...gGggG.......
......gG.......
......gG..l....
......gGllg....
......gGgG.....
......gG.......
...uuuuuuuu....
...wwwwwwwW....
...bbbbbbbB....
...wwwwwwwW....
....wwwwwW.....
....bbbbbB.....
....WWWWWW.....""",{'y':'FFD04A','Y':'F0A92E','k':'8A5A34','K':'6A4024','g':'6BAF5A','G':'4F8A44','l':'96CD7D','u':'D8E4EC','w':'F4F8FA','W':'C6D4DE','b':'7FA7C9','B':'648CAF'}),'sunflower')
def bath():
    im,d=new(30,24)
    d.rectangle((13,9,17,20),fill=h('BDB3A6')); d.line((13,9,13,20),fill=h('D8CFC2')); d.line((17,9,17,20),fill=h('988C7E')); d.rectangle((12,14,18,15),fill=h('CFC5B8'))
    d.ellipse((7,19,23,23),fill=h('A89C8E')); d.ellipse((8,19,22,21),fill=h('CFC5B8'))
    d.ellipse((0,1,29,11),fill=h('988C7E')); d.rectangle((0,0,29,5),fill=(0,0,0,0)); d.ellipse((0,1,29,8),fill=h('D8CFC2')); d.ellipse((2,2,27,7),fill=h('5FA3CC')); d.ellipse((3,3,26,7),fill=h('86C4E4')); d.line((7,4,12,4),fill=h('D4F0FA')); d.line((17,6,21,6),fill=h('D4F0FA')); d.point([(9,10),(15,11),(21,10)],fill=h('BDB3A6'))
    save(im,'bath')
    f=im.copy(); f.paste((0,0,0,0),(0,0,30,6)); 
    for x in range(3,27): 
        if f.getpixel((x,6))[3] and im.getpixel((x,6))[:3] in (h('5FA3CC')[:3],h('86C4E4')[:3],h('D4F0FA')[:3]): pass
    save(f,'bath_front')
    for k in range(3):                                            # drops
        im,d=new(30,20)
        for a in (-62,-38,-14,12,36,60):
            r=(6,12,16)[k]; x=15+math.sin(math.radians(a))*r*.95; y=18-math.cos(math.radians(a))*r+(0,0,5)[k]
            d.rectangle((x,y,x+(1 if k<2 else 0),y+(1 if k<2 else 0)),fill=h('A9DCF2' if a%4 else '7CC0E2'))
        save(im,'splash%d'%k)
def tank():
    FISH="""
.oo..o
owooo.
ooooo.
.oo..o"""
    for k in range(4):
        im,d=new(26,20); d.rectangle((0,0,25,1),fill=h('8A5C3A')); d.rectangle((0,18,25,19),fill=h('8A5C3A')); d.line((0,0,25,0),fill=h('B07D4E'))
        d.rectangle((0,2,25,17),fill=h('CFE6EF')); d.rectangle((1,3,24,17),fill=h('8CCBE6')); d.rectangle((1,3,24,4),fill=h('BEE6F4')); d.rectangle((1,15,24,17),fill=h('EAD3A2'))
        for x in range(2,24,3): im.putpixel((x,16),h('D0B27C'))
        for x,t,c in ((4,8,'5FA45A'),(6,10,'7CC06C'),(21,9,'5FA45A')):
            for y in range(t,16): im.putpixel((x+((y+k)//3%2),y),h(c))
        f=art(FISH,{'o':'F2883C','w':'2F2D38'}); im.alpha_composite(f,((15,12,9,12)[k],(6,7,6,5)[k]))
        g=art(FISH.replace('o','p'),{'p':'E8C24A','w':'2F2D38'}).transpose(Image.FLIP_LEFT_RIGHT).crop((0,0,6,4)); im.alpha_composite(g,((8,10,12,10)[k],11))
        for x,y in (((18,12),(19,8)),((18,10),(19,6)),((18,8),(19,5)),((18,6),(19,13)))[k]: im.putpixel((x,y),h('F0FBFF'))
        d.line((2,5,2,9),fill=h('E2F4FA')); save(im,'tank%d'%k)
def tv():
    for n in ('off','on0','on1','on2'):
        im,d=new(20,20); d.line((9,4,5,0),fill=h('7C6A5A')); d.line((10,4,14,0),fill=h('7C6A5A')); im.putpixel((5,0),h('C9A24E')); im.putpixel((14,0),h('C9A24E'))
        d.rectangle((0,5,19,17),fill=h('8A5C3A')); d.rectangle((1,5,18,16),fill=h('B07D4E')); d.line((1,5,18,5),fill=h('D3A06E')); d.rectangle((2,18,4,19),fill=h('6E4424')); d.rectangle((15,18,17,19),fill=h('6E4424'))
        d.rectangle((2,7,13,15),fill=h('4A3A34')); d.rectangle((3,7,12,14),fill=h('3E4A54' if n=='off' else '9AD4EE'))
        d.rectangle((15,8,16,9),fill=h('F2D9A8')); d.rectangle((15,11,16,12),fill=h('F2D9A8')); im.putpixel((15,14),h('5E3C24')); im.putpixel((17,14),h('5E3C24'))
        if n=='off': d.line((4,9,6,7),fill=h('6E7E8A'))
        else:                                                     # a very short film about a worm
            k=int(n[2]); d.rectangle((3,12,12,14),fill=h('86AE74')); d.rectangle((10-k,8,11-k,8),fill=h('FFFFFF')); im.putpixel((4,8),h('FFE08A')); im.putpixel((5,8),h('FFE08A'))
            for i in range(4): im.putpixel((5+k+i,11-((i+k)%2)),h('E88BA0'))
        save(im,'tv_'+n)
def train():
    save(art("""
.........................pp...
...................kkkkk.pp...
...................kbbbk.pp...
rrrrrrr..yyyyyyyy..ggggggggg..
rRRRRRr..y.yy.y.y..gGGGGGGGgg.
rRRRRRr..yYYYYYYy..gGGyyGGGGg.
rrrrrrr..yyyyyyyy..ggggggggggo
kkkkkkkkkkkkkkkkkkkkkkkkkkkkoo
.www.ww...ww.ww....www.ww.ww..
.wdw.ww...ww.ww....wdw.ww.ww..
.www...............www........""",{'p':'5A4034','k':'5A4034','b':'BEE6F4','r':'D8705E','R':'EE9A84','y':'E5B95C','Y':'F6D88E','g':'6A9A62','G':'8CBF80','o':'C9A24E','w':'7C5030','d':'E0B788'}),'train')
def telescope():
    im,d=new(24,30)
    for x0,y0,x1,y1,c in ((11,15,3,29,'8A5C3A'),(12,15,20,29,'8A5C3A'),(12,15,12,28,'6E4424')): d.line((x0,y0,x1,y1),fill=h(c)); d.line((x0+1,y0,x1+1,y1),fill=h('B07D4E'))
    d.line((7,23,17,23),fill=h('A5783E')); d.rectangle((10,12,14,15),fill=h('C9A24E'))
    for i in range(20):                                           # the tube, looking up to the left
        x=22-i; y=16-int(i*.72); t=2 if i<5 else 3 if i<13 else 4
        d.rectangle((x-1,y-t//2,x,y-t//2+t),fill=h('5E7FA8' if i%13>1 else 'E8B93E')); im.putpixel((x-1,y-t//2),h('8FB0D4' if i%13>1 else 'FFE68A'))
    d.line((1,0,4,5),fill=h('E8B93E')); d.line((0,1,3,6),fill=h('BEE6F4')); save(im,'telescope')
def wallshelf():
    im,d=new(38,8); d.rectangle((0,0,37,2),fill=h('B07D4E')); d.line((0,0,37,0),fill=h('D3A06E')); d.line((0,2,37,2),fill=h('7C5030'))
    for x in (5,30): d.rectangle((x,3,x+1,6),fill=h('8A5C3A')); d.point((x+(2 if x<9 else -1),3),fill=h('8A5C3A')); d.point((x+(3 if x<9 else -2),3),fill=h('8A5C3A')); im.putpixel((x,7),h('6E4424'))
    for x in range(12,28,4): im.putpixel((x,1),h('98643A'))
    save(im,'wallshelf')
def player():
    for k in range(4):
        im,d=new(26,30); d.rectangle((1,14,24,27),fill=h('8A5C3A')); d.rectangle((2,14,23,26),fill=h('B07D4E')); d.line((2,14,23,14),fill=h('D3A06E')); d.rectangle((2,28,4,29),fill=h('6E4424')); d.rectangle((21,28,23,29),fill=h('6E4424'))
        d.rectangle((4,17,21,24),fill=h('E9D9BC')); d.rectangle((4,17,21,24),outline=h('8A5C3A'))        # the cloth over the speaker
        for y in range(18,24):
            for x in range(5+(y%2),21,2): im.putpixel((x,y),h('CDB894'))
        d.rectangle((1,12,24,13),fill=h('98643A')); d.line((1,12,24,12),fill=h('C98F60'))
        d.ellipse((2,6,18,12),fill=h('24222C')); d.ellipse((4,7,16,11),outline=h('45424F')); d.ellipse((8,8,12,10),fill=h('E07A6A')); im.putpixel((10,9),h('FFF7E6'))
        a=k*math.pi/2; im.putpixel((int(10+6*math.cos(a)),int(9+2*math.sin(a))),h('8E8A9A')); im.putpixel((int(10+5*math.cos(a+.5)),int(9+2*math.sin(a+.5))),h('6A6676'))
        d.line((21,5,21,11),fill=h('C9A24E')); d.line((21,5,15,8),fill=h('E8C46A')); d.rectangle((14,8,15,9),fill=h('7C6A5A')); d.rectangle((20,9,22,11),fill=h('A5834F')); im.putpixel((21,4),h('FFE68A'))
        save(im,'player%d'%k)
    for k,(a,c) in enumerate(((""" .nn
 n.n
 n.n
nn.nn
nn.nn""",'E8983C'),("""..n.
..nn
..n.
nnn.
nnn.""",'86AE74'))): save(art('\n'.join(r.strip(' ') if False else r for r in a.split('\n')),{'n':c}),'note%d'%k)
def records():
    """The three records from above, turning: for the panel of the record player."""
    for name,a,b,mark in (('evening','E8895A','F6B27E','sun'),('sunny','F2C64E','FBE39A','flower'),('sleepy','7C8FD0','A9B7E8','moon')):
        for k in range(4):
            im=Image.new('RGBA',(26,26)); p=im.load(); t=k*math.pi/4
            for y in range(26):
                for x in range(26):
                    dx,dy=x-12.5,y-12.5; r=math.hypot(dx,dy)
                    if r>12.9: continue
                    w=(math.atan2(dy,dx)-t)%(math.pi)                 # two bands of light that turn with it
                    c='17151D' if r>12 else '2B2833' if int(r)%3 else '211F28'
                    if 5.6<r<12 and abs(w-math.pi/2)<.26: c='5A5668' if int(r)%3 else '47434F'
                    if r<=5.4: c=a if r>4.4 else b
                    if r<.8: c='FFFAF0'
                    p[x,y]=h(c)
            dot=lambda q,c:[im.putpixel(z,h(c)) for z in q]
            if mark=='sun': dot([(10,14),(11,14),(12,14),(13,14),(14,14),(15,14),(11,15),(14,15)],'C9603A')
            elif mark=='flower': dot([(12,10),(13,10),(10,12),(10,13),(15,12),(15,13),(12,15),(13,15)],'E8983C')
            else: dot([(x,y) for y in range(8,18) for x in range(8,18) if math.hypot(x-12.2,y-12.7)<3.9 and math.hypot(x-14.2,y-11.6)>3.3 and math.hypot(x-12.5,y-12.5)>.8],'FFF4C8')
            save(im,'record_%s%d'%(name,k))
def glow2():
    im=Image.new('RGBA',(44,36)); p=im.load()
    for y in range(36):
        for x in range(44):
            r=math.hypot((x-22)/21,(y-17)/17)
            if r<1: p[x,y]=(150,214,244,int(95*(1-r)//10*10+5))
    save(im,'glow_tv')
for f in (wall_sage,wall_leaves,wall_panels,wall_logs,floors,lantern,pendant,fireplace,perches,ring,beds,rugs,pictures,toys,clock,glows,curtains_,bowls,plants_,bath,tank,tv,train,telescope,wallshelf,player,records,glow2): f()
if __name__=='__main__' and len(sys.argv)>1:
    R=OUT.parent/'room'; L=lambda n:Image.open(OUT/('f_'+n+'.png')); o=Image.new('RGBA',(W*2+4,WALL*2+FL*2+4+90),h('F6F1EA'))
    for i,(a,b) in enumerate((('sage','light'),('leaves','herring'),('panels','dark'),('logs','parquet'))):
        x,y=(i%2)*(W+4),(i//2)*(WALL+FL+4); o.alpha_composite(L('wall_'+a),(x,y)); o.alpha_composite(L('floor_'+b),(x,y+WALL)); o.alpha_composite(Image.open(R/'room_window.png'),(x,y)); o.alpha_composite(L('curtain_'+('cream','rose','checks','cream')[i]),(x,y))
    x=2; 
    for n in ('lantern_off','lantern_on','pendant_off','pendant_on','fire_off','fire_on0','fire_on1','fire_on2','perch_branch','perch_gold','swing_ring','nest','bed'): i=L(n); o.alpha_composite(i,(x,192-i.height)); x+=i.width+3
    x=2
    for n in ('rug_braid','rug_stripes','pic_hills','pic_friends','ball','bell','horse','clock'): i=L(n); o.alpha_composite(i,(x,234-i.height)); x+=i.width+5
    x=250
    for n in ('bowl_wood','bowl_flower','bowl_gold','train','note0','note1'): i=L(n); o.alpha_composite(i,(x,234-i.height)); x+=i.width+4
    q=Image.new('RGBA',(o.width,40),h('F6F1EA')); x=2
    for n in ('cactus','hangplant','sunflower','bath','splash1','tank0','tank2','tv_off','tv_on1','telescope','wallshelf','player0','player1'): i=L(n); q.alpha_composite(i,(x,38-i.height)); x+=i.width+4
    z=Image.new('RGBA',(o.width,o.height+40)); z.paste(o,(0,0)); z.paste(q,(0,o.height)); o=z
    o.resize((o.width*4,o.height*4),0).save(sys.argv[1])
