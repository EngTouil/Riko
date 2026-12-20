"""Riko (design A, pixel art) first animations: idle (breathe + blink) and fly.
Outputs: 1x frames, sprite sheets at 2x/3x/4x with JSON, and a preview GIF."""
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

from make_pixel_v2 import PALETTE

PALETTE.update({
    "n": (126, 150, 226),   # nightcap
    "N": (92, 112, 190),    # nightcap shade
    "w": (248, 248, 252),   # nightcap band and pom-pom
})

ROOT = Path(__file__).resolve().parents[2]
SPRITES = ROOT / "assets" / "sprites"
PREVIEW = Path(__file__).parent

# Design A without the branch. Rows 0-15 = body, 16 = feet, 17+ = tail tip.
PERCH = """
.......yyy..........
......yyyyh.........
.....cyyyyGg........
....kkeyyyGg........
....KkyyyYGg........
.....KsyyhgG........
......YyygGGGG......
......YyggggdddG....
......hgggdldddG....
......hggGddlddG....
......gggGdlddlG....
.......ggGddldGG....
.......ggGdlddG.....
........gGddddG.....
........GGGdddGt....
.........GGGGGtt....
........ff.ff..tT...
...............tT...
...............tT...
..............tTt...
"""

# Landing approach: body upright, wings flared to brake, legs stretched forward to grab the perch.
LAND_UP = """
.......yyy..dddddd..
......yyyyh.dldddd..
.....cyyyyGgdddlddd.
....kkeyyyGg.dldddd.
....KkyyyYGg.ddldd..
.....KsyyhgG..dddG..
......YyygGGGgddG...
......Yygggggggg....
......hgggggggG.....
......hggggggggG....
......gggggggggG....
.......ggggggggG....
.......ggGgggggG....
........gGGGGGGGt...
.........GGGGGGtt...
......ff..ff...tTt..
.....f...f.....tTT..
...............tT...
"""

LAND_DOWN = """
.......yyy..........
......yyyyh.........
.....cyyyyGg........
....kkeyyyGg........
....KkyyyYGg........
.....KsyyhgG........
......YyygGGGGGd....
......YyggggggGdd...
......hggggggGGdld..
......hgggggggGddd..
......ggggggggGdld..
.......gggggggGddd..
.......ggGggggG.dd..
........gGGGGGGGt...
.........GGGGGGtt...
......ff..ff...tTt..
.....f...f.....tTT..
...............tT...
"""

# Touchdown: a small wing flick that folds away.
WING_FLICK = """
.................
.................
...............dd
..............dldd
.............dddd.
............ddd...
"""

# Picked up by the cursor: wing flapping, legs dangling.
HELD_UP = """
.......yyy..dddddd..
......yyyyh.dldddd..
.....cyyyyGgdddlddd.
....kkeyyyGg.dldddd.
....KkyyyYGg.ddldd..
.....KsyyhgG..dddG..
......YyygGGGgddG...
......Yygggggggg....
......hgggggggG.....
......hggggggggG....
......gggggggggG....
.......ggggggggG....
.......ggGgggggG....
........gGGGGGGG....
........GGGGGGGt....
.........GGGGGtt....
.........f..f..tT...
.........f..f..tT...
........ff.ff..tTt..
...............tT...
"""

HELD_DOWN = """
.......yyy..........
......yyyyh.........
.....cyyyyGg........
....kkeyyyGg........
....KkyyyYGg........
.....KsyyhgG........
......YyygGGGG......
......YyggggggG.....
......hggggggGGdd...
......hgggggggGdld..
......ggggggggGddl..
.......gggggggGddd..
.......ggGggggG.dd..
........gGGGGGG.....
........GGGGGGGt....
.........GGGGGtt....
.........f..f..tT...
.........f..f..tT...
........ff.ff..tTt..
...............tT...
"""

FLY_UP = """
..........ddd.............
.........dlddd............
........dddldd............
......yyydldddG...........
.....cyyyyhdddGg..........
....kkeyyyGgddGgg.........
....KkyyyyGggggggGtt......
.....KsyyYhgggggggGTTtt...
......YyyggggggggGGTTTTtt.
......YgggggggGGG....TTT..
.......GGGGGGGG.......TT..
"""

FLY_MID = """
..........................
..........................
..........................
......yyy.................
.....cyyyyh...............
....kkeyyyGg..............
....KkyyyyGggddddddd......
.....KsyyYhgdldldlddd.....
......YyyggGGdddddddGtt...
......YgggggggGGGGGGGTTtt.
.......gggggggggGGG..TTTTt
........GGGGGGGGG.....TTT.
"""

