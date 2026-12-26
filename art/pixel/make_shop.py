"""The little shop -> assets/shop, and the wardrobe for Riko's room -> assets/room.  Run: python make_shop.py (needs Pillow)
1 pixel per pixel; the app shows it 4 times bigger. The shop is 85 x 92."""
from pathlib import Path
from PIL import Image, ImageDraw
A=Path(__file__).resolve().parents[2]/'assets'; OUT=A/'shop'; OUT.mkdir(parents=True,exist_ok=True)
W,H=85,92; FLOOR=74; TOP=64            # the floor starts here; the top of the counter
h=lambda s:tuple(int(s[i:i+2],16) for i in (0,2,4))+(255,)
def new(w,hh): im=Image.new('RGBA',(w,hh)); return im,ImageDraw.Draw(im)
def box(d,x0,y0,x1,y1,edge,fill,top=None,low=None):
    d.rectangle((x0+1,y0,x1-1,y1),fill=h(edge)); d.rectangle((x0,y0+1,x1,y1-1),fill=h(edge)); d.rectangle((x0+1,y0+1,x1-1,y1-1),fill=h(fill))
    if top: d.line((x0+1,y0+1,x1-1,y0+1),fill=h(top))
    if low: d.line((x0+1,y1-1,x1-1,y1-1),fill=h(low))
