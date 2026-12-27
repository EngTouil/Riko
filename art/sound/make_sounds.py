"""The small sounds of the app. Takes (ElevenLabs sound effects, model eleven_text_to_sound_v3) -> trimmed, equally loud, short fades -> one file for the app (assets/sfx/riko-sounds.bin)."""
import os,struct,subprocess,sys
import numpy as np
from scipy.signal import butter,sosfilt,sosfiltfilt,resample_poly
R=44100
TAKES=sys.argv[1] if len(sys.argv)>1 else 'takes'          # the folder with button_1.mp3, button_2.mp3 ...
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','assets','sfx','riko-sounds.bin')
def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(R), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "f4")
# name: list of (take, options)   p=pitch  lp/hp=filters  max=seconds
S={
'click':['button_1','button_2','button_3'],
'page':[('page_1',dict(lp=6000)),('page_2',dict(lp=5500)),('page_3',dict(lp=5500))],
'switchon':[('switch_3',dict(p=1.18,hp=150))],'switchoff':[('switch_3',dict(p=.88,hp=130))],
'close':[('piece_2',dict(p=.95,lp=3500)),('piece_2',dict(p=.85,lp=3500))],
'nope':[('nope_3',dict(hp=90,lp=2500)),('nope_1',dict(hp=90,lp=2500))],
'check':[('check_2',dict(lp=6000)),('check_3',dict(lp=6000))],
'crumple':[('crumple_1',dict(lp=6000,max=.55)),('crumple_3',dict(lp=6000,max=.55))],
'pouch':[('pouch_1',dict(lp=7000)),('pouch_2',dict(lp=7000))],
'cloth':[('cloth_1',dict(hp=120)),('cloth_2',dict(hp=120))],
'lamp':[('lamp_2',dict(lp=6000,hp=120))],
'put':['put_1','put_2','put_3'],
'bowl':[('bowl_1',dict(lp=7000)),('bowl_2',dict(lp=7000))],
'ball':[('ball_2',dict(max=.8))],
'ding':[('bells_1',dict(p=.8,max=1.2,lp=6000,tail=.5))],
'splash':['splash_1','splash_2'],
'horse':[('horse_2',dict(hp=120,max=1.0)),('horse_3',dict(hp=120,max=1.0))],
'needle':[('needle_2',dict(hp=60,lp=5000,max=.7))],
'leaves':[('leaves_1',dict(lp=6000)),('leaves_3',dict(lp=6000))],
'bubbles':[('bubbles_1',dict(lp=3500)),('bubbles_3',dict(lp=3000,max=.4))],
'train':[('train_1',dict(lp=4000,tail=.12)),('train_2',dict(lp=4000,tail=.12))],
'chest':['chest_1','chest_3'],
'clock':[('tick_3',{}),('tick_3',dict(p=.84))],
'chirp':['riko_1','riko_2','riko_3'],'giggle':[('rgiggle_1',{}),('rgiggle_2',{})],
'trill':['rtrill_1','rtrill_2'],'sleepy':['sleepy_1','sleepy_3'],'squeak':['squeak_2','squeak_3'],
'friendchirp':['rika_1','rika_2','rika_3'],'friendgiggle':['kgiggle_1','kgiggle_2'],
'friendtrill':[('rtrill_1',dict(p=1.22)),('ktrill_1',dict(p=1.9))],
'wings':['wings_2','wings_3','wings_1'],'land':['land_3'],
'step':[('piece_2',dict(p=1.7,max=.045)),('piece_2',dict(p=1.95,max=.045)),('piece_2',dict(p=1.5,max=.045))],
'preen':[('preen_1',dict(lp=5000,hp=120)),('preen_2',dict(lp=5000,hp=120))],
'crunch':['crunch_1','crunch_2'],
'letter':['letter_3','letter_1'],'success':[('bells_3',dict(tail=.35))],'calm':[('calm_1',dict(tail=.8))],'done':[('done_2',dict(tail=.6))],
'lose':[('lose_3',dict(tail=.3))],'sparkle':[('sparkle_2',dict(p=.8,lp=8000,tail=.5))],
'piece':['piece_1','piece_3'],'card':['card_1','card_2'],'cup':['cup_1','cup_2'],
'rain':[('rain_1',dict(loop=1))],'fire':[('fire_1',dict(loop=1))],'tank':[('tank_1',dict(loop=1,hp=150))],
}
def weight(x):  # what ears hear: less lows, a bit less extreme highs
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/R); f2=f*f+1e-9
    A=12194**2*f2**2/((f2+20.6**2)*np.sqrt((f2+107.7**2)*(f2+737.9**2))*(f2+12194**2))*1.2589
    return np.fft.irfft(X*A,len(x))