FLY_DOWN = """
..........................
..........................
..........................
......yyy.................
.....cyyyyh...............
....kkeyyyGg..............
....KkyyyyGggg............
.....KsyyYhgggggGG........
......YyyggggggGGGtt......
......YgggggdddGGGGTTtt...
.......gggggdlddGG..TTTTt.
........GGGGddldd.....TTT.
............dldd..........
.............ddd..........
"""


def grid_to_img(grid, w=None, h=None):
    rows = grid.strip("\n").split("\n")
    w = w or max(len(r) for r in rows)
    h = h or len(rows)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row.ljust(w, ".")[:w]):
            col = PALETTE[ch]
            if col:
                img.putpixel((x, y), col + (255,))
    return img


def breathe(base, body_end):
    """Body (rows above body_end) moves up 1 px; feet and tail tip stay put.
    The image must already have empty rows above the head, or the head gets cut."""
    out = Image.new("RGBA", base.size, (0, 0, 0, 0))
    body = base.crop((0, 0, base.width, body_end))
    rest = base.crop((0, body_end, base.width, base.height))
    out.paste(rest, (0, body_end))
    out.alpha_composite(body, (0, -1))
    # fill the 1px gap above the feet with the body's bottom row
    out.alpha_composite(base.crop((0, body_end - 1, base.width, body_end)), (0, body_end - 1))
    return out


def squat(base, body_end):
    """Body sinks 1 px onto the legs (the opposite of breathing in); feet stay on top."""
    out = Image.new("RGBA", base.size, (0, 0, 0, 0))
    body = base.crop((0, 0, base.width, body_end))
    rest = base.crop((0, body_end, base.width, base.height))
    out.alpha_composite(body, (0, 1))
    out.alpha_composite(rest, (0, body_end))
    return out


def pad_rows(img, height):
    """Adds empty rows at the bottom so every frame of an animation has the same height."""
    if img.height >= height:
        return img.crop((0, 0, img.width, height))
    out = Image.new("RGBA", (img.width, height), (0, 0, 0, 0))
    out.paste(img, (0, 0))
    return out


def blink(base):
    """Eye pixel becomes a closed lid (yellow shade)."""
    out = base.copy()
    eye = PALETTE["e"] + (255,)
    lid = PALETTE["Y"] + (255,)
    for y in range(out.height):
        for x in range(out.width):
            if out.getpixel((x, y)) == eye:
                out.putpixel((x, y), lid)
    return out


