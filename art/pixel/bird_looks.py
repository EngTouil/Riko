"""The clothes from the shop: hats and glasses for Riko and his friend, drawn on the head in every pose.
A hat is a small grid per view. `side` looks left like the bird, `front` is for heads turned to you, `rear` for heads seen
from behind (front, if missing). `back` and `wind` are how it sits when the crest bends (front of the head low, in flight).
ox: first column, counted from the head's left edge. base: the head's row where the last line of the hat sits."""
C={
 # beanie
 'r':(214,74,82),'R':(178,54,68),'c':(250,240,222),'k':(226,208,184),'e':(150,42,62),'i':(128,34,54),
 # cap, wizard
 'b':(66,128,206),'B':(46,96,166),'v':(38,76,136),
 'p':(116,82,186),'P':(88,58,150),'y':(255,216,92),'Y':(232,176,48),
 # straw
 's':(246,214,132),'S':(222,180,92),'t':(196,150,68),
 # graduation, sunglasses
 'g':(58,60,78),'G':(40,42,58),'q':(96,100,124),
 # flowers, bow, beret
 'f':(250,134,164),'F':(222,96,132),'w':(255,253,244),'l':(104,176,88),'L':(74,142,66),
 'a':(176,112,204),'A':(142,82,172),'x':(212,62,80),'X':(168,42,66),'h':(255,190,208),
 # sun hat, tiara
 'm':(206,186,242),'M':(172,150,218),'z':(250,206,96),'Z':(224,168,60),'d':(92,196,232),
}
HATS={
'beanie':dict(crest=False,side=dict(ox=1,base=1,stand=["...ck..","..rrrr.",".rrrRrR","eieieie"],back=[".......","..rrrck",".rrrRrk","eieieie"],wind=[".......","..rrrrc",".rrrRrk","eieieie"]),
    front=dict(ox=0,base=1,stand=["...ck...","..rrrr..",".rrRrrR.","eieieiei"],back=["........","..rckr..",".rrRrrR.","eieieiei"])),
'cap':dict(crest=False,side=dict(ox=-1,base=1,stand=["...wbbb..","..bwbbbB.","vvvbbbbBB"]),
    front=dict(ox=0,base=2,stand=["..bbbb..",".bbwwbb.","bbbwwbbB",".vvvvvv."]),
    rear=dict(ox=0,base=1,stand=["..bbbb..",".bbbbbB.","bbBBBBbB"])),
'straw':dict(crest=False,side=dict(ox=-1,base=1,stand=["...ssss..","..sSssSs.","..rrrrRR.","sssSssSsSt"],wind=["....ssss.","..sSssSs.","..rrrrRR.","sssSssSsSt"]),
    front=dict(ox=-1,base=1,stand=["...ssss...","..sSssSs..","..rrrrRR..","ssSsssSssS"])),
'grad':dict(crest=False,side=dict(ox=-1,base=1,stand=["..qggggG..","ggggggggGY","..gggGG..y","..gggGG..y"],back=["..qggggG..","ggggggggGY","..gggGG.y.","..gggGG.y."],wind=["..qggggG..","ggggggggGYy","..gggGG...y","..gggGG...."]),
    front=dict(ox=-1,base=1,stand=["...qggG...","ggggggggGY","..ggggGG.y","..ggggGG.y"])),
'wizard':dict(crest=False,side=dict(ox=-1,base=1,stand=["......pP.","....ppP..","...pypP..","...pppPP.","..yyyyyY.","pppppPPPPP"],back=[".......pP","....pppP.","...pypP..","...pppPP.","..yyyyyY.","pppppPPPPP"],wind=[".........","....pppPP","...pypPP.","..ppppPP.","..yyyyyY.","pppppPPPPP"]),
    front=dict(ox=-1,base=1,stand=[".....pP...","....pP....","...pypP...","...pppPP..","..yyyyyY..","ppppppPPPP"])),
'crown':dict(crest=True,side=dict(ox=1,base=1,stand=["y..y..y","yyYyyYy","YrYdYrY"]),
    front=dict(ox=0,base=1,stand=["y..yy..y","yyYyyYyy","YrYddYrY"])),
'flower':dict(crest=True,side=dict(ox=4,base=2,stand=[".ff.","fyyf","fyyf",".ffl"]),front=dict(ox=5,base=2,stand=[".ff.","fyyf","fyyf","lff."]),rear=dict(ox=-1,base=2,stand=[".ff.","fyyf","fyyf",".ffl"])),
'bow':dict(crest=True,side=dict(ox=3,base=0,stand=["ff.ff","fFrFf","ff.ff"]),front=dict(ox=1,base=0,stand=["ff..ff","fFrrFf","ff..ff"])),
'beret':dict(crest=False,side=dict(ox=1,base=1,stand=["....X...","..xxxxx.",".xxxxxxX","..XXXXX."]),
    front=dict(ox=0,base=1,stand=["....X...",".xxxxxx.","xxxxxxxX",".XXXXXX."])),
'sunhat':dict(crest=False,side=dict(ox=-2,base=1,stand=["....mmmm...","...mmmmmM..","...ffffFF..",".mmmmmmmMMf","mmmMMMMMM.F"]),
    front=dict(ox=-2,base=1,stand=["....mmmm....","...mmmmmM...","...ffffFF...",".mmmmmmmMMM.","mmmMMMMMMMMf"])),
'flowercrown':dict(crest=True,side=dict(ox=1,base=1,stand=[".f.w.a.","fyfwyaya","lfLlwLal"]),
    front=dict(ox=-1,base=1,stand=[".f..w..a.","fyfwywaya","lfLlwLlaL"])),
'tiara':dict(crest=True,side=dict(ox=1,base=1,stand=["..z....","z.dz.z.","zzzZzZZ"]),
    front=dict(ox=0,base=1,stand=["...zz...","z.zddz.z","zzzZZzzZ"])),
}
FOR={'up':'stand','rest':'stand','dip':'back','low':'back','flat':'back','wind':'wind','wind2':'wind'}
LOW={'up':0,'down':1}       # heads that look up or down carry the hat a little higher or lower
# glasses: around every eye you can see. o: rim, *: glass (over the eye), arm: colour of the arm to the back of the head
GLASSES={
'round':dict(rim=(40,120,132),glass=None,shine=(206,238,244),round=True),
'sun':dict(rim=(34,34,46),glass=(52,54,76),shine=(140,160,200)),
'rose':dict(rim=(236,96,146),glass=None,shine=(255,226,238),tip=True),
'heart':dict(rim=(240,70,110),glass=(196,40,82),shine=(255,206,220),heart=True),
}
OF={'riko':['beanie','cap','round','straw','sun','grad','wizard','crown'],'friend':['flower','bow','rose','beret','heart','sunhat','flowercrown','tiara']}