def loud(x,w=.06):
    n=int(w*R); y=weight(np.pad(x,(n,n))); return np.sqrt(np.convolve(y*y,np.ones(n)/n,'valid').max()+1e-12)
def make(t,o):
    x=load(f'{TAKES}/{t}.mp3').astype('f8')
    if not o.get('loop'):
        h=88; e=np.sqrt(np.convolve(x*x,np.ones(2*h)/(2*h),'same'))
        on=np.where(e>e.max()*(.012 if o.get('tail') else .04))[0]; a=max(0,on[0]-130); b=min(len(x),on[-1]+400); x=x[a:b]
    if o.get('p'):
        from fractions import Fraction
        q=Fraction(o['p']).limit_denominator(60); x=resample_poly(x,q.denominator,q.numerator)
    x=sosfilt(butter(2,o.get('hp',80),'high',fs=R,output='sos'),x) if not o.get('loop') else sosfiltfilt(butter(2,o.get('hp',60),'high',fs=R,output='sos'),np.tile(x,3))[len(x):2*len(x)]
    if o.get('lp'): x=sosfilt(butter(2,o['lp'],'low',fs=R,output='sos'),x)
    if o.get('loop'):
        # the end melts into the beginning, so you never hear the seam
        n=int(.6*R); r=np.linspace(0,1,n); y=x[:-n].copy(); y[:n]=x[:n]*np.sqrt(r)+x[-n:]*np.sqrt(1-r); x=y
        x*=10**(-34/20)/np.sqrt((weight(x)**2).mean()); x=np.tanh(x/.25)*.25   # a loud crackle stays small
        return resample_poly(x,1,2),R//2
    if o.get('max'): x=x[:int(o['max']*R)]
    n=int(o['tail']*R) if o.get('tail') else min(len(x)//4,int(.03*R)) if len(x)>4000 else len(x)//3
    x[-n:]*=np.linspace(1,0,n)**2; x[:44]*=np.linspace(0,1,44)
    x*=10**(-20/20)/loud(x)
    pk=abs(x).max()
    if pk>.7: x=np.tanh(x/.7)*.7                                                  # sharp hits get rounder, not louder
    return x,R
if __name__=='__main__':
    out=[]
    for n,ts in S.items():
        for i,t in enumerate(ts):
            t,o=(t,{}) if isinstance(t,str) else t
            x,r=make(t,o); q=np.clip(np.round(x*32767),-32768,32767).astype('<i2'); out.append((n,o.get('loop',0),r,q))
    os.makedirs(os.path.dirname(OUT),exist_ok=True)
    with open(OUT,'wb') as f:
        f.write(b'RIKOSND1'+struct.pack('<i',len(out)))
        for n,l,r,q in out: f.write(struct.pack('<B',len(n))+n.encode()+struct.pack('<Bii',l,r,len(q))+q.tobytes())
    print(len(out),'clips',len(S),'sounds',sum(len(q) for *_,q in out)*2//1024,'KB')

# How a take is asked for (one thing, short, close, soft). Some examples:
PROMPTS={
 "button": "Single soft wooden button tap, tiny rounded wood block, warm, muted, close-mic, very short",
 "riko": "Small pet cockatiel, two short happy chirps, sweet and gentle, soft, close-mic, quiet dry room",
 "rika": "Tiny small bird, one very soft high-pitched delicate peep-peep, shy and airy, close-mic, quiet dry room",
 "wings": "Small bird wings fluttering at takeoff, soft feathery flaps, light, muted, close-mic, no chirping",
 "letter": "Paper envelope opening, soft crisp paper unfold, gentle, close-mic, short",
 "bells": "Two soft tiny bell notes rising, warm music box chime, gentle success sound, short decay"
}
