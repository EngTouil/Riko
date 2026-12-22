import bird_rig as rig
from bird_rig import *
BIRD='riko'         # or 'friend'
# every clip: list of (params, milliseconds, screen dx, screen dy)
def P(ms,dx=0,dy=0,**k): return (k,ms,dx,dy)

def rest(i,**over):
    """Breathing, 30 frames: chest first, head a moment later, crest and tail last."""
    i%=30; k=dict(y=0,hy=0,crest='rest',tail=0)
    if 8<=i<20: k['y']=-1
    if i==8: k['hy']=1                      # head lags behind the chest
    if i==20: k['hy']=-1
    if i in (9,10): k['crest']='dip'
    if i in (21,22): k['crest']='dip'
    if 10<=i<22: k['tail']=8
    k.update(over); return k

def idle():
    f=[]; n=0
    def r(c,**o):
        nonlocal n
        for _ in range(c): f.append(P(80,**rest(n,**o))); n+=1
    def blink():
        r(1,eye=.5); r(1,eye=0); r(1,eye=.5)
    r(14); blink(); r(8)
    # curious: glance up, then settle
    r(1,head='up',crest='dip'); r(2,head='up',crest='up'); r(8,head='up'); r(2,head='up',eye=0); r(5,head='up'); r(1,crest='dip'); r(6)
    # looks at you
    r(1,head='q',crest='dip'); r(9,head='q'); r(1,head='q',eye=0); r(5,head='q'); r(1,crest='dip'); r(5)
    blink(); r(1); blink(); r(5)
    # preen: turns its head back, nibbles the wing
    f.extend([P(80,head='q'),P(80,head='front'),P(80,head='q',flip_head=True,wing='loose'),P(80,head='L',flip_head=True,wing='loose',hy=1,eye=.5,crest='dip')])
    for _ in range(2):
        for a,b,w in ((2,0,0),(3,1,4),(2,0,0),(3,1,4),(3,0,0),(4,1,6)):
            f.append(P(80,head='down',flip_head=True,wing='loose',wa=w,hy=a,hx=b,eye=0,crest='low'))
        f.extend([P(80,head='down',flip_head=True,wing='loose',hy=2,hx=1,eye=.5,crest='dip')]*3)
    f.extend([P(80,head='q',flip_head=True,wing='loose'),P(80,head='front',wing='loose'),P(80,head='q')])
    # fluff up and shake it out
    f.extend([P(80,y=-1,crest='up',wing='loose',eye=0)]*3)
    for s in range(9):
        d=(1,0,-1,0)[s%4]; f.append(P(50,x=d,hx=-2*d if s<7 else 0,y=-1,wing='loose' if s<8 else 'fold',wa=(8,0,-8,0)[s%4],crest=('dip','rest','low','rest')[s%4],eye=0,tail=(-14,0,14,0)[s%4]))
    f.extend([P(80,y=1,crest='dip'),P(80,crest='dip')]); n=0; r(8); blink(); r(12)
    return f

def walk(steps=5):
    """Waddle: the feet step, the tail sways, and the head only bobs a little up and down (never front and back)."""
    A=[(-2,0),(-1,0),(0,0),(1,0),(2,0),(1,1),(-1,2),(-2,1)]       # one foot: 5 frames on the ground, 3 in the air
    bodyy=[0,0,-1,-1,0,0,-1,-1]; heady=[-1,0,0,-1,-1,0,0,-1]      # the head goes up and down one frame after the body
    f=[]
    for i in range(steps*8):
        p=i%8; a,b=A[p],A[(p+4)%8]
        f.append(P(80,dx=-1,y=bodyy[p],tilt=-5,hy=heady[p]-bodyy[p],crest='dip' if p in (1,5) else 'rest',wing='fold',
                   tail=(-10,-4,4,10,10,4,-4,-10)[p],feet=((8+a[0],a[1]),(11+b[0],b[1]))))
    return f
