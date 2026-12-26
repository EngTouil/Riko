"""Pictures for the website -> docs/site.  Run: python make_site.py (needs Pillow). They are the app's own pictures, only fewer."""
import json
from pathlib import Path
from PIL import Image
A=Path(__file__).resolve().parents[2]/'assets'; OUT=A.parent/'docs'/'site'; OUT.mkdir(parents=True,exist_ok=True)
L=lambda p:Image.open(A/(p+'.png')).convert('RGBA')
M=json.loads((A/'birds'/'birds.json').read_text())['animations']
USE=['idle','blink','glance_up','head_tilt','walk','turn','takeoff','fly','land','touchdown','giggle','click_puff','preen_self','yawn','friend_idle','friend_blink','friend_head_tilt','friend_giggle','friend_preen_self']
rows=[];y=0;meta={}
for n in USE:
    a=M[n]; s=L('birds/'+a['sheet'][:-4]); w,h=a['frame_width'],a['frame_height']
    row=Image.new('RGBA',(w*a['frames'],h))
    for i in range(a['frames']):
        x,yy=i%a['columns']*w,a['sheet_y']+i//a['columns']*h; row.paste(s.crop((x,yy,x+w,yy+h)),(i*w,0))
    rows.append((row,y)); meta[n]=dict(y=y,w=w,h=h,ax=a['anchor_x'],ay=a['anchor_y'],order=a['order'],ms=a['ms']); y+=h
S=Image.new('RGBA',(max(r.width for r,_ in rows),y))
for r,yy in rows: S.paste(r,(0,yy))
S.save(OUT/'birds.png',optimize=True)
(OUT/'birds.js').write_text('// Made by art/pixel/make_site.py\nconst BIRDS = {sheet:[%d,%d], clips:%s};\n'%(S.width,S.height,json.dumps(meta,separators=(',',':'))))
for t in ('day','dawn','sunset','night'): L('branch/big_sky_'+t).save(OUT/f'sky_{t}.png',optimize=True)
for s in ('spring','summer','autumn','winter'):
    for e in ('','_night'): L(f'branch/big_hills_{s}{e}').save(OUT/f'hills_{s}{e}.png',optimize=True)
    # the branch: its straight part, and the same mirrored, so it can be as long as the window is wide
    b=L('branch/branch_'+s).crop((0,53,150,74)); both=Image.new('RGBA',(300,21)); both.paste(b,(0,0)); both.paste(b.transpose(Image.FLIP_LEFT_RIGHT),(150,0)); both.save(OUT/f'branch_{s}.png',optimize=True)
    L('branch/leaves_'+s).save(OUT/f'leaves_{s}.png',optimize=True)
for n,p in (('sun','branch/big_sun'),('moon','branch/big_moon'),('cloud','branch/big_cloud'),('lantern','branch/lantern_on'),('glow','branch/lanternglow'),('plank','furniture/f_wallshelf'),('cactus','furniture/f_cactus'),('sunflower','furniture/f_sunflower'),*((f'records{i}',f'furniture/f_player{i}') for i in range(4)),('ball','furniture/f_ball'),('tv','furniture/f_tv_on0'),('telescope','furniture/f_telescope')): L(p).save(OUT/(n+'.png'),optimize=True)
s=L('room/room_shelf').crop((0,0,11,9)); s.save(OUT/'books.png')
p=M['portrait']; f=L('birds/riko').crop((0,p['sheet_y'],20,p['sheet_y']+25)); q=Image.new('RGBA',(32,32)); q.paste(f,(6,4)); q.resize((64,64),0).save(OUT/'icon.png')
