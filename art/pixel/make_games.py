"""The toy shelf and the four games -> assets/games.  Run: python make_games.py [preview.png] (needs Pillow)
Everything is drawn at 1 pixel per pixel; the app shows it 4 times bigger. The scene is 196 x 92."""
from pathlib import Path
from PIL import Image, ImageDraw
import sys
OUT=Path(__file__).resolve().parents[2]/'assets'/'games'; OUT.mkdir(parents=True,exist_ok=True)
W,H=196,92; TABLE=76; SHELF=62
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w,hh): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def save(im,n): im.save(OUT/(n+'.png')); return im
def art(rows,pal):
    rows=rows.strip('\n').split('\n'); im=Image.new('RGBA',(max(map(len,rows)),len(rows)))
    for y,r in enumerate(rows):
        for x,c in enumerate(r):
            if c in pal: im.putpixel((x,y),h(pal[c]))
    return im
def box(d,x0,y0,x1,y1,edge,fill,top=None,low=None):
    """A soft rectangle: no corner pixels, a light top line, a dark bottom line."""
    d.rectangle((x0+1,y0,x1-1,y1),fill=h(edge)); d.rectangle((x0,y0+1,x1,y1-1),fill=h(edge)); d.rectangle((x0+1,y0+1,x1-1,y1-1),fill=h(fill))
    if top: d.line((x0+1,y0+1,x1-1,y0+1),fill=h(top))
    if low: d.line((x0+1,y1-1,x1-1,y1-1),fill=h(low))

# ---------------- the play corner
def wall():
    im,d=new(W,H); d.rectangle((0,0,W,H),fill=h('DCE8D4'))
    for x in range(0,W,14): d.rectangle((x,0,x+6,H),fill=h('D4E2CB'))
    for y in range(8,H,16):
        for i,x in enumerate(range(3,W-3,14)):
            yy=y+(8 if i%2 else 0)
            if yy<H-1: im.putpixel((x,yy),h('B9CFAF')); im.putpixel((x+1,yy+1),h('B9CFAF')); im.putpixel((x-1,yy+1),h('B9CFAF'))
    return im,d
def lamp(im,d):
    d.line((98,0,98,3),fill=h('7C6A5A')); d.rectangle((92,3,104,4),fill=h('D9A441')); d.rectangle((89,5,107,7),fill=h('F0C15E')); d.line((89,7,107,7),fill=h('B98A34')); d.rectangle((95,8,101,8),fill=h('FFE9A8'))
def scenes():
    im,d=wall(); lamp(im,d)
    # the table goes over the whole width; the birds and the games stand on it
    d.rectangle((0,TABLE,W,TABLE+4),fill=h('DDAA7A')); d.line((0,TABLE,W,TABLE),fill=h('F0C79A'))
    for x in range(10,W,37): d.line((x,TABLE+2,x+17,TABLE+2),fill=h('CF9A66'))
    d.rectangle((0,TABLE+5,W,H),fill=h('B97F50')); d.line((0,TABLE+5,W,TABLE+5),fill=h('8A5C3A')); d.line((0,H-3,W,H-3),fill=h('A56F44'))
    for x in range(0,W,49): d.line((x,TABLE+6,x,H),fill=h('A56F44'))
    save(im,'play_table')
    im,d=wall(); lamp(im,d)
    d.rectangle((6,SHELF,189,SHELF+3),fill=h('C98F60')); d.line((6,SHELF,189,SHELF),fill=h('E6B98A')); d.line((6,SHELF+3,189,SHELF+3),fill=h('98643A'))
    for x in (22,170): d.line((x,SHELF+4,x,SHELF+9),fill=h('98643A')); d.line((x+1,SHELF+4,x+1,SHELF+7),fill=h('C98F60'))
    save(im,'play_shelf')
    # evening: dark around the lamp, in steps
    im=Image.new('RGBA',(W,H)); p=im.load()
    for y in range(H):
        for x in range(W):
            r=min(1,(((x-98)/128)**2+((y-46)/82)**2)**.5); p[x,y]=(22,17,34,int(max(0,r-.3)*12)*16)
    save(im,'play_evening')