def walkclip():
    f=[P(80,**rest(i)) for i in range(6)]
    f+=[P(80,crest='up'),P(80,tilt=-5,crest='dip')]
    f+=walk(4)
    f+=[P(80,tilt=3,y=0,crest='dip',tail=10),P(80,y=0,crest='low'),P(80)]
    f+=[P(80,**rest(i)) for i in range(10)]
    return f

def flap():
    """One strong wing beat while climbing, 7 frames."""
    return [dict(fly=1,pitch=14,wing='open',wa=-84,far=-98,y=1,crest='wind'),dict(fly=1,pitch=14,wing='open',wa=-52,far=-70,y=1,crest='wind2'),
            dict(fly=1,pitch=13,wing='open',wa=-8,y=0,crest='wind2'),dict(fly=1,pitch=12,wing='open',wa=42,y=-1,crest='wind'),
            dict(fly=1,pitch=12,wing='open',wa=72,y=-2,crest='wind'),dict(fly=1,pitch=12,wing='mid',wa=30,y=-1,crest='wind2'),dict(fly=1,pitch=13,wing='mid',wa=-30,y=0,crest='wind2')]
def glide(i): return dict(fly=1,pitch=-4,wing='open',wa=(-6,-6,-4,-2,-2,-4)[i%6]-4,y=(0,0,0,1,1,1)[i%6],crest=('wind','wind2')[i//2%2])

def takeoff():
    f=[P(80,**rest(i)) for i in range(6)]
    f+=[P(80,head='up',crest='dip'),P(80,head='up',crest='up')]+[P(80,head='up',crest='up')]*5+[P(80,head='up',eye=0)]      # where to?
    f+=[P(60,y=1,tilt=-6,crest='dip',wing='loose'),P(60,y=2,tilt=-12,crest='low',wing='small',wa=-20,tail=-16),
        P(70,y=3,tilt=-18,crest='flat',wing='small',wa=-60,tail=-26),P(90,y=3,tilt=-20,crest='flat',wing='open',wa=-85,tail=-28)]    # crouch, wings open
    f+=[P(50,0,0,y=-1,tilt=-20,crest='dip',wing='open',wa=-105,tail=-10,feet=((8,0),(11,0)),head='up'),
        P(50,-1,-3,y=-3,tilt=-24,crest='low',wing='open',wa=-30,tail=-5,feet=((8,1),(11,0)),head='up'),
        P(50,-2,-4,fly=1,pitch=34,wing='open',wa=40,y=3,crest='wind2',feet=4,head='up'),P(50,-3,-4,fly=1,pitch=26,wing='open',wa=66,y=2,crest='wind',feet=3),P(50,-3,-2,fly=1,pitch=18,wing='mid',wa=0,y=1,crest='wind',feet=2)]
    for b in range(4):
        for i,k in enumerate(flap()): f.append(P(50,-3,(-1,-1,-3,-4,-2,-1,-1)[i],**k))
    for i in range(20): f.append(P(50,-4,(0,1,0,1)[i%4],**glide(i)))
    for b in range(2):
        for i,k in enumerate(flap()): f.append(P(50,-4,(0,-1,-1,-2,-1,0,0)[i],**{**k,'pitch':6}))
    return f

def turnclip():
    f=[P(80,**rest(i)) for i in range(8)]
    f+=[P(60,eye=.5,crest='dip'),P(60,head='q',crest='dip'),P(60,head='front',crest='rest'),P(60,head='q',flip_head=True,crest='dip'),P(60,head='L',flip_head=True,crest='dip')]
    f+=[P(80,head='L',flip_head=True)]*4                      # the head arrives first...
    front=dict(body='front',flip_head=True)
    f+=[P(60,y=1,head='L',flip_head=True,wing='loose'),P(70,y=-1,head='L',feet=((8,1),(11,0)),crest='low',**front),P(70,y=-1,head='L',feet=((8,0),(12,1)),crest='dip',**front)]
    f+=[P(60,y=1,mirror=1,crest='dip',tail=-14,wing='loose'),P(60,mirror=1,crest='dip',tail=8),P(60,mirror=1)]                 # ...then the body follows
    f+=[P(80,mirror=1,**rest(i)) for i in range(16)]
    m=[]
    for k,ms,dx,dy in f[8:26]:
        k=dict(k); k['mirror']=1-k.get('mirror',0); m.append((k,ms,dx,dy))
    f+=m+[P(80,**rest(i)) for i in range(10)]
    return f

def draw(k):
    k=dict(k)
    if k.get('head')=='front': k['head']='q'          # never stares straight at you: half-side at most
    sh=k.pop('sh',0); m=k.pop('mirror',0); f=k.pop('fx',None); sp=k.pop('spin',0); pv=k.pop('pivot',(2,-19))
    im=flyer(**k) if k.pop('fly',0) else riko(**k)
    if BIRD=='friend': im=whiten(im)
    if sp: im=spin_all(im,sp,(CX+pv[0],GROUND+pv[1]))
    if m:
        t=Image.new('RGBA',im.size); t.paste(im.transpose(0),(2*CX-W,0)); im=t
    im=fx(im,f) if f else im
    if sh: t=Image.new('RGBA',im.size); t.paste(im,(0,sh)); im=t
    return im

HX,HY=CX+2,GROUND-28     # where little extras (hearts, Zzz) start, above the head

# ---- idle acts
def scratch():
    f=[P(80,tilt=4,crest='dip')]*2
    for i in range(12):
        u=i%2; f.append(P(60,tilt=8,head='down',hx=1,hy=1+u,eye=0,crest=('low','dip')[u],tail=-6,feet=((11,0),),fx=[('foot%d'%u,CX-1,GROUND-12)]))
    return f+[P(80,tilt=4,crest='dip'),P(80,y=0,crest='up'),P(80)]
def stretch():
    f=[P(80,tilt=-6,crest='dip'),P(80,tilt=-12,wing='loose',crest='low')]
    path=[(-10,1),(10,2),(24,3),(30,4)]
    for wa,ft in path: f.append(P(80,tilt=-16,wing='open',wa=wa+16,crest='low',tail=-20,feet=((8,0),(11+ft,ft//2))))
    f+=[P(80,tilt=-16,wing='open',wa=46+(i%4==1),crest='low',tail=-20,eye=0 if i>3 else .5,feet=((8,0),(16,2))) for i in range(12)]
    for wa,ft in path[::-1]: f.append(P(80,tilt=-12,wing='small',wa=wa,crest='dip',tail=-10,feet=((8,0),(11+ft//2,0))))
    return f+[P(80,tilt=-4,wing='loose',crest='dip'),P(80)]
def yawn():
    return [P(80,eye=.5,crest='dip'),P(80,head='up',eye=0,crest='low')]+[P(80,head='open',hy=-1,y=-1,eye=0,crest='flat')]*9+[P(80,head='L',eye=0,crest='low'),P(80,hx=-1,eye=.5,crest='dip'),P(80,hx=1,eye=0,crest='dip'),P(80,eye=.5),P(80)]
def peck():
    f=[P(80,head='down',crest='up')]*4
    for _ in range(3): f+=[P(60,tilt=-28,head='down',hy=2,crest='low',tail=-20),P(60,tilt=-48,head='down',hy=5,crest='wind',tail=-34),P(60,tilt=-52,head='down',hy=6,crest='wind2',tail=-36,fx=[('crumb',CX-17,GROUND)]),P(80,tilt=-30,head='down',hy=2,crest='low',tail=-20)]
    return f+[P(80,tilt=-8,crest='dip')]+[P(80,head='up',hy=i%2,crest='rest') for i in range(5)]+[P(80)]

# ---- sleep and wake
TUCK=dict(head='down',flip_head=True,eye=0,crest='low',puff=1)
def sleep_():
    f=[P(80,**rest(i)) for i in range(6)]
    for d in (3,5,8): f+=[P(80,eye=.5,crest='dip'),*[P(80,eye=0,crest='dip',hy=1)]*d,P(80,eye=.5,crest='dip'),P(80),P(80)]
    f+=yawn()[:-2]
    f+=[P(80,y=1,puff=1,wing='loose',crest='low',eye=0,hx=(i%2)*2-1) for i in range(5)]+[P(80,puff=1,crest='dip',eye=0)]*3
    f+=[P(80,head='q',eye=0,puff=1,crest='dip'),P(80,head='front',eye=0,puff=1,crest='dip'),P(80,head='q',flip_head=True,eye=0,puff=1,crest='dip',hy=1),P(80,**TUCK,hy=2)]
    for i in range(60):
        b=(i%30)<15; z=[]
        s=i%40
        if s<34: z=[('zz' if s<8 else 'z',HX+3+(s//6)%2+s//10,HY+6-s//3)]
        f.append(P(80,**TUCK,y=0 if b else 1,hy=3,hx=1,fx=z,tail=0 if b else -6))
    return f
def wake():
    f=[P(80,**TUCK,hy=3,hx=1,y=1)]*4+[P(80,**{**TUCK,'eye':1},hy=3,hx=1)]*7+[P(80,**TUCK,hy=3,hx=1)]*3+[P(80,**{**TUCK,'eye':1},hy=2)]*3
    f+=[P(80,head='q',flip_head=True,eye=.5,puff=1,crest='dip'),P(80,head='front',eye=.5,puff=1,crest='dip'),P(80,head='q',eye=.5,puff=1,crest='rest'),P(80,eye=.5,puff=1)]
    f+=stretch()+shake()+[P(80,**rest(i)) for i in range(8)]
    return f
def startled():
    f=[P(80,**TUCK,hy=3,hx=1,y=i//4%2) for i in range(8)]
    f+=[P(50,y=1,head='L',crest='up',eye=1,puff=1,wing='small',wa=-20)]
    B=lambda y:[('bang',CX+6,HY+4)]
    f+=[P(50,0,d,y=-1,crest='up',wing='open',wa=-60+30*(i%2),feet=((8,0),(12,0)),fx=B(0)) for i,d in enumerate((-4,-3,-1,1,3,4))]
    f+=[P(60,y=2,crest='up',wing='loose',fx=B(0)),P(60,y=1,crest='up',wing='loose'),P(80,crest='up')]
    f+=[P(80,crest='up')]*4+[P(80,head='q',crest='up')]*5+[P(80,head='front',crest='up')]*2+[P(80,head='q',flip_head=True,crest='up')]*5+[P(80,head='front',crest='rest'),P(80,crest='dip')]
    return f+[P(80,**rest(i)) for i in range(8)]
def shake(n=9):
    return [P(80,y=-1,crest='up',puff=1,eye=0)]*2+[P(50,x=(1,0,-1,0)[s%4],hx=(-2,0,2,0)[s%4],y=-1,puff=1,wing='loose',wa=(8,0,-8,0)[s%4],crest=('dip','rest','low','rest')[s%4],eye=0,tail=(-14,0,14,0)[s%4],
        fx=[(('feather','feather2')[s//2%2],CX+12+(s//2%2),GROUND-16+s)] if s>2 else None) for s in range(n)]+[P(80,y=1,crest='dip',fx=[('feather',CX+13,GROUND-5)]),P(80,crest='dip',fx=[('feather2',CX+12,GROUND-2)])]

# ---- petting: melts more the longer it goes
def pet():
    f=[P(80,crest='up')]*3+[P(80,crest='rest',eye=.5),P(80,crest='dip',eye=0)]
    for i in range(54):
        c=('dip','dip','low','low','flat','flat')[min(5,i//7)]; p=i>16
        lean=(0,-1,-2,-2,-1,0,1,1)[i//2%8]
        h=[]
        if i>28:
            s=(i-28)%16; h=[('heart',HX-8+(s//4%2),HY+8-s//2)]
            if s>5: h.append(('heart',HX+6-(s//4%2),HY+12-s//2))
        f.append(P(80,tilt=-lean*2,hx=lean//2,hy=1+(i//4%2),eye=0,crest=c,puff=p,wing='loose' if p else 'fold',head='down' if i%16<8 else 'L',tail=lean*4,fx=h))
    return f+[P(80,eye=.5,crest='low',puff=1),P(80,crest='dip',puff=1),P(80,crest='rest')]+[P(80,**rest(i)) for i in range(5)]

# ---- landing, being carried, thrown
def approach(): return [P(50,-3,1,**glide(i)) for i in range(12)]+[P(50,-2,2,fly=1,pitch=12,wing='open',wa=-60,y=0,feet=2),P(50,-2,2,fly=1,pitch=26,wing='open',wa=-20,y=1,feet=3,crest='wind2')]
def brake():
    f=[]
    for i,(wa,dy) in enumerate(((-95,1),(-40,2),(20,2),(-20,2),(-95,1),(-40,2),(20,2))):
        f.append(P(50,-1 if i<5 else 0,dy,y=-7,tilt=14-i,wing='open',wa=wa,crest='low' if i%2 else 'dip',tail=20,feet=((7,5),(10,5)),far=wa-14 if wa<-30 else None))
    return f
def land():
    return approach()+brake()+[P(60,0,2,y=-4,tilt=6,wing='open',wa=-70,crest='up',feet=((8,2),(11,2))),P(60,y=2,tilt=-8,wing='open',wa=-50,crest='flat',tail=-20),P(70,y=2,tilt=-12,wing='open',wa=-20,crest='low',tail=-24),
        P(70,y=0,tilt=8,wing='small',wa=-30,crest='dip',tail=14),P(70,y=0,tilt=-5,wing='small',wa=10,crest='low',tail=-10),P(80,y=0,tilt=3,wing='loose',crest='dip',tail=6),P(80,wing='loose',crest='rest'),P(80,crest='up')]+[P(80,**rest(i)) for i in range(10)]
def stumble():
    f=approach()+brake()+[P(60,0,2,y=-3,tilt=-10,wing='open',wa=-60,crest='up',feet=((8,2),(11,2)))]
    f+=[P(60,-1,0,y=1,tilt=-30,wing='open',wa=-60,crest='wind',tail=-10),P(60,-2,0,y=2,tilt=-50,wing='open',wa=-20,crest='wind2',tail=-24,hy=2),P(60,-2,0,y=2,tilt=-62,head='down',hy=3,wing='open',wa=-50,crest='wind',tail=-30,eye=0)]
    f+=[P(80,-1,0,y=2,tilt=-62,head='down',hy=3,wing='small',wa=20,crest='flat',tail=-30,eye=0)]*5
    f+=[P(70,y=1,tilt=-30,wing='open',wa=-40,crest='low',tail=-16),P(70,y=-1,tilt=6,wing='small',wa=-20,crest='up')]
    f+=[P(80,crest='up')]*3+[P(80,head='q',crest='up')]*5+[P(80,head='front',crest='dip'),P(80,head='q',flip_head=True,wing='loose',crest='dip')]
    f+=[P(80,head='down',flip_head=True,wing='loose',wa=4*(i%2),hy=2+i%2,hx=i%2,eye=0,crest='low') for i in range(9)]            # "I was just cleaning my feathers"
    return f+[P(80,head='front',crest='dip'),P(80,head='q'),P(80)]+[P(80,**rest(i)) for i in range(6)]
def held():
    """Picked up, swung slowly, then fast, then thrown: tumbles once and catches itself."""
    import math
    f=[P(80,**rest(i)) for i in range(4)]+[P(50,y=-1,crest='up',hy=-1),P(50,0,-3,y=-3,crest='up',feet=((8,1),(11,2)))]
    px=0
    for i in range(64):
        fast=i>=30; amp=7 if not fast else 16; per=26 if not fast else 13
        x=int(round(amp*math.sin(2*math.pi*(i if not fast else i-30)/per)))
        v=x-px; px=x; sw=max(-28,min(28,v*(9 if not fast else 4)))
        up=-2 if i<7 else 0
        if fast: w=dict(wing='open',wa=(-95,-40,30,-20)[i%4]);c=('up','wind')[i%2]
        else: w=dict(wing='loose' if i%10<7 else 'small',wa=0 if i%10<7 else -10);c='up' if i<8 else 'rest'
        t=int(round(sw/2)); d=int(round(-sw/9))
        f.append(P(50,v,up,y=-9,tilt=-t if fast else t//2,tail=int(10+sw),crest=c,feet=((8+d+(i//3%2 if fast else 0),7),(11+d-(i//3%2 if fast else 0),7)),**w))
    for i in range(9): f.append(P(50,-6+i//3,-2+i//2,y=-9,tilt=0,wing='open',wa=(-60,20)[i%2],crest='wind',feet=((8,7),(11,7)),spin=-45*i if i<8 else 0))
    for b in range(2):
        for i,k in enumerate(flap()): f.append(P(50,-3,(-1,-1,-2,-3,-2,-1,0)[i],**k))
    return f

# ---- dance: six moves, mixed
B=62
def d_bob(): return [P(B,y=(1,2,1,0,-1,0)[i%6],hy=(0,1,1,0,-1,-1)[i%6],crest=('dip','low','dip','rest','up','rest')[i%6],tail=(0,8,8,0,-8,-8)[i%6],eye=0 if i%12<6 else 1) for i in range(12)]
def d_step():
    f=[]
    for s in (-1,-1,1,1):
        for i in range(6): f.append(P(B,s if i in(1,2,3) else 0,0,y=(0,-1,-2,-1,1,0)[i],tilt=s*-6,crest=('rest','up','up','rest','low','dip')[i],wing=('fold','loose','small','small','loose','fold')[i],wa=-10 if i in(2,3) else 0,feet=((8-(s<0)*(i in(1,2,3))*2,(0,1,2,1,0,0)[i]),(11+(s>0)*(i in(1,2,3))*2,0)),tail=s*8))
    return f
def d_spin():
    o=[dict(),dict(body='front',head='front'),dict(mirror=1),dict(body='back')]
    return [P(B,y=1,crest='flat')]*2+[P(B,**o[(i//2)%4],y=-1-(i%2),crest=('up','rest')[i%2],**({} if o[(i//2)%4] else {'wing':'loose'})) for i in range(16)]+[P(B,y=1,crest='low'),P(B,crest='dip')]
def d_wave():
    """Both wings up and down, seen from the side."""
    return [P(B,y=(0,0,-1,-1,0,1)[i%6],head='up' if i%6 in(2,3) else 'L',wing='open',wa=(10,-25,-65,-95,-60,-10)[i%6],far=(0,-40,-80,-112,-75,-20)[i%6],crest='up' if i%6 in(2,3) else 'rest',eye=0 if 6<=i<12 else 1,tail=(8,0,-8,-8,0,8)[i%6],
        feet=((8,(i//6%2)*(i%6 in(2,3))),(11,(1-i//6%2)*(i%6 in(2,3))))) for i in range(24)]
def d_jump():
    f=[]
    for _ in range(2): f+=[P(B,y=2,crest='flat',tail=-20),P(B,y=2,crest='flat',tail=-20)]+[P(B,0,d,y=-2,crest='up' if d<0 else 'low',wing='open',wa=(-90,-60,-20,-20,-50,-80)[i],feet=((8,0),(11,0)),tail=-10) for i,d in enumerate((-5,-3,-1,1,3,5))]+[P(B,y=2,crest='flat',wing='loose',tail=-20),P(B,y=0,crest='dip')]
    return f
def d_sway(): return [P(B,tilt=(-12,-16,-12,0,10,14,10,0)[i%8],hx=(1,1,1,0,-1,-1,-1,0)[i%8],crest=('low','dip','rest','up')[i%4],wing='small' if i%8 in(1,2,5,6) else 'loose',wa=-14,tail=(14,18,10,0,-12,-16,-10,0)[i%8],eye=0) for i in range(16)]
def dance(): return d_bob()+d_step()+d_wave()+d_spin()+d_sway()+d_jump()+d_bob()

# ---- click reactions
def c_giggle(): return [P(80,crest='up')]+[P(60,y=-(i%2),hy=(i%2),x=(0,1,0,-1)[i%4],eye=0,head='up',crest=('rest','dip')[i%2],wing='loose' if i%2 else 'fold') for i in range(14)]+[P(80,crest='dip'),P(80)]
def c_spin(): return d_spin()+[P(80,head='q',hx=(1,-1,1,0)[i%4],crest='low',eye=.5) for i in range(5)]+[P(80)]
def c_puff(): return [P(80,y=1,crest='dip'),P(80,y=0,puff=1,crest='rest')]+[P(80,y=-1,puff=1,hy=-1,head='up',crest='up',wing='loose',eye=0 if i>2 else 1) for i in range(10)]+[P(80,puff=1,crest='dip'),P(80,crest='dip'),P(80)]
def c_bow(): return [P(80,crest='up',wing='loose'),P(80,tilt=-16,wing='small',wa=-10,crest='dip',tail=-10),P(80,tilt=-34,hy=2,head='down',wing='open',wa=0,crest='low',tail=-24,eye=.5)]+[P(80,tilt=-44,hy=3,head='down',wing='open',wa=4,crest='wind',tail=-30,eye=0)]*8+[P(80,tilt=-24,hy=1,wing='small',crest='low',tail=-14),P(80,tilt=-6,wing='loose',crest='dip'),P(80,crest='up'),P(80)]

# ---- bored and tired
def bored():
    peb=lambda x,y=0:[('pebble',CX+x,GROUND-1-y)]
    f=[P(80,**rest(i),fx=peb(-12)) for i in range(6)]+[P(80,y=1,hy=1,eye=.5,crest='low',fx=peb(-12))]*7+[P(80,head='down',crest='dip',fx=peb(-12))]*5
    f+=[P(60,tilt=4,head='down',feet=((8,0),(12,2)),crest='rest',fx=peb(-12)),P(60,tilt=6,head='down',feet=((8,0),(13,3)),crest='rest',fx=peb(-12)),P(60,tilt=2,head='down',feet=((8,0),(5,2)),crest='up',fx=peb(-13))]
    f+=[P(60,tilt=0 if i>1 else 3,feet=((8,0),(5 if i<2 else 11,1 if i<2 else 0)),crest='up',head='L',fx=peb(-14-i*2,(1,3,4,3,1,0,1,0)[i]) if -14-i*2>-27 else None) for i in range(8)]
    f+=[P(80,crest='rest')]*5
    f+=[P(80,head='q',flip_head=True,crest='up')]*4      # what's that behind me?
    o=[dict(),dict(body='front',head='L',flip_head=True),dict(mirror=1),dict(body='back')]
    f+=[P(60,**o[(i//2)%4],y=-(i%2),crest='up',tail=(10,-10)[i%2]) for i in range(24)]
    f+=[P(80,y=1,head='q',hx=(1,1,-1,-1)[i%4],eye=.5,crest='low',tilt=(3,3,-3,-3)[i%4]) for i in range(10)]
    return f+[P(80,head='q',crest='rest')]*8+[P(80)]
def tired():
    f=[]
    T_=dict(y=1,wing='loose',tail=-6)
    for r in range(2):
        for i in range(10): f.append(P(100,**T_,hy=i//5,eye=.5,crest='low'))
        for h in (1,1,2,2,3,3,4,4,4): f.append(P(100,**T_,hy=h,head='down' if h>1 else 'L',eye=0,crest='flat'))
        f+=[P(60,y=0,hy=-1,crest='up',wing='loose',eye=1),P(80,y=0,crest='up',wing='loose')]+[P(80,**T_,hx=(1,-1)[i%2],eye=0,crest='dip') for i in range(4)]+[P(100,**T_,crest='low')]*4
    return f


# ---- singing: drawn from the click sound itself, so beak and body move with the real notes
def song_frames(ms=60):
    """The song as (loudness 0..1, pitch in Hz) for every picture."""
    import array,cmath,math,wave
    from pathlib import Path
    w=wave.open(str(Path(__file__).resolve().parents[2]/'assets'/'sounds'/'riko_click.wav')); r=w.getframerate()
    a=array.array('h',w.readframes(w.getnframes()))[::w.getnchannels()]; n=r*ms//1000; out=[]
    for i in range(0,len(a)-n+1,n):
        x=a[i:i+n]; loud=math.sqrt(sum(v*v for v in x)/n); m=sum(x)/n
        z=sum(1 for p,q in zip(x,x[1:]) if p-m<0<=q-m); out.append((loud,z*1000/ms))
    top=max(l for l,_ in out); return [(l/top,p) for l,p in out],len(a)*1000//r
def sing(show):
    """show: with open wings and little steps; otherwise standing and swaying."""
    song,total=song_frames(); on=[l>.16 for l,_ in song]; ps=sorted(p for (l,p),o in zip(song,on) if o); mid=ps[len(ps)//2]
    f=[];side=1;age=0;quiet=0;note=0
    for i,(l,p) in enumerate(song):
        start=on[i] and (not on[i-1] if i else True)
        if start: side=-side; note+=1
        age=0 if start else age+1; quiet=0 if on[i] else quiet+1
        if on[i]:
            high=p>mid; k=dict(head='open',hy=-1 if high else 0,hx=0 if side<0 else 1,y=-1 if age<2 else 0,tilt=(8 if high else 4) if side>0 else -8,crest='up' if l>.45 or age<1 else 'rest',eye=0 if age>1 else 1,tail=-10 if age<2 else 4,wing='loose')
            if show: k.update(wing='open' if l>.3 else 'small',wa=(-70 if high else -35) if age%2==0 else (-45 if high else -15),feet=((8,1 if side<0 and age<2 else 0),(11,1 if side>0 and age<2 else 0)))
            elif l>.6: k.update(wing='small',wa=-14 if age%2 else -4)
        elif not note:                              # you clicked: a deep breath before the first note
            k=dict(y=1,crest='dip',wing='loose') if i<2 else dict(y=-1,hy=-1 if i>5 else 0,puff=1,crest='up',head='up' if i>5 else 'L',wing='loose',tail=-8)
        else:                                       # between notes: a breath, a sway, ready for the next one
            k=dict(y=1 if quiet<3 else (0,-1)[quiet//6%2],hy=0,crest='dip' if quiet<3 else 'rest',tilt=(3,0,-3,0)[quiet//3%4] if quiet>2 else 0,eye=0 if quiet in(9,10) else 1,wing='loose' if quiet<3 else 'fold',tail=(0,8)[quiet//4%2])
        f.append(P(60,**k))
    f=[P(100,**f[0][0])]+f[1:-6]+[P(60,puff=1,y=-1,crest='up',eye=0,head='up')]*5       # proud of itself
    left=total-sum(ms for _,ms,_,_ in f); assert left>0; return f+[P(left,crest='dip')]
