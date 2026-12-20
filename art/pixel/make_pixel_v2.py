"""Riko pixel art v2, in the style of the user's reference: chunky pixels, no dark outline,
flat color blocks with 2-3 shades, perched on a branch, facing left."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).parent

PALETTE = {
    ".": None,
    # body greens
    "h": (196, 232, 132),   # highlight
    "g": (146, 204, 96),    # green
    "G": (96, 156, 74),     # shade
    # wing
    "d": (72, 122, 66),     # wing dark
    "l": (118, 168, 84),    # wing feather texture
    # face
    "y": (252, 232, 128),   # yellow
    "Y": (232, 196, 82),    # yellow shade
    "e": (36, 36, 44),      # eye
    "k": (244, 156, 74),    # beak
    "K": (204, 112, 52),    # beak shade
    "c": (126, 176, 234),   # cere
    "s": (78, 118, 206),    # cheek spot
    # tail
    "t": (92, 172, 196),
    "T": (58, 128, 160),
    # feet + branch
    "f": (232, 140, 64),
    "n": (184, 132, 84),    # branch highlight
    "r": (150, 100, 60),    # branch
    "R": (108, 70, 42),     # branch shade
}

# A: upright, like an owl on a perch
A = """
......yyyy..........
.....yyyyyyh........
....cyyyyyyGg.......
...kkeyyyyyGgg......
...KkyyyyyYGgg......
....Ksyyyyhggg......
.....YyyyggGGgg.....
.....Yyygggdddgg....
.....hggggdldddG....
.....hgggGddldddG...
.....gggGdlddlddG...
.....gggGddlddldG...
.....ggGGdlddlddG...
.....gGGGdddddddG...
......GGGGdddddGt...
.......GGGGGGGGtt...
.......ff..ff..tT...
..nnnnnffnnffnntTnn.
..rrrrrrrrrrrrrtTrr.
..RRRRRRRRRRRRRtTRR.
..............tTt...
..............tT....
.............tTt....
.............tT.....
"""

# B: leaning forward, long body and tail, like it is about to take off
B = """
.....yyyy.................
....cyyyyyh...............
...kkeyyyyGg..............
...KkyyyyyGgg.............
....KsyyyYhggg............
.....YyyyggGGhhh..........
......YggggdddddddGg......
......hgggdldldldlddGG....
......hggGdddlddddldGGtt..
.......ggGddldlddddGGGTTtt
........GGGddddddddGGTTTTt
.........GGGGGGGGGGG...TTT
...........ff...ff......TT
....nnnnnnnffnnnffnnnn....
....rrrrrrrrrrrrrrrrrr....
....RRRRRRRRRRRRRRRRRR....
"""

# C: chubby and round, like a fluffed-up budgie in the cold
C = """
.......yyyyy.......
.....yyyyyyyyh.....
....cyyyyyyyyGg....
...kkeyyyyyyyGgg...
...KkyyyyyyyYGggg..
....KsyyyyyyhGggg..
.....YyyyyyghgdddG.
....hYgggggGdldddG.
....hgggggGdddlddGG
....hgggggGdldddlGG
....ggggggGddlddGGt
.....ggggGGdddddGtt
......GGGGGGGGGGtTt
.......ff...ff..tTT
..nnnnnffnnnffnntTn
..rrrrrrrrrrrrrrtTr
..RRRRRRRRRRRRRRtTR
...............tT..
"""

DESIGNS = [
    ("A", "Upright", "sits tall on the branch", A),
    ("B", "Leaning", "long body and tail, ready to fly", B),
    ("C", "Chubby", "round and fluffed up", C),
]


def to_image(grid):
    rows = grid.strip("\n").split("\n")
    w = max(len(r) for r in rows)
    img = Image.new("RGBA", (w, len(rows)), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row.ljust(w, ".")):
            col = PALETTE[ch]
            if col:
                img.putpixel((x, y), col + (255,))
    return img


def main():
    W, H = 1200, 640
    bg = (250, 214, 176)
    sheet = Image.new("RGB", (W, H), bg)
    d = ImageDraw.Draw(sheet)
    f_title = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-SemiBold.otf", 34)
    f_name = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-SemiBold.otf", 26)
    f_small = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-Regular.otf", 17)
    ink, quiet = (70, 48, 36), (122, 92, 70)
    d.text((48, 32), "Riko, pixel art v2: pick a pose", font=f_title, fill=ink)
    col_w = W // 3
    for i, (key, name, desc, grid) in enumerate(DESIGNS):
        img = to_image(grid)
        img.save(OUT / f"riko_v2_{key}_1x.png")
        x0 = i * col_w
        scale = 260 // max(img.size)
        big = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
        sheet.paste(big, (x0 + (col_w - big.width) // 2, 100 + (280 - big.height) // 2), big)
        d.text((x0 + 48, 408), f"{key}  {name}", font=f_name, fill=ink)
        d.text((x0 + 48, 444), desc, font=f_small, fill=quiet)
        # real size (3x) on a window edge
        sm = img.resize((img.width * 3, img.height * 3), Image.NEAREST)
        edge_y = 580
        d.rounded_rectangle((x0 + 48, edge_y - 40, x0 + col_w - 48, edge_y + 22), radius=10, fill=(246, 244, 240))
        d.rectangle((x0 + 48, edge_y - 40, x0 + col_w - 48, edge_y - 24), fill=(222, 226, 234))
        sheet.paste(sm, (x0 + col_w - 48 - sm.width - 24, edge_y - 40 - sm.height + 3 * 3), sm)
        d.text((x0 + 60, edge_y - 14), "real size (3x), on a window", font=f_small, fill=(140, 136, 150))
    sheet.save(OUT / "riko_pixel_v2.png")
    print("saved")


if __name__ == "__main__":
    main()