# ---------------- the boxes on the shelf (36 x 30)
def boxes():
    P=lambda n:Image.open(OUT/(n+'.png'))
    def lid(c,dark,light,name,paint):
        im,d=new(36,30); box(d,0,0,35,29,dark,c,light); d.rectangle((1,7,34,7),fill=h(dark)); d.rectangle((5,10,30,26),fill=h('FFF6E4')); d.line((5,26,30,26),fill=h('E6D3B0')); d.rectangle((14,3,21,4),fill=h(light))
        paint(im,d); save(im,'box_'+name)
    def hands(im,d):
        for i,n in enumerate(('rock','paper','scissors')):
            s=P('hand_'+n); s=s.crop(s.getbbox()).resize((8,8),Image.NEAREST) if False else mini[n]; im.alpha_composite(s,(6+i*8,14))
    def four(im,d):
        d.rectangle((8,11,27,25),fill=h('4E8FA8'))
        for r in range(3):
            for c in range(4): d.rectangle((10+c*4+ (c>0)*0,13+r*4,12+c*4,15+r*4),fill=h({'0':'3B3040','1':'E05A68','2':'F2DFA8'}['0100'[c] if r==0 else '2120'[c] if r==1 else '1212'[c]]))
    def cups(im,d):
        for x in (6,14,22):
            up=3 if x==14 else 0
            d.polygon(((x+2,14-up),(x+5,14-up),(x+7,22-up),(x,22-up)),fill=h('E88679')); d.line((x,22-up,x+7,22-up),fill=h('B85B53')); d.line((x+1,19-up,x+6,19-up),fill=h('FFE3A6'))
        d.rectangle((16,22,19,24),fill=h('D8505E')); im.putpixel((17,21),h('6BAF5A')); im.putpixel((18,22),h('F6A3AB'))
    def memory(im,d):
        for x,y,f in ((7,12,1),(16,12,0),(25-1,12,1)):
            d.rectangle((x,y,x+6,y+11),fill=h('7E9FCB' if not f else 'FFFFFF')); d.rectangle((x,y,x+6,y+11),outline=h('56749E' if not f else 'C9AE82'))
            if f: d.rectangle((x+2,y+4,x+4,y+7),fill=h('F2BE4E')); im.putpixel((x+3,y+5),h('7A5236'))
            else: im.putpixel((x+3,y+5),h('DCE8F6')); im.putpixel((x+3,y+7),h('DCE8F6'))
    mini={'rock':art('''
........
..kkk...
.kgggk..
kgwgggk.
kgggggk.
.kkkkk..''',{'k':'6E6A78','g':'A9A6B4','w':'DAD8E2'}),'paper':art('''
.kkkkk..
.kwwwkk.
.kbbwwk.
.kwwwwk.
.kbbbwk.
.kkkkkk.''',{'k':'A3906E','w':'FFFFFF','b':'9DB6D6'}),'scissors':art('''
s....s..
.s..s...
..ss....
..rr....
.r..r...
r....r..''',{'s':'9AA7B4','r':'E05A68'})}
    lid('E88679','B85B53','F6AFA5','hands',hands); lid('7FB2C4','4E7F92','ABD2DF','four',four); lid('F2C464','BE9034','FFE3A0','cups',cups); lid('A996DA','7463AA','CBBDEE','memory',memory)