def hat(im,look,x0,y0,head,crest,flip,hw):
    h=HATS[look]; view=h['side'] if head in ('L','up','down','open') else h.get('rear',h['front']) if head=='back' else h['front']
    rows=view.get(FOR[crest],view['stand']); lift=1 if crest=='up' else 0
    W,H=im.size
    for dy,r in enumerate(rows):
        for dx,ch in enumerate(r):
            if ch=='.': continue
            cx=view['ox']+dx; xx=x0+(hw-1-cx if flip else cx); yy=y0+view['base']+LOW.get(head,0)-lift+dy-len(rows)+1
            if 0<=xx<W and 0<=yy<H: im.putpixel((xx,yy),C[ch]+(255,))

def glasses(im,look,x0,y0,head,eyes,eye,flip,hw):
    g=GLASSES[look]; W,H=im.size
    def put(cx,cy,c):
        xx=x0+(hw-1-cx if flip else cx); yy=y0+cy
        if 0<=xx<W and 0<=yy<H: im.putpixel((xx,yy),c+(255,))
    side=head in ('L','up','down','open')
    if side:
        ex,ey=eyes[0]
        for cx in range(ex+(3 if g.get('round') else 2),7): put(cx,ey-1,g['glass'] if g.get('heart') else g['rim'])           # the arm
    elif len(eyes)==2:
        for cx in range(eyes[0][0]+2,eyes[1][0]-1):
            if not g.get('round'): put(cx,eyes[0][1],g['rim'])
    for i,(ex,ey) in enumerate(eyes):
        if g.get('heart'):
            # from the side one big heart, from the front two small ones
            rows=["hh.hh","hshhh",".hhhD","..D.."] if side else ["hsh","hhD",".D."]; left,top=(ex-1,ey-2) if side else (ex-1,ey-1)
            for dy,r in enumerate(rows):
                for dx,ch in enumerate(r):
                    if ch!='.': put(left+dx,top+dy,{'h':g['rim'],'s':g['shine'],'D':g['glass']}[ch])
            continue
        if g.get('round'):
            # big round lenses, a little too big for him; the eye stays visible inside
            step=-1 if not side and i else 1
            for dx in range(-1,3):
                for dy in range(-2,2):
                    corner=dx in (-1,2) and dy in (-2,1); edge=dx in (-1,2) or dy in (-2,1)
                    if corner: continue
                    if edge: put(ex+dx*step,ey+dy,g['rim'])
                    elif (dx,dy)!=(0,0) and not (eye==2 and side): put(ex+dx*step,ey+dy,g['shine'])
            continue
        big=1 if eye==2 and side else 0
        for dx in range(-1,2+big):
            for dy in range(-1,2+big):
                edge=dx in (-1,1+big) or dy in (-1,1+big)
                if edge and not (dx in (-1,1+big) and dy==1+big): put(ex+dx,ey+dy,g['rim'])
        if g['glass']:
            for dx in range(0,1+big):
                for dy in range(0,1+big): put(ex+dx,ey+dy,g['glass'])
            put(ex-1,ey,g['glass']); put(ex+1,ey,g['glass']); put(ex,ey+1,g['glass']); put(ex,ey,g['shine'])
        if g.get('tip'): put(ex+(2 if side or i else -2),ey-2,g['rim'])
