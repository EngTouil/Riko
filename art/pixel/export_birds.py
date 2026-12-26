"""Writes assets/birds: one picture per bird (day, night and with a party hat) with every frame, and birds.json for the app.
Also assets/looks: the same for every hat and pair of glasses from the shop (one picture and one .json each, so the app
only loads what a bird wears), and busts.png, the small pictures for the shop.
Run:  python export_birds.py      (needs Pillow; 'python export_birds.py looks' makes only the clothes)"""
import json,sys
from pathlib import Path
import bird_rig as rig, bird_clips as bc, bird_looks as looks
from bird_clips import *
OUT=Path(__file__).resolve().parents[2]/'assets'/'birds'
LOOKS=OUT.parent/'looks'

def loop(n=30,ms=80,**o): return [P(ms,**{**rest(i),**({k:v for k,v in o.items()})}) for i in range(n)]
def shift(clip,sh): return [(dict(k,sh=k.get('sh',0)+sh),ms,dx,dy) for k,ms,dx,dy in clip]
def still(clip): return [(k,ms,0,0) for k,ms,_,_ in clip]
FLY=5            # how far the air poses are lowered, so the bird flies where its feet will land

def clips():
    A={}
    # ---- sitting: one breathing loop per direction Riko can look
    A['idle']=loop(); A['idle_up']=loop(head='up'); A['idle_down']=loop(head='down')
    A['idle_q']=loop(head='q')
    A['idle_qb']=loop(head='q',flip_head=True); A['idle_back']=loop(head='L',flip_head=True)
    # ---- tiny acts
    B=lambda e:P(70,eye=e)
    A['blink']=[B(.5),B(0),B(.5),P(80)]
    A['blink2']=[B(.5),B(0),B(.5),P(120),B(.5),B(0),B(.5),P(80)]
    A['glance_up']=[P(80,head='up',crest='dip')]+[P(80,head='up',crest='up')]*3+[P(80,head='up')]*8+[P(80,head='up',eye=0)]*2+[P(80,head='up')]*4+[P(80,crest='dip'),P(80)]
    A['head_tilt']=[P(80,hx=-1,hy=1,crest='dip')]+[P(80,hx=-1,hy=1,crest='up')]*8+[P(80,crest='dip'),P(80)]
    # ---- bigger acts
    full=idle(); i0=next(i for i,(k,*_) in enumerate(full) if k.get('head')=='front'); i1=next(i for i in range(i0+5,len(full)) if full[i][0].get('head')=='front')
    A['preen_self']=[P(80,head='q')]+full[i0:i1]+[P(80,head='front',wing='loose'),P(80,head='q'),P(80)]
    A['shake']=shake(); A['scratch']=scratch(); A['stretch']=stretch(); A['yawn']=yawn(); A['peck']=peck()
    # ---- sleeping
    sl=sleep_(); A['fall_asleep']=sl[:-60]
    z=[]
    for i in range(30):
        b=i<15; f=[('zz' if i<7 else 'z',HX+3+(i//6)%2+i//9,HY+7-i//3)] if i<26 else None
        z.append(P(90,**TUCK,y=0 if b else 1,hy=3,hx=1,fx=f,tail=0 if b else -6))
    A['sleep']=z; A['wake']=wake()[:-8]; A['startled']=startled()[8:-8]
    # ---- petting: three stages, softer and fluffier
    pt=pet(); A['pet']=pt[5:5+16]; A['pet2']=pt[5+24:5+40]
    h=[]
    for i in range(32):
        k=dict(pt[5+38+i%16][0]); s=i%16; f=[('heart',HX-8+(s//4%2),HY+8-s//2)]
        if s>5: f.append(('heart',HX+6-(s//4%2),HY+12-s//2))
        k['fx']=f; k['puff']=1; k['crest']='flat'; h.append((k,80,0,0))
    A['pet3']=h[:16]
    # ---- turning, walking
    t=turnclip(); A['turn']=still(t[8:26])
    A['walk']=still(walk(1))
    A['hop']=[P(60,y=1,crest='dip',tail=-14),P(60,y=-1,sh=-1,crest='rest',wing='loose',feet=((7,0),(10,0))),P(60,sh=-3,y=-1,crest='up',wing='small',wa=-14,feet=((7,0),(10,0))),P(60,sh=-3,crest='up',wing='small',wa=-4),P(60,sh=-1,crest='low',wing='loose'),P(60,y=1,crest='low',tail=-12),P(80,crest='dip')]
    # ---- in the air
    A['fly']=shift([P(50,**k) for k in flap()],FLY)
    A['glide']=shift([P(60,**glide(i)) for i in range(6)],FLY)
    A['cruise']=shift([P(50,**{**k,'pitch':5}) for k in flap()*2]+[P(60,**glide(i)) for i in range(12)],FLY)
    bank=dict(fly=1,pitch=20,wing='open',wa=-60,far=-80,y=-1,crest='wind2')          # always seen from the side
    A['air_turn']=shift([P(60,**bank),P(60,mirror=1,**bank)],FLY)
    tk=takeoff(); c0=next(i for i,(k,ms,*_) in enumerate(tk) if ms==60)
    push=still(tk[c0+4:c0+10]); 
    A['takeoff']=[P(80,head='up',crest='dip'),P(80,head='up',crest='up'),P(80,head='up',crest='up'),P(80,head='up',crest='up')]+still(tk[c0:c0+4])+[(dict(k,sh=s),ms,0,0) for (k,ms,_,_),s in zip(push,(0,0,2,2,3,4))]
    A['land']=shift(still(brake()),5)
    ld=land(); A['touchdown']=still(ld[-18:-10]); A['touchdown'][0]=(dict(A['touchdown'][0][0],sh=2),60,0,0); st=stumble(); n=len(approach())+len(brake()); A['stumble']=still(st[n:-6]); A['stumble'][0]=(dict(A['stumble'][0][0],sh=2),60,0,0)
    # ---- in your hand
    # held_<swing>: hanging still, held_flap / held_up / held_down: moved fast, up or down.
    # The body and legs swing from the neck while the head stays level. 0..8: 4 = straight down, 8 = far behind
    def hang(sw,ms,frames):
        ang=13*(sw-4); t0,t=6,6-ang; n0,n=rig.turn((-3,-8),t0),rig.turn((-3,-8),t); o=[]
        for f in frames:
            f=dict(f); legs=f.pop('legs'); dy=f.pop('dy',0); wa=f.pop('wa',0)
            o.append(P(ms,**{**dict(sh=7,crest='rest'),**f,'x':round(n0[0]-n[0]),'y':-9+dy+round(n0[1]-n[1]),'tilt':t,'wa':wa-ang//3,'feet':None,'dangle':tuple((ang+a,l) for a,l in legs)}))
        return o
    kick=((0,0),(16,-8),(26,-18),(14,-10),(0,4),(-12,16),(-20,26),(-8,14))              # little legs pedalling in the air
    calm=[dict(legs=((a,6),(b,6)),wing='loose' if i%4<3 else 'small',wa=(0,4,0,-14)[i%4],tail=(6,10,6,2)[i%4],crest=('rest','dip')[i//4],eye=0 if i==5 else 1) for i,(a,b) in enumerate(kick)]
    flapw=[dict(legs=((-10+20*(i%2),6),(10-20*(i%2),6)),wing='open',wa=(-95,-40,30,-20)[i],tail=(16,8)[i%2],crest=('up','wind')[i%2]) for i in range(4)]
    up=[dict(legs=((4,7),(-2,7)),wing='open',wa=62+8*i,tail=18,crest=('flat','low')[i],eye=.5,hy=1) for i in range(2)]          # pulled up: wings pressed down
    down=[dict(legs=((-30-8*i,5),(24+8*i,5)),wing='open',wa=-88-10*i,tail=-4,crest='up',eye=2,hy=-1) for i in range(2)]      # dropping: wings up, big eyes
    for sw in range(9):
        A['held_%d'%sw]=hang(sw,90,calm); A['held_flap_%d'%sw]=hang(sw,50,flapw)
        A['held_up_%d'%sw]=hang(sw,70,up); A['held_down_%d'%sw]=hang(sw,70,down)
    # let go: a small surprised flutter, then it flies
    A['release']=shift([P(70,fly=1,pitch=16,wing='open',wa=-88,far=-100,y=-1,crest='up',feet=2),P(60,fly=1,pitch=18,wing='open',wa=-20,far=-40,y=1,crest='dip',feet=2),P(60,fly=1,pitch=16,wing='open',wa=60,y=1,crest='wind',feet=1)],FLY)
    A['carry']=[P(ms,**{**k,'pitch':4,'y':k['y'],'feet':4-k['y'],'straight':1,'sh':4}) for k,ms,_,_ in [P(50,**q) for q in flap()]]
    # ---- dancing
    A['dance']=[(k,80,a,b) for k,_,a,b in d_bob()]; A['dance_fast']=[(k,55,a,b) for k,_,a,b in d_bob()]
    A['dance_step']=d_step(); A['dance_spin']=d_spin(); A['dance_wave']=d_wave(); A['dance_sway']=d_sway(); A['dance_jump']=d_jump()
    # ---- reactions
    A['giggle']=c_giggle(); A['click_spin']=c_spin(); A['click_puff']=c_puff(); A['click_bow']=c_bow(); A['dizzy']=[P(80,head='q',tilt=(0,8,12,8,0,-8,-12,-8)[i%8],hx=(0,1,2,1,0,-1,-2,-1)[i%8],hy=(0,0,1,1,0,0,1,1)[i%8],y=1,eye=.5 if i%6 else 0,crest=('low','flat')[i//2%2],wing='loose',tail=(0,-8,-12,-8,0,8,12,8)[i%8],fx=[('spark',HX-6+(0,3,6,8,6,3)[i%6],HY+(3,1,2,4,6,5)[i%6])]) for i in range(24)]+[P(80,eye=0,crest='dip'),P(60,x=1,eye=0),P(60,x=-1,eye=0),P(60,x=1,eye=0),P(80,crest='up'),P(80)]; A['sing']=sing(False); A['sing_show']=sing(True)
    bo=bored(); q0=next(i for i,(k,*_) in enumerate(bo) if k.get('head')=='q' and k.get('flip_head')); A['bored_pebble']=bo[6:q0-2]; A['bored_tail']=bo[q0:-9]
    A['tired']=tired()
    A['droopy']=[P(90,y=1,hy=1+(i//12%2),eye=0,crest='flat',wing='loose',tail=-6) for i in range(24)]*2+[P(90,y=1,hy=1,eye=.5,crest='low',wing='loose',tail=-6)]*3+[P(90,y=1,hy=1,crest='low',wing='loose',tail=-6)]*5
    A['huff']=[P(90,puff=1,crest='flat',eye=.5,y=(i//6%2),wing='loose',fx=[('bang',CX+6,HY+3)] if i<8 else None,tail=(8,-6)[i//3%2]) for i in range(24)]
    A['sulk']=[P(90,y=1,hy=1,head='down' if i>9 else 'L',eye=.5 if i%18 not in(8,9) else 0,crest='flat',wing='loose',tail=-8) for i in range(30)]+[P(90,y=0,hy=0,eye=.5,crest='low',tail=-4)]*4+[P(90,y=2,hy=1,head='down',eye=0,crest='flat',wing='loose',tail=-10)]*6
    A['stare']=[P(80,eye=2,crest='up',hx=-1) for i in range(18)]+[P(80,eye=0,crest='up',hx=-1)]*2+[P(80,eye=2,crest='up',hx=-1,hy=1)]*10+[P(80,eye=0,crest='up',hx=-1)]*1
    kn=[P(60,tilt=-6,crest='up',hx=1),P(60,tilt=-12,crest='dip',hx=-1),P(80,tilt=-16,crest='low',hx=-2,fx=[('tap',CX-17,GROUND-15)]),P(60,tilt=-8,crest='dip')]
    A['tap']=[P(80,crest='up')]*3+kn*3+[P(80,head='q',crest='up')]*8+[P(80,crest='dip'),P(80)]
    def desk(i,tap,glow,**o): return P(o.pop('ms',80),glasses=1,fx=[('lap2' if glow else 'lap',CX-9,GROUND-5)]+([('keyL',CX-(5 if tap==1 else 6),GROUND-2)] if tap else []),**{**dict(crest='rest',hy=0),**o})
    foc=[]; pat=[1,0,2,0,1,2,0,1,0,2,1,0]
    for i in range(36): foc.append(desk(i,pat[i%12],(i//5)%3==1,hy=1 if i%12 in(0,4,7) else 0,crest='dip' if i%12 in(1,8) else 'rest',eye=0 if i in(20,21) else 1))
    foc+=[desk(i,0,0,head='L',hy=0) for i in range(3)]+[desk(0,0,1,eye=0)]+[desk(0,0,0)]*6+[desk(0,0,0,crest='up')]*3
    A['focus']=foc
    def book(i,turning=False,**o): return P(o.pop('ms',90),glasses=1,fx=[('book2' if turning else 'book',CX-10,GROUND-4)],**{**dict(crest='rest',hy=1),**o})
    A['read']=[book(i,hx=-(i//8%2),crest='dip' if i%20>17 else 'rest',eye=0 if i in(13,14,31) else 1,y=0 if i%24<12 else 1) for i in range(40)]+[book(0,True),book(0,True,hy=0)]+[book(i,hx=-(i//8%2)) for i in range(22)]+[book(0,head='up',crest='up',hy=0)]*8+[book(0,eye=0)]+[book(0)]*4
    # a warm cup of tea: it stands in front of him, he picks it up, sips with his eyes closed, sighs happily
    def cup(i,up=0,steam=True,**o):
        x,y=(CX-11,GROUND-3) if up==0 else (CX-12,GROUND-10) if up==1 else (CX-11,HY+11)
        return P(o.pop('ms',100),fx=[('cupup' if up==2 else 'cup',x,y)]+([('steam' if i//3%2 else 'steam2',x+1,y-4)] if steam and up<2 else []),**{**dict(crest='rest'),**o})
    sip=[cup(0,0,hy=1,crest='dip')]+[cup(1,1,wing='small',wa=-20)]+[cup(i,2,hy=-1 if i%4<2 else 0,eye=0,crest='low',wing='small',wa=-20) for i in range(10)]+[cup(2,1,wing='small',wa=-20,eye=0,crest='dip')]
    A['tea']=[cup(i,y=0 if i<9 else 1) for i in range(18)]+sip+[cup(i,eye=0,crest='low',puff=1) for i in range(9)]+[cup(i,eye=0 if i==12 else 1,y=0 if i%18<9 else 1) for i in range(20)]+sip+[cup(i,head='up' if i<12 else 'L',crest='rest') for i in range(18)]
    lean=lambda t,**o:P(80,tilt=-t,**o)
    A['preen']=[P(80)]*2+[lean(8,crest='dip')]+([lean(16,head='L',hx=-1,eye=0,crest='low'),lean(16,hx=-2,hy=1,eye=0,crest='low'),lean(16,hx=-1,eye=0,crest='dip'),lean(18,hx=-2,hy=1,eye=0,crest='low')]*4)+[lean(8,eye=0,crest='dip',fx=[('heart',CX-11,HY+4-i//3)]) for i in range(9)]+[P(80,crest='dip'),P(80)]
    A['bump']=[P(80)]*2+[P(70,tilt=6,crest='dip'),P(60,tilt=-10,crest='low')]+[P(80,tilt=-20,hx=-1,eye=0,crest='flat',fx=[('spark',CX-15,HY+7)])]*4+[lean(10,eye=0,crest='dip'),lean(12,eye=0,crest='low'),lean(10,eye=0,crest='dip'),lean(4,crest='rest'),P(80)]
    # ---- just the friend
    hide=dict(wing='open',crest='low')
    A['shy_hide']=[P(80,crest='flat',y=1),P(70,y=1,wing='small',wa=-60,crest='low'),P(70,y=1,**hide,wa=-110)]+[P(80,y=1,hy=1+(i//5%2),**hide,wa=-142,eye=0) for i in range(12)]+[P(80,y=1,**hide,wa=-112,eye=1)]*7+[P(80,y=1,hy=1,**hide,wa=-142,eye=0)]*7+[P(80,y=1,**hide,wa=-112,eye=1)]*6+[P(70,wing='small',wa=-60,crest='dip'),P(80,wing='loose',crest='dip'),P(80)]
    A['beg']=[P(80,crest='up')]*2+[P(60,y=(0,-1,-2,-1)[i%4],sh=(0,0,-1,0)[i%4],head='q',crest='up',wing='small',wa=(-30,10)[i%2],tail=(8,-8)[i%2]) for i in range(20)]+[P(80,head='q',crest='rest')]*8+[P(80)]
    A['cuddle']=[lean(4,crest='dip'),lean(8,crest='dip',eye=.5)]+[lean(14,hx=-1,eye=0,crest='low',puff=1,hy=(i//6%2),fx=[('heart',CX-10+(i//4%2),HY+6-(i-12)//3)] if 12<=i<28 else None) for i in range(36)]+[lean(8,eye=.5,crest='dip',puff=1),P(80,crest='rest')]
    return A
FRIEND_ONLY={'shy_hide','beg','cuddle'}
RIKO_ONLY={'carry','focus','read','tea','huff','sulk','stare','tap','droopy','bored_pebble','bored_tail','sing','sing_show'}
CALM={'idle','idle_up','idle_down','idle_q','idle_qb','idle_back','sleep','walk','cruise','glide'}
ANCHOR_X={'carry':CX+6}

def render(bird,night,party=False,look=None):
    rig.NIGHT=night; rig.PARTY=party; rig.LOOK=look; bc.BIRD=bird; out={}
    for n,clip in clips().items():
        if n in (FRIEND_ONLY if bird=='riko' else RIKO_ONLY): continue
        frames=[];x=y=0
        for k,ms,dx,dy in clip:
            x+=dx;y+=dy; im=draw(k)
            if x or y: t=Image.new('RGBA',im.size); t.paste(im,(x,y)); im=t
            if night and n in CALM: ms=int(ms*1.3)
            b=im.tobytes()
            if frames and frames[-1][0]==b and not n.startswith('idle'): frames[-1][2]+=ms
            else: frames.append([b,im,ms])
        if n.startswith('idle'):          # merge repeats, but keep every look at the same length
            m=[]
            for f in frames:
                if m and m[-1][0]==f[0]: m[-1][2]+=f[2]
                else: m.append(f)
            frames=m
        assert (x,y)==(0,0) or n in(), (n,x,y)
        out[n]=[(im,ms) for _,im,ms in frames]
    return out

def pack(an,name,bird,pre,post,out,meta,ext):
    """All frames of one bird in one look: a picture, and where everything is in it."""
    rows=[]; yy=0; MAXW=1600; total=0
    for n,fr in an.items():
        uniq=[];order=[];seen={}
        for im,ms in fr:
            b=im.tobytes()
            if b not in seen: seen[b]=len(uniq); uniq.append(im)
            order.append(seen[b])
        boxes=[u.getbbox() for u in uniq]; x0,y0,x1,y1=min(b[0] for b in boxes),min(b[1] for b in boxes),max(b[2] for b in boxes),max(b[3] for b in boxes)
        if x0==0 or y0==0 or x1==W or y1==H: print('touches the edge:',name,n,(x0,y0,x1,y1))
        w,h=x1-x0,y1-y0; ax,ay=ANCHOR_X.get(n,CX)-x0,GROUND+1-y0; cols=min(len(uniq),MAXW//w)
        rows.append((uniq,(x0,y0,x1,y1),cols,w,h,yy))
        meta['animations'][pre+n+post]=dict(sheet=name+'.png',sheet_y=yy,columns=cols,frame_width=w,frame_height=h,frames=len(uniq),order=order,ms=[ms for _,ms in fr],anchor_x=ax,anchor_y=ay)
        yy+=h*((len(uniq)+cols-1)//cols); ext[:]=[max(ext[0],ax),max(ext[1],w-ax),max(ext[2],ay),max(ext[3],h-ay)]; total+=len(uniq)
    for pn,k in (('portrait',{}),('portrait_focus',None)):       # still pictures for the app's pages, 20 x 25 like the old ones
        if k is None and bird=='friend': continue
        im=draw(k) if k is not None else an['focus'][1][0]
        box=(OX,OY,OX+20,OY+25); rows.append(([im],box,1,20,25,yy)); meta['animations'][pre+pn+post]=dict(sheet=name+'.png',sheet_y=yy,columns=1,frame_width=20,frame_height=25,frames=1,order=[0],ms=[1000],anchor_x=10,anchor_y=22); yy+=25
    S=Image.new('RGBA',(max(c*w for _,_,c,w,_,_ in rows),yy))
    for uniq,box,cols,w,h,y in rows:
        for i,u in enumerate(uniq): S.paste(u.crop(box),(i%cols*w,y+i//cols*h))
    S.save(out/(name+'.png'),optimize=True); return total

def save(meta,path): path.write_text(json.dumps(meta,separators=(',',':')).replace('},"','},\n"'))

def birds():
    OUT.mkdir(parents=True,exist_ok=True); meta={'fps':12,'animations':{}}; ext=[0,0,0,0]; total=0
    for bird in ('riko','friend'):
        for look in ('','_night','_party'):
            total+=pack(render(bird,look=='_night',look=='_party'),bird+look,bird,'' if bird=='riko' else 'friend_',look,OUT,meta,ext)
    save(meta,OUT/'birds.json'); print('left,right,up,down',ext,'frames',total,'animations',len(meta['animations']))

BUST=(OX+1,OY,OX+15,OY+14)         # the head, with room for a tall hat
def clothes():
    LOOKS.mkdir(parents=True,exist_ok=True); S=Image.new('RGBA',(8*14,2*14)); ext=[0,0,0,0]
    for row,bird in enumerate(('riko','friend')):
        for col,look in enumerate(looks.OF[bird]):
            meta={'fps':12,'animations':{}}; an=render(bird,False,look=look); name='look_'+look
            pack(an,name,bird,'' if bird=='riko' else 'friend_','_'+look,LOOKS,meta,ext); save(meta,LOOKS/(name+'.json'))
            S.paste(draw({}).crop(BUST),(col*14,row*14))
    rig.LOOK=None; S.save(LOOKS/'busts.png',optimize=True); print('clothes: left,right,up,down',ext)

if __name__=='__main__':
    if 'looks' not in sys.argv: birds()
    clothes()