# ---------------- rock, paper, scissors: cards of 26 x 32
def hands():
    pics={'rock':('''
......kkkkk.....
....kkgggggkk...
...kggwwggggdk..
..kggwwggggggdk.
.kgggwgggggggddk
.kggggggggdgggdk
kggggggggggggddk
kggdgggggggggddk
kgggggggggggddk.
.kddgggggddddk..
..kkddddddkkk...
....kkkkkk......''',{'k':'5E5A68','g':'A9A6B4','w':'E2E0EA','d':'85818F'}),'paper':('''
..kkkkkkkkk...
..kwwwwwwwkk..
..kwwwwwwwkWk.
..kwbbbbwwkkkk
..kwwwwwwwwwwk
..kwbbbbbbbbwk
..kwwwwwwwwwwk
..kwbbbbbbbbwk
..kwwwwwwwwwwk
..kwbbbbbwwwwk
..kwwwwwwwwwwk
..kkkkkkkkkkkk''',{'k':'8F7F63','w':'FFFFFF','W':'E9DFC8','b':'9DB6D6'}),'scissors':('''
ss..........ss
sws........sWs
.sws......sWs.
..sws....sWs..
...sws..sWs...
....swssWs....
.....sssS.....
.....rkkr.....
...rrr..rrr...
..rr.rr.rr.rr.
..r...r.r...r.
..rr.rr.rr.rr.
...rrr...rrr..''',{'s':'7D8A98','w':'E3EAF1','W':'C3CED9','S':'7D8A98','r':'E05A68','k':'4A4652'})}
    def card(fill,edge): im,d=new(26,32); box(d,0,0,25,31,edge,fill,None,'E6D3B0' if fill=='FFF6E4' else None); return im,d
    for n,(a,p) in pics.items():
        im,d=card('FFF6E4','B98A5B'); s=art(a,p); im.alpha_composite(s,((26-s.width)//2,(31-s.height)//2)); save(im,'hand_'+n)
    im,d=card('7E9FCB','56749E'); d.rectangle((3,3,22,28),outline=h('A9C1E0')); q=art('''
.ww.
w..w
...w
..w.
.w..
....
.w..''',{'w':'FFF6E4'}); im.alpha_composite(q.resize((8,14),Image.NEAREST),(9,9)); save(im,'hand_back')
    im,d=new(4,16); d.rectangle((1,0,2,15),fill=h('C98F60')); d.line((2,0,2,15),fill=h('98643A')); save(im,'stick')

# ---------------- four in a row: 7 x 6 holes of 8, every 10
def four():
    im,d=new(76,66); d.rectangle((2,1,73,62),fill=h('3B3040')); save(im.crop((0,0,76,66)),'four_back')
    im,d=new(76,66); box(d,0,0,75,63,'356C82','4E8FA8','86BCD0','3F7D95')
    for r in range(6):
        for c in range(7):
            x,y=4+c*10,3+r*10; d.rectangle((x-1,y+1,x+8,y+6),fill=h('3F7D95')); d.rectangle((x+1,y-1,x+6,y+8),fill=h('3F7D95')); d.rectangle((x,y,x+7,y+7),fill=h('3F7D95'))
            d.rectangle((x+1,y,x+6,y+7),fill=(0,0,0,0)); d.rectangle((x,y+1,x+7,y+6),fill=(0,0,0,0))
    for x in (4,66): d.rectangle((x,64,x+5,65),fill=h('356C82'))
    save(im,'four_front')
    save(art('''
..rrrr..
.rwrrrr.
rwwrrrrR
rwrrrrrR
rrrrrrrR
rrrrrrRR
.rrrrRR.
..RRRR..''',{'r':'E05A68','R':'B73A4B','w':'FAB7BE'}),'berry')
    save(art('''
..kkkk..
.cckcck.
kcckcckk
kcckcckk
kcckcckk
kcckcckk
.cckcck.
..kkkk..'''.replace('kcckcckk','kckcckck').replace('.cckcck.','.ckcckc.'),{'k':'8A6A3C','c':'FBECC0'}),'seed')
    im,d=new(12,12); d.rectangle((1,0,10,11),fill=h('FFE27A')); d.rectangle((0,1,11,10),fill=h('FFE27A')); d.rectangle((2,2,9,9),fill=(0,0,0,0)); save(im,'four_ring')
    im,d=new(7,5); 
    for y in range(4): d.line((y,y,6-y,y),fill=h('FFE27A'))
    save(im,'arrow')
    # the coin: a berry side and a seed side
    for n in ('berry','seed'):
        im,d=new(14,14); d.ellipse((0,0,13,13),fill=h('B98A34')); d.ellipse((1,1,12,12),fill=h('F2C464')); d.ellipse((2,2,11,11),outline=h('FFE3A0')); im.alpha_composite(Image.open(OUT/(n+'.png')),(3,3)); save(im,'coin_'+n)
    im,d=new(4,14); d.rectangle((1,0,2,13),fill=h('B98A34')); d.rectangle((1,1,1,12),fill=h('F2C464')); save(im,'coin_side')

# ---------------- cups of 18 x 18, upside down
def cups():
    im,d=new(18,18)
    for y in range(17):
        a=4-y*4//17; d.line((a,y,17-a,y),fill=h('E88679')); d.line((a+1,y,a+2,y),fill=h('F6AFA5')); d.line((15-a,y,17-a,y),fill=h('CF6E63'))
    d.line((5,0,12,0),fill=h('F6AFA5')); 
    for y in (10,11,12): a=4-y*4//17; d.line((a,y,17-a,y),fill=h('FFE3A6' if y<12 else 'E0B766'))
    d.rectangle((0,16,17,17),fill=h('B85B53')); d.line((1,16,16,16),fill=h('F09A8E')); save(im,'cup')
    im,d=new(18,3); d.rectangle((1,0,16,1),fill=(60,30,20,70)); d.line((3,2,14,2),fill=(60,30,20,40)); save(im,'cup_shadow')

# ---------------- memory: cards of 14 x 15, pictures of 10 x 10
def memory():
    G={'g':'6BAF5A','G':'4C8A41','r':'E05A68','R':'B73A4B','w':'FFFFFF','k':'7A5236','K':'4A3428','y':'F2BE4E','Y':'D29A2E','o':'E89A4C','b':'6FA8CC','B':'3F6E8F','p':'B3A5E0','P':'7463AA','c':'FBECC0','s':'A9A6B4','S':'6E6A78','n':'DDA765','N':'A87440','m':'F5B8CC'}
    A={'seed':'..........\n...kkkk...\n..kckkck..\n.kckcckck.\n.kckcckck.\n.kckcckck.\n.kckcckck.\n..kckkck..\n...kkkk...\n..........',
 'berry':'.....gg...\n....gGg...\n..rrGrrr..\n.rwrrrrrr.\n.rwrrrrrR.\n.rrrrrrrR.\n.rrrrrrRR.\n..rrrrRR..\n...RRRR...\n..........',
 'apple':'.....k....\n....k.gg..\n..ggkgGg..\n.gggggggg.\n.gwgggggG.\n.gwgggggG.\n.ggggggGG.\n..gggggG..\n..gGggGG..\n..........',
 'biscuit':'..........\n...nnnn...\n..nnKnnn..\n.nnnnnnKn.\n.nKnnnnnN.\n.nnnnKnnN.\n.nnnnnnnN.\n..nKnnNN..\n...NNNN...\n..........',
 'sunflower':'...y..y...\n.y.yyyy.y.\n..yyyyyy..\n.yykKKkyy.\n.yyKkkKyy.\n.yyKkkKyy.\n.yykKKkyy.\n..yyyyyy..\n.y.yyyy.y.\n...y..y...',
 'corn':'....yy....\n...yYyy...\n...yyYy...\n...Yyyy...\n.g.yyYy.g.\n.ggyYyygg.\n.gGgyygGg.\n..gGggGg..\n...gGGg...\n....gg....',
 'heart':'..........\n..rr..rr..\n.rwrrrrrr.\n.rwrrrrrR.\n.rrrrrrrR.\n..rrrrrR..\n...rrrR...\n....rR....\n..........\n..........',
 'moon':'...yyy....\n..yyy.....\n.yyy......\n.yyY......\n.yyY......\n.yyyY...y.\n..yyyyyyY.\n...yyyyY..\n....YYY...\n..........',
 'star':'....yy....\n....yy....\n...yyyy...\nyyyyyyyyyy\n.yyyyyyyY.\n..yyyyyY..\n..yyyyyY..\n.yyyYYyyY.\n.yyY..YyY.\n..........',
 'mug':'...s..s...\n..s..s....\n..........\n.bbbbbbb..\n.bwbbbbbbb\n.bwbbbbB.b\n.bwbbbbBbb\n.bbbbbbB..\n..BBBBB...\n..........',
 'feather':'.......bb.\n.....bbwb.\n....bbwbB.\n...bbwbbB.\n...bwbbB..\n..bwbbBB..\n..wbbB....\n.wBB......\n.w........\nk.........',
 'bell':'....YY....\n...yyyy...\n..ywyyyY..\n..ywyyyY..\n..yyyyyY..\n..yyyyyY..\n.yyyyyyyY.\n.YYYYYYYY.\n....kk....\n..........',
 'ladybug':'..k....k..\n...kkkk...\n..kkkkkk..\n.rrrkkrrr.\n.rkrrkrkr.\n.rrrrkrrr.\n.rrkrkkrr.\n..rrrkrr..\n...rrkr...\n..........',
 'mushroom':'..........\n...rrrr...\n..rwwrrr..\n.rrwwrrwr.\n.rrrrrrrR.\n.RwrrwwRR.\n...cccc...\n...cccn...\n...cccn...\n....cc....'}
    for i,(n,a) in enumerate(A.items()):
        im,d=new(14,15); box(d,0,0,13,14,'B98A5B','FFF6E4',None,'E6D3B0'); im.alpha_composite(art('\n'.join(r for r in a.split('\n')),G) if len(a.split('\n')[0]) else None,(2,2)); save(im,f'card{i}')
    assert len(A)==14
    im,d=new(14,15); box(d,0,0,13,14,'56749E','7E9FCB','A9C1E0'); d.rectangle((3,3,10,11),outline=h('A9C1E0'))
    for x,y in ((6,6),(7,6),(6,7),(7,7),(6,8),(7,8)): im.putpixel((x,y),h('DCE8F6'))
    save(im,'card_back')
    for c,r in ((4,3),(6,3),(6,4),(7,4)):
        w,hh=c*16+4,r*16+3; im,d=new(w,hh); box(d,0,0,w-1,hh-1,'98643A','D9A877','EBC79D','B97F50')
        for x in range(5,w-4,7): im.putpixel((x,3+(x*5)%(hh-6)),h('C4915F'))
        save(im,f'mat_{c}x{r}')

scenes(); hands(); four(); cups(); memory(); boxes()
if len(sys.argv)>1:
    P=lambda n:Image.open(OUT/(n+'.png')); s=Image.new('RGBA',(W*2+6,H*3+12),h('FFFFFF'))
    b=Image.open(OUT.parent/'birds'/'riko.png').crop((0,0,13,24)); f=Image.open(OUT.parent/'birds'/'friend.png').crop((0,0,13,24)) if (OUT.parent/'birds'/'friend.png').exists() else b
    a=P('play_shelf'); [a.alpha_composite(P('box_'+n),(14+i*44,32)) for i,n in enumerate(('hands','four','cups','memory'))]; a.alpha_composite(b,(20,10)); s.paste(a,(0,0))
    a=P('play_table'); a.alpha_composite(P('four_back'),(60,10)); 
    for c,r,n in ((3,0,'berry'),(3,1,'seed'),(2,0,'seed'),(4,0,'berry'),(4,1,'berry'),(5,0,'seed')): a.alpha_composite(P(n),(64+c*10,13+(5-r)*10))
    a.alpha_composite(P('four_front'),(60,10)); a.alpha_composite(b.transpose(0),(160,54)); a.alpha_composite(f.transpose(0),(24,54)); s.paste(a,(W+6,0))
    a=P('play_table'); [a.alpha_composite(P('hand_'+n),(53+i*32,42)) for i,n in enumerate(('rock','paper','scissors'))]; a.alpha_composite(P('hand_back'),(152,12)); a.alpha_composite(P('stick'),(163,44)); a.alpha_composite(b,(160,54)); s.paste(a,(0,H+6))
    a=P('play_table')
    for i in range(4): a.alpha_composite(P('cup_shadow'),(50+i*26,76)); a.alpha_composite(P('cup'),(50+i*26,60-(i==2)*12))
    a.alpha_composite(P('berry'),(107,69)); a.alpha_composite(P('coin_berry'),(20,20)); a.alpha_composite(P('coin_seed'),(38,20)); a.alpha_composite(P('coin_side'),(56,20)); s.paste(a,(W+6,H+6))
    a=P('play_table'); a.alpha_composite(P('mat_7x4'),(40,9)); [a.alpha_composite(P(f'card{i}') if i<14 else P('card_back'),(43+i%7*16,11+i//7*16)) for i in range(28)]; a.alpha_composite(b,(168,54)); s.paste(a,(0,2*H+12))
    a=a.copy(); a.alpha_composite(P('play_evening')); s.paste(a,(W+6,2*H+12)); s.resize((s.width*3,s.height*3),Image.NEAREST).save(sys.argv[1])