def back():
    im,d=new(W,H); d.rectangle((0,0,W,FLOOR),fill=h('F5E0D6'))
    for x in range(0,W,10): d.rectangle((x,0,x+4,FLOOR),fill=h('F1D7CB'))
    for y in range(20,FLOOR-14,12):
        for i,x in enumerate(range(2,W,10)):
            yy=y+(6 if i%2 else 0); im.putpixel((x,yy),h('E3B9A8')); 
            for a,b in ((-1,1),(1,1)): 
                if 0<=x+a<W: im.putpixel((x+a,yy+b),h('E3B9A8'))
    # wood along the bottom of the wall
    d.rectangle((0,FLOOR-9,W,FLOOR-1),fill=h('DDB38A')); d.line((0,FLOOR-10,W,FLOOR-10),fill=h('C08F62')); d.line((0,FLOOR-9,W,FLOOR-9),fill=h('EBCBA6')); d.line((0,FLOOR-1,W,FLOOR-1),fill=h('A87449'))
    # floor
    for y in range(FLOOR,H): d.line((0,y,W,y),fill=h(('CF9A66','C9925D','D3A06C','C58D59')[(y-FLOOR)//4%4]))
    for r,y in enumerate(range(FLOOR,H,4)):
        d.line((0,y,W,y),fill=h('B67F4E'))
        for x in range((r*17)%30,W,30): d.line((x,y,x,min(H-1,y+3)),fill=h('B67F4E'))
    # two shelves with hat boxes behind the counter
    for y in (33,48):
        d.rectangle((46,y,82,y+1),fill=h('C08552')); d.line((46,y+2,82,y+2),fill=h('98643A')); d.point((49,y+3),fill=h('98643A')); d.point((79,y+3),fill=h('98643A'))
    def hatbox(x,y,w,t,c,dark,lid): box(d,x,y-t+1,x+w-1,y,dark,c); d.rectangle((x-1,y-t,x+w,y-t+1),fill=h(lid)); d.line((x+w//2,y-t+2,x+w//2,y-1),fill=h(lid))
    hatbox(48,32,9,6,'8FB9D9','6A95B8','F7EFE0'); hatbox(60,32,7,8,'E9A0A6','C97A82','F7EFE0'); hatbox(71,32,10,5,'B6CF93','8DAA6A','F7EFE0')
    hatbox(48,47,7,7,'F0C97A','CDA04F','F7EFE0'); hatbox(74,47,7,6,'C3A6DD','9B7DBB','F7EFE0')
    # mirror on the left wall
    d.ellipse((4,42,16,66),fill=h('B98A34')); d.ellipse((5,43,15,65),fill=h('E2B65C')); d.ellipse((6,44,14,64),fill=h('CFE6EF')); d.line((8,51,11,48),fill=h('F4FBFD')); d.line((8,54,13,49),fill=h('F4FBFD'))
    # the striped roof over it all
    for x in range(W):
        i=(x+1)//8; edge=(x+1)%8; red=i%2==0; t=12 if edge in (0,7) else 13 if edge in (1,6) else 14
        d.line((x,0,x,t),fill=h('E27D74' if red else 'FFF4E2')); d.line((x,t-1,x,t),fill=h('C9625C' if red else 'E9D5B8')); d.line((x,0,x,1),fill=h('C9625C' if red else 'E9D5B8'))
    im.save(OUT/'shop_back.png')
def counter():
    im,d=new(43,28)              # stands at x 42, y TOP
    d.rectangle((2,4,42,27),fill=h('B97F50')); d.line((2,4,42,4),fill=h('8A5C3A')); d.line((2,4,2,27),fill=h('8A5C3A'))
    for x in (6,19,32): box(d,x,8,x+10,23,'A56F44','C48C5B','D6A273')
    d.rectangle((0,0,42,3),fill=h('DDAA7A')); d.line((0,0,42,0),fill=h('F3CFA2')); d.line((0,3,42,3),fill=h('98643A')); d.line((2,27,42,27),fill=h('8A5C3A'))
    im.save(OUT/'shop_counter.png')
def till():
    im,d=new(11,9); box(d,1,3,10,8,'4F7F78','6FA39B','8DBDB5'); box(d,0,0,6,4,'4F7F78','CFE9D8'); d.point((2,2),fill=h('4F7F78')); d.point((4,2),fill=h('4F7F78'))
    for x in (5,7,9): d.point((x-0,6),fill=h('FFF4E2'))
    im.save(OUT/'shop_till.png')
def stand():
    im,d=new(32,9); d.ellipse((0,2,31,8),fill=h('B8655F')); d.ellipse((0,1,31,7),fill=h('D98C86')); d.ellipse((2,0,29,5),fill=h('F0B7AC')); d.ellipse((5,1,26,4),fill=h('F7D9CF')); im.save(OUT/'shop_stand.png')
def evening():
    im=Image.new('RGBA',(W,H)); p=im.load()
    for y in range(H):
        for x in range(W):
            r=min(1,(((x-42)/58)**2+((y-46)/76)**2)**.5); p[x,y]=(32,22,20,int(max(0,r-.25)*12)*15)
    im.save(OUT/'shop_evening.png')
def wardrobe():
    im,d=new(17,29)
    box(d,1,3,15,26,'8A5C3A','C98F60','E0AE80'); d.rectangle((0,1,16,3),fill=h('DDAA7A')); d.line((0,3,16,3),fill=h('98643A')); d.line((1,0,15,0),fill=h('EBC398')); d.line((0,1,16,1),fill=h('EBC398'))
    for x in (3,9): box(d,x,6,x+4,22,'A8734A','D49E70','E6BB90')
    d.line((8,5,8,25),fill=h('8A5C3A')); d.point((7,14),fill=h('F2D24E')); d.point((9,14),fill=h('F2D24E'))
    d.line((2,27,2,28),fill=h('7C5030')); d.line((14,27,14,28),fill=h('7C5030'))
    for x,y in ((5,9),(11,9)):             # a small heart cut out of each door
        for a,b in ((-1,0),(1,0),(0,1),(-0,1)): d.point((x+a,y+b),fill=h('8A5C3A'))
    im.save(A/'room'/'wardrobe.png')
back(); counter(); till(); stand(); evening(); wardrobe()
if __name__=='__main__':
    import sys
    if len(sys.argv)>1:
        import json; P=lambda n:Image.open(OUT/(n+'.png'))
        def bird(l,pre,x,y,flip,S):
            m=json.load(open(A/'looks'/f'look_{l}.json'))['animations'][pre+'idle_'+l]; b=Image.open(A/'looks'/m['sheet']).crop((0,m['sheet_y'],m['frame_width'],m['sheet_y']+m['frame_height'])); ax=m['anchor_x']
            if flip: b=b.transpose(0); ax=m['frame_width']-ax
            S.alpha_composite(b,(x-ax,y-m['anchor_y']))
        S=P('shop_back'); bird('beret','friend_',60,71,False,S); S.alpha_composite(P('shop_counter'),(42,TOP)); S.alpha_composite(P('shop_till'),(72,TOP-8)); S.alpha_composite(P('shop_stand'),(12,79)); bird('wizard','',28,82,False,S)
        R=Image.open(A/'room'/'room.png').copy(); R.alpha_composite(Image.open(A/'room'/'wardrobe.png'),(152,39))
        O=Image.new('RGBA',(85*6+20+196*4,92*6),(255,255,255,255)); O.paste(S.resize((85*6,92*6),0),(0,0)); r=R.resize((196*4,74*4),0); O.alpha_composite(r,(85*6+20,0)); O.save(sys.argv[1])