def pad(img, w, h, top=1):
    """Top-align a fly frame so the head row lands on the same line in every frame."""
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(img, ((w - img.width) // 2, top))
    return out


HEADROOM = 5  # empty rows above Riko's head: room for the crest (also while breathing in) and the sleep Z


# Crest: one feather that curls back, like a cockatiel's. (x, rows above the head top, color)
CREST = [(8, 1, "Y"), (8, 2, "Y"), (8, 3, "Y"), (9, 4, "Y"), (10, 4, "y"), (11, 3, "y")]
# In flight the crest is swept back by the wind.
CREST_FLYING = [(7, 1, "Y"), (8, 1, "Y"), (9, 2, "Y"), (10, 2, "Y"), (11, 2, "y"), (12, 3, "y")]


def add_crest(img, head_top, pixels=CREST):
    """Draws the crest above the head. Never covers other pixels (a raised wing stays in front)."""
    out = img.copy()
    for x, up, ch in pixels:
        if out.getpixel((x, head_top - up))[3] == 0:
            out.putpixel((x, head_top - up), PALETTE[ch] + (255,))
    return out


def pad_top(img, rows):
    out = Image.new("RGBA", (img.width, img.height + rows), (0, 0, 0, 0))
    out.paste(img, (0, rows))
    return out


Z_COLOR = (92, 104, 156, 255)
Z_SHAPE = ["zzzz", "..z.", ".z..", "zzzz"]


def with_z(img, x, y):
    out = img.copy()
    for dy, row in enumerate(Z_SHAPE):
        for dx, ch in enumerate(row):
            if ch == "z" and 0 <= y + dy < out.height:
                out.putpixel((x + dx, y + dy), Z_COLOR)
    return out


# Night: a floppy nightcap with a pom-pom replaces the crest. Rows end on the head's top row.
NIGHTCAP = [
    "...nn...",
    "..nnnN..",
    ".nnnnnNw",
    "wwwwww.w",
]
NIGHTCAP_X = 6
# In flight the cap is swept back.
NIGHTCAP_FLYING = [
    "..nnnnN..",
    "wwwwwnnNw",
]
NIGHTCAP_FLYING_X = 5


def add_cap(img, head_top, rows=NIGHTCAP, x0=NIGHTCAP_X):
    """Draws the nightcap so its bottom row (the white band) sits on the head's top row."""
    out = img.copy()
    top = head_top - len(rows) + 1
    for dy, row in enumerate(rows):
        for dx, ch in enumerate(row):
            if ch != ".":
                out.putpixel((x0 + dx, top + dy), PALETTE[ch] + (255,))
    return out


def build(night=False):
    """All animations. night=True: nightcap instead of crest, and calmer, slower breathing."""
    def headwear(img, head_top=HEADROOM):
        return add_cap(img, head_top) if night else add_crest(img, head_top)

    def headwear_flying(img, head_top):
        return (add_cap(img, head_top, NIGHTCAP_FLYING, NIGHTCAP_FLYING_X) if night
                else add_crest(img, head_top, CREST_FLYING))

    slow = 2 if night else 1                         # night: everything at half speed
    body_end = HEADROOM + 16                         # feet start on this row
    # pad FIRST so breathing has room above the head; the crest lives in that room
    perch = headwear(pad_top(grid_to_img(PERCH), HEADROOM))
    up = breathe(perch, body_end)
    closed = blink(perch)
    closed_up = blink(up)
    # idle: 24 frames at 12 fps = 2 s loop (4 s at night)
    idle = ([perch] * 8 + [up] * 8 + [perch] * 3 + [closed] * 2 + [perch] * 3)
    idle = [f for f in idle for _ in range(slow)]
    # sleep: eyes closed, slower breathing, a Z floats up (36 frames = 3 s loop)
    sleep = []
    for i in range(36):
        body = closed if (i // 18) % 2 == 0 else closed_up
        stage = (i // 9) % 4
        sleep.append(with_z(body, 14, 2 - stage) if stage < 3 else body)

    fw, fh = 26, 16
    fly_head_top = 4   # the head's top row inside a 16-row fly frame
    f_up, f_mid, f_down = (headwear_flying(pad(grid_to_img(g), fw, fh), fly_head_top)
                           for g in (FLY_UP, FLY_MID, FLY_DOWN))
    # body bobs 1 px on the down stroke
    def bob(img, dy):
        out = Image.new("RGBA", img.size, (0, 0, 0, 0))
        out.alpha_composite(img, (0, dy))
        return out
    fly = [f_up, f_up, f_mid, f_mid, bob(f_down, -1), bob(f_down, -1), f_mid, f_mid]
    # carry (cursor thief): flying with legs hanging down, claws gripping the cursor's tip
    carry = [with_claws(f) for f in fly]
    # held: quick nervous flapping while you carry Riko (3 flaps a second)
    h_up = headwear(pad_top(grid_to_img(HELD_UP), HEADROOM))
    h_down = headwear(pad_top(grid_to_img(HELD_DOWN), HEADROOM))
    held = [h_up, h_up, h_down, h_down]

    # land: braking flaps on the final approach
    l_up = pad_rows(headwear(pad_top(grid_to_img(LAND_UP), HEADROOM)), perch.height)
    l_down = pad_rows(headwear(pad_top(grid_to_img(LAND_DOWN), HEADROOM)), perch.height)
    land = [l_up, l_up, l_down, l_down]

    # touchdown (plays once): squat with wings open, rise, wings fold
    flick = grid_to_img(WING_FLICK)
    def with_flick(img, dy=0):
        out = img.copy()
        out.alpha_composite(flick, (0, HEADROOM + dy))
        return out
    low = squat(perch, body_end)
    touchdown = [with_flick(low, 1), with_flick(low, 1), low, with_flick(perch), perch]

    # stretch (plays once, for break reminders): one wing raised high, held, lowered. Twice.
    raised = raised_wing(perch)
    once = [perch] * 2 + [with_flick(perch)] * 2 + [raised] * 10 + [with_flick(perch)] * 2 + [perch] * 4
    stretch = once + once

    # dance (music playing): bob down and up on the beat, a wing flick every other beat. 120 BPM.
    dance = [low] * 3 + [perch] * 3 + [with_flick(low, 1)] * 3 + [up] * 3
    # dance_fast: the same moves at 180 BPM, with both bounces flicking the wing
    dance_fast = [low] * 2 + [up] * 2 + [with_flick(low, 1)] * 2 + [with_flick(up)] * 2

    # tired (CPU busy): fluffed up, slow heavy blinks, a sweat drop slides down. 3 s loop.
    puff = fluffed(perch)
    puff_closed = blink(puff)
    tired = []
    for i in range(36):
        body = puff_closed if 12 <= i % 18 < 16 else puff
        tired.append(with_sweat(body, HEADROOM + 1 + i // 2) if i < 12 else body)

    # droopy (low battery): crouched, eyes almost always shut, slow breaths, a quick peek now and then.
    low_closed = blink(low)
    droopy = [low_closed] * 18 + [closed] * 18 + [low] * 3 + [low_closed] + [low] * 2
    droopy = [f for f in droopy for _ in range(slow)]

    # focus: glasses on, typing on a tiny laptop, screen glow flickers, blinks now and then (2 s loop)
    smart = with_glasses(perch, HEADROOM)
    smart_closed = blink(smart)
    def desk(img, glow=SCREEN_GLOW, tap=None):
        return with_laptop(img, HEADROOM, glow, tap)
    focus = ([desk(smart)] * 3 + [desk(smart, tap=5)] * 2 + [desk(smart)] + [desk(smart, SCREEN_GLOW_2, tap=4)] * 2
             + [desk(smart)] * 3 + [desk(smart, tap=5)] + [desk(smart)] + [desk(smart, SCREEN_GLOW_2, tap=4)]
             + [desk(smart)] * 4 + [desk(smart_closed)] * 2 + [desk(smart, SCREEN_GLOW_2)] * 4)

    # preen (flock): lean toward the other bird and nibble its feathers, then a tiny heart. Faces left.
    lean1, lean2 = lean(perch, 1, 0), lean(perch, 1, 1)
    nibble = [lean1] * 3 + [lean2] * 2 + [lean1] * 2 + [lean2] * 2
    preen = [perch] * 3 + nibble * 3 + [with_heart(perch, 3, HEADROOM - 4)] * 8 + [perch] * 3
    # bump (flock, plays once): lean in, a quick head bump, a little sparkle, back up
    bump = ([perch] * 2 + [lean1] * 2 + [lean(perch, 2, 0)] * 3 + [with_spark(lean1, 1, HEADROOM)] * 4
            + [lean1] * 2 + [perch] * 3)

    # stare (mischief): big round eyes fixed on you, a slow blink now and then. 3 s loop.
    wide = big_eyes(perch)
    stare = [wide] * 20 + [closed] * 2 + [wide] * 14
    # tap (mischief): pecks the inside of your screen three times; little tap lines pop out.
    lean2 = lean(perch, 2, 0)
    knock = [lean1] * 2 + [with_tap_lines(lean2)] * 2 + [lean1] + [perch] * 2
    tap = [perch] * 3 + knock * 3 + [perch] * 4
    # giggle: eyes squeezed shut, quick little bounces
    low_closed = blink(low)
    giggle = ([closed] * 2 + [low_closed] * 2) * 5 + [perch] * 2

    # walk: a little waddle. Feet take turns stepping forward, the body bobs on each step.
    step_a = step(perch, front=-1, back=0)
    step_b = step(perch, front=0, back=-1)
    walk = [step_a] * 2 + [step(up, front=-1, back=-1)] * 2 + [step_b] * 2 + [up] * 2

    # pet: eyes closed, leaning into your cursor, little hearts float up (2 s loop)
    blissful = blink(lean1)
    pet = []
    for i in range(24):
        rise = (i % 12) // 3                           # a heart rises 4 steps, every second
        side = 2 if (i // 12) % 2 == 0 else 13         # one heart on each side, taking turns
        pet.append(with_heart(blissful, side, HEADROOM - 1 - rise))
    # huff (annoyed): a quick indignant "!" above the head, feathers puffed
    puffed = fluffed(perch)
    huff = [with_bang(puffed)] * 10 + [with_bang(blink(puffed))] * 2 + [with_bang(puffed)] * 12
    # sulk: crouched, head down, eyes shut, an occasional peek
    sulk_closed = blink(low)
    sulk = [sulk_closed] * 30 + [low] * 3 + [sulk_closed] * 9

    return {"focus": focus, "idle": idle, "preen": preen, "bump": bump, "walk": walk, "carry": carry,
            "pet": pet, "huff": huff, "sulk": sulk,
            "stare": stare, "tap": tap, "giggle": giggle, "sleep": sleep, "fly": fly, "held": held, "land": land,
            "touchdown": touchdown, "stretch": stretch, "dance": dance, "dance_fast": dance_fast, "tired": tired, "droopy": droopy}


def lean(img, dx, dy):
    """The head and chest lean dx pixels forward (left) and dy down; the legs stay put."""
    cut = HEADROOM + 8                                  # rows above this move
    top = img.crop((0, 0, img.width, cut))
    out = img.copy()
    out.paste((0, 0, 0, 0), (0, 0, img.width, cut))
    out.alpha_composite(top, (-dx, dy))
    return out


CARRY_H = 19          # carry frames are taller than fly frames: room for the dangling legs
CLAW = (12, 16)       # the point between the claws (the cursor's tip goes here)


def with_claws(fly_frame):
    """A flying frame with two legs hanging from the belly and claws curled around a point."""
    out = Image.new("RGBA", (fly_frame.width, CARRY_H), (0, 0, 0, 0))
    out.alpha_composite(fly_frame, (0, 0))
    foot = PALETTE["f"] + (255,)
    cx, cy = CLAW

    def put(x, y):
        if out.getpixel((x, y))[3] == 0:      # legs stay behind the wings
            out.putpixel((x, y), foot)

    for leg_x in (cx - 1, cx + 1):
        # from just under the belly down to the claws
        top = max((y for y in range(0, 14) if fly_frame.getpixel((leg_x, y))[3]), default=11) + 1
        for y in range(top, cy - 1):
            put(leg_x, y)
    # claws: toes spread, then curl in around the cursor's tip
    for x, y in ((cx - 2, cy - 1), (cx - 1, cy - 1), (cx + 1, cy - 1), (cx + 2, cy - 1),
                 (cx - 2, cy), (cx + 2, cy), (cx - 1, cy + 1), (cx + 1, cy + 1)):
        put(x, y)
    return out


FEET_ROW = HEADROOM + 16   # the feet in the standing pose


def step(img, front, back):
    """Moves the front foot (x < 10) and the back foot (x >= 10) sideways by a pixel."""
    out = img.copy()
    foot = PALETTE["f"] + (255,)
    feet = [x for x in range(out.width) if out.getpixel((x, FEET_ROW)) == foot]
    for x in feet:
        out.putpixel((x, FEET_ROW), (0, 0, 0, 0))
    for x in feet:
        nx = x + (front if x < 10 else back)
        out.putpixel((nx, FEET_ROW), foot)
    return out


EYE_ROW = HEADROOM + 3   # the eye in the standing pose
EYE_X = 6


def big_eyes(img):
    """Wide 2x2 eyes with a white shine, for staring."""
    out = img.copy()
    dark = PALETTE["e"] + (255,)
    for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
        out.putpixel((EYE_X + dx, EYE_ROW + dy), dark)
    out.putpixel((EYE_X + 1, EYE_ROW), (255, 255, 255, 255))
    return out


TAP_COLOR = (150, 190, 240, 255)


def with_tap_lines(img):
    """Three tiny lines in front of the beak: the "tik" of a tap on the glass."""
    out = img.copy()
    y = EYE_ROW + 1
    for px, py in ((1, y - 2), (0, y), (1, y + 2)):
        if out.getpixel((px, py))[3] == 0:
            out.putpixel((px, py), TAP_COLOR)
    return out


BANG_COLOR = (226, 72, 64, 255)


def with_bang(img):
    """A tiny red "!" above the head."""
    out = img.copy()
    x = 12
    for y in (0, 1, 2):
        out.putpixel((x, y), BANG_COLOR)
    out.putpixel((x, 4), BANG_COLOR)
    return out


HEART = ["h.h", "hhh", ".h."]
HEART_COLOR = (242, 120, 140, 255)


def with_heart(img, x, y):
    out = img.copy()
    for dy, row in enumerate(HEART):
        for dx, ch in enumerate(row):
            if ch == "h" and 0 <= y + dy < out.height:
                out.putpixel((x + dx, y + dy), HEART_COLOR)
    return out


def with_spark(img, x, y):
    out = img.copy()
    for px, py in ((x, y - 1), (x - 1, y), (x + 1, y), (x, y + 1)):
        if 0 <= px < out.width and 0 <= py < out.height and out.getpixel((px, py))[3] == 0:
            out.putpixel((px, py), (255, 214, 90, 255))
    return out


# ---------------------------------------------------------------- Riko's colors
# The drawings above use the original green palette. Riko is recolored to a gray cockatiel look:
# gray body, a strong yellow crest, a faded yellow touch on top of the head, light gray face,
# orange-red cheeks, gray tail with a yellow tip.
RIKO_GRAY = {
    "h": (222, 222, 228), "g": (184, 184, 192), "G": (146, 146, 156),
    "d": (108, 108, 118), "l": (156, 156, 166),
    "t": (150, 150, 160), "T": (112, 112, 122),
    "s": (238, 104, 56),
}
RIKO_FACE = {"y": (228, 228, 234), "Y": (200, 200, 208)}
RIKO_YELLOW = (255, 214, 40, 255)        # the crest: strong yellow
RIKO_HEAD_TINT = (246, 232, 168, 255)    # just the top of the head: a soft, faded yellow


def grayify(frame, head_top, flying=False):
    """Recolors one frame. Strong yellow on the crest (above head_top), a faded yellow on the
    head's top 2 rows, light gray for the rest of the face."""
    swap = {PALETTE[k] + (255,): v + (255,) for k, v in RIKO_GRAY.items()}
    face = {PALETTE[k] + (255,): v + (255,) for k, v in RIKO_FACE.items()}
    out = frame.copy()
    px = out.load()
    w, h = out.size
    tail = []
    for y in range(h):
        for x in range(w):
            p = px[x, y]
            if p in face:
                px[x, y] = (RIKO_YELLOW if y < head_top else
                            RIKO_HEAD_TINT if y < head_top + 2 else face[p])
            elif p in swap:
                px[x, y] = swap[p]
                if p[:3] in (PALETTE["t"], PALETTE["T"]):
                    tail.append((x, y))
    # Tail tip: the last 2 rows of the tail (standing) or its last 2 columns (flying, tail points right).
    if tail:
        if flying:
            end = max(x for x, _ in tail)
            tip = [(x, y) for x, y in tail if x >= end - 1]
        else:
            end = max(y for _, y in tail)
            tip = [(x, y) for x, y in tail if y >= end - 1]
        for x, y in tip:
            px[x, y] = RIKO_YELLOW
    return out


def gray_animation(name, frames):
    flying = frames[0].width == 26          # fly frames are 26 x 16, the head's top is row 4
    head_top = 4 if flying else HEADROOM
    return [grayify(f, head_top, flying) for f in frames]


# ---------------------------------------------------------------- the white friend
# Same drawings, recolored: all white with a pale blue tail. A very pale blue-gray rim keeps
# the white bird visible on white windows.
FRIEND_COLORS = {
    "h": (255, 255, 255), "g": (243, 245, 250), "G": (214, 220, 232),
    "d": (205, 212, 226), "l": (228, 233, 242),
    "y": (250, 251, 254), "Y": (226, 231, 241),
    "s": (176, 196, 232),
    "t": (168, 212, 238), "T": (124, 178, 216),
}
FRIEND_RIM = (190, 200, 220, 255)


def whiten(frame):
    swap = {PALETTE[k] + (255,): v + (255,) for k, v in FRIEND_COLORS.items()}
    out = frame.copy()
    px = out.load()
    w, h = out.size
    for y in range(h):
        for x in range(w):
            px[x, y] = swap.get(px[x, y], px[x, y])
    # pale rim: transparent pixels touching a white feather pixel
    feathers = set(swap.values())
    src = out.copy().load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3]:
                continue
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny] in feathers and src[nx, ny][:3] in (
                        FRIEND_COLORS["h"], FRIEND_COLORS["g"], FRIEND_COLORS["y"]):
                    px[x, y] = FRIEND_RIM
                    break
    return out


SWEAT = (150, 200, 245, 255)
SWEAT_SHINE = (225, 240, 255, 255)


def fluffed(img):
    """Feathers puffed out: one extra pixel on the chest and the back of the body."""
    out = img.copy()
    chest, back = PALETTE["h"] + (255,), PALETTE["G"] + (255,)
    for y in range(HEADROOM + 7, HEADROOM + 15):
        xs = [x for x in range(img.width) if img.getpixel((x, y))[3]]
        if not xs:
            continue
        if xs[0] > 0:
            out.putpixel((xs[0] - 1, y), chest)
        if HEADROOM + 8 <= y <= HEADROOM + 13 and xs[-1] + 1 < img.width:
            out.putpixel((xs[-1] + 1, y), back)
    return out


def with_sweat(img, y):
    """A sweat drop behind the head, at height y (it slides down over the frames)."""
    out = img.copy()
    x = 13
    out.putpixel((x, y), SWEAT_SHINE)
    out.putpixel((x, y + 1), SWEAT)
    return out


GLASSES = (150, 96, 62, 255)
LENS_GLINT = (215, 235, 250, 255)
LAPTOP = (178, 182, 196, 255)
LAPTOP_DARK = (128, 132, 150, 255)
SCREEN_GLOW = (140, 210, 255, 255)
SCREEN_GLOW_2 = (190, 235, 255, 255)
WING_TIP = PALETTE["d"] + (255,)


def _put(img, points, color):
    for x, y in points:
        img.putpixel((x, y), color)


def with_glasses(img, head_top):
    """Thin study glasses: a top bar and front edge, with a glint on the lens. The eye stays visible."""
    out = img.copy()
    h = head_top
    _put(out, [(5, h + 2), (6, h + 2), (7, h + 2), (8, h + 2), (5, h + 3), (5, h + 4)], GLASSES)
    _put(out, [(7, h + 3)], LENS_GLINT)
    return out


def with_laptop(img, head_top, glow=SCREEN_GLOW, tap=None):
    """A tiny laptop on the perch in front of Riko. tap = x of the wing tip pressing a key."""
    out = img.copy()
    h = head_top
    _put(out, [(x, h + 16) for x in range(1, 8)], LAPTOP_DARK)
    _put(out, [(x, h + 15) for x in range(3, 8)], LAPTOP)
    _put(out, [(1, h + 10), (1, h + 11), (2, h + 12), (2, h + 13), (2, h + 14), (2, h + 15)], LAPTOP_DARK)
    _put(out, [(2, h + 10), (2, h + 11), (3, h + 12), (3, h + 13), (3, h + 14)], LAPTOP)
    _put(out, [(4, h + 13), (4, h + 14)], glow)
    if tap is not None:
        _put(out, [(tap, h + 14), (tap + 1, h + 14)], WING_TIP)
    return out


def raised_wing(perch):
    """The standing pose with one wing stretched up high (taken from the landing pose's wing)."""
    wing = pad_top(grid_to_img(LAND_UP), HEADROOM)
    out = perch.copy()
    for y in range(HEADROOM, HEADROOM + 7):
        for x in range(12, wing.width):
            px = wing.getpixel((x, y))
            if px[3] and px[:3] in (PALETTE["d"], PALETTE["l"]):
                out.putpixel((x, y), px)
    return out


# Anchor = the point that sits on the perch (feet), in frame pixels.
FEET_Y = HEADROOM + 17   # bottom of the feet in standing frames
ANCHORS = {"idle": (10, FEET_Y), "sleep": (10, FEET_Y), "fly": (12, 13), "held": (10, FEET_Y),
           "land": (10, FEET_Y), "touchdown": (10, FEET_Y), "stretch": (10, FEET_Y),
           "focus": (10, FEET_Y), "preen": (10, FEET_Y), "bump": (10, FEET_Y),
           "stare": (10, FEET_Y), "tap": (10, FEET_Y), "giggle": (10, FEET_Y), "walk": (10, FEET_Y), "carry": CLAW,
           "pet": (10, FEET_Y), "huff": (10, FEET_Y), "sulk": (10, FEET_Y), "dance": (10, FEET_Y), "dance_fast": (10, FEET_Y), "tired": (10, FEET_Y), "droopy": (10, FEET_Y)}


def export(anims):
    SPRITES.mkdir(parents=True, exist_ok=True)
    meta = {"fps": 12, "animations": {}}
    for name, frames in anims.items():
        w, h = frames[0].size
        unique, order = [], []
        for f in frames:
            key = f.tobytes()
            idx = next((i for i, u in enumerate(unique) if u.tobytes() == key), None)
            if idx is None:
                unique.append(f)
                idx = len(unique) - 1
            order.append(idx)
        sheet = Image.new("RGBA", (w * len(unique), h), (0, 0, 0, 0))
        for i, f in enumerate(unique):
            sheet.paste(f, (i * w, 0))
        # The app scales the 1x sheet itself (nearest-neighbour, whole numbers only).
        # 2x-4x copies are for previews and the README.
        for scale in (1, 2, 3, 4):
            sheet.resize((sheet.width * scale, sheet.height * scale), Image.NEAREST).save(
                SPRITES / f"riko_{name}_{scale}x.png")
        ax, ay = ANCHORS[name.removesuffix("_night").removeprefix("friend_")]
        meta["animations"][name] = {"sheet": f"riko_{name}_1x.png", "frame_width": w, "frame_height": h,
                                    "frames": len(unique), "order": order, "anchor_x": ax, "anchor_y": ay}
    (SPRITES / "riko_sprites.json").write_text(json.dumps(meta, indent=2))


def preview_gif(anims):
    scale = 8
    bg = (250, 214, 176)
    W, H = 860, 330
    f_name = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-SemiBold.otf", 22)
    f_small = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-Regular.otf", 15)
    n = 48  # 4 s at 12 fps
    out = []
    for i in range(n):
        frame = Image.new("RGBA", (W, H), bg + (255,))
        d = ImageDraw.Draw(frame)
        idle = anims["idle"][i % len(anims["idle"])]
        fly = anims["fly"][i % len(anims["fly"])]
        bi = idle.resize((idle.width * scale, idle.height * scale), Image.NEAREST)
        bf = fly.resize((fly.width * scale, fly.height * scale), Image.NEAREST)
        frame.alpha_composite(bi, (150 - bi.width // 2, 260 - bi.height))
        frame.alpha_composite(bf, (440 - bf.width // 2, 220 - bf.height))
        held = anims["held"][i % len(anims["held"])]
        bh = held.resize((held.width * scale, held.height * scale), Image.NEAREST)
        frame.alpha_composite(bh, (700 - bh.width // 2, 260 - bh.height))
        d.text((110, 280), "Idle", font=f_name, fill=(70, 48, 36))
        d.text((110, 306), "breathe + blink", font=f_small, fill=(122, 92, 70))
        d.text((400, 280), "Fly", font=f_name, fill=(70, 48, 36))
        d.text((400, 306), "wing flap", font=f_small, fill=(122, 92, 70))
        d.text((660, 280), "Held", font=f_name, fill=(70, 48, 36))
        d.text((660, 306), "picked up", font=f_small, fill=(122, 92, 70))
        out.append(frame.convert("RGB").convert("P", palette=Image.ADAPTIVE, colors=64))
    out[0].save(PREVIEW / "riko_anim_preview.gif", save_all=True, append_images=out[1:],
                duration=83, loop=0, disposal=2)


def flock_preview(anims, gray):
    """A still of Riko and its white friend side by side, for checking the colors."""
    scale = 8
    out = Image.new("RGBA", (420, 260), (232, 236, 244, 255))
    riko = gray["idle"][0]
    friend = whiten(anims["idle"][0]).transpose(Image.FLIP_LEFT_RIGHT)
    for img, x in ((riko, 40), (friend, 220)):
        big = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
        out.alpha_composite(big, (x, 20))
    preen = whiten(anims["preen"][5])
    out.save(PREVIEW / "flock_preview.png")
    big = preen.resize((preen.width * 4, preen.height * 4), Image.NEAREST)
    sheet = Image.new("RGBA", (big.width + 20, big.height + 20), (255, 255, 255, 255))
    sheet.alpha_composite(big, (10, 10))
    sheet.save(PREVIEW / "friend_on_white.png")


def export_icon():
    """App + tray icon. Small sizes use the head only, so it stays readable at 16 px."""
    icon_dir = ROOT / "assets" / "icon"
    icon_dir.mkdir(parents=True, exist_ok=True)
    bird = grayify(grid_to_img(PERCH), 0)  # 20 x 20, no crest

    def square(img, size, scale):
        big = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
        out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        out.paste(big, ((size - big.width) // 2, (size - big.height) // 2), big)
        return out

    head = bird.crop((2, 0, 14, 10))  # 12 x 10
    images = [square(head, 16, 1), square(head, 24, 2), square(head, 32, 2),
              square(bird, 48, 2), square(bird, 64, 3), square(bird, 256, 12)]
    images[-1].save(icon_dir / "riko.ico", format="ICO", sizes=[im.size for im in images],
                    append_images=images[:-1])
    images[-1].save(icon_dir / "riko_256.png")


if __name__ == "__main__":
    a = build()
    night = build(night=True)
    original = {**a, **{f"{name}_night": frames for name, frames in night.items()}}
    friend = {f"friend_{name}": [whiten(f) for f in frames] for name, frames in original.items()}
    riko = {name: gray_animation(name, frames) for name, frames in original.items()}
    export({**riko, **friend})
    gray_day = {name: riko[name] for name in a}
    flock_preview(a, gray_day)
    export_icon()
    preview_gif(gray_day)
    print("done")
