"""Riko concept art: 3 design variations as SVG, rendered to PNG with rsvg-convert,
then combined into one comparison sheet."""
import subprocess
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).parent

# Shared pastel palette
GREEN = "#A9DB8C"
GREEN_DEEP = "#86C46E"
GREEN_DARK = "#6FA95C"
YELLOW = "#F8E79A"
YELLOW_DEEP = "#EFD677"
BLUE_CHEEK = "#9DC3EC"
CERE = "#B9D3F2"
BEAK = "#F3C58E"
BEAK_DEEP = "#E3AD72"
EYE = "#3A3846"
FEET = "#EBB0A6"
BLUSH = "#F7B6B0"
BRANCH = "#C9A98A"
TAIL = "#7FBFA8"
TAIL_DEEP = "#68A893"


def defs(prefix):
    return f"""
  <defs>
    <radialGradient id="{prefix}body" cx="0.38" cy="0.3" r="0.8">
      <stop offset="0" stop-color="#C4E8AE"/>
      <stop offset="0.55" stop-color="{GREEN}"/>
      <stop offset="1" stop-color="{GREEN_DEEP}"/>
    </radialGradient>
    <radialGradient id="{prefix}face" cx="0.6" cy="0.35" r="0.75">
      <stop offset="0" stop-color="#FFF4C4"/>
      <stop offset="0.6" stop-color="{YELLOW}"/>
      <stop offset="1" stop-color="{YELLOW_DEEP}"/>
    </radialGradient>
    <radialGradient id="{prefix}wing" cx="0.4" cy="0.25" r="0.9">
      <stop offset="0" stop-color="{GREEN_DEEP}"/>
      <stop offset="1" stop-color="{GREEN_DARK}"/>
    </radialGradient>
    <radialGradient id="{prefix}blush" cx="0.5" cy="0.5" r="0.5">
      <stop offset="0" stop-color="{BLUSH}" stop-opacity="0.75"/>
      <stop offset="1" stop-color="{BLUSH}" stop-opacity="0"/>
    </radialGradient>
    <filter id="{prefix}soft" x="-20%" y="-20%" width="140%" height="140%">
      <feGaussianBlur stdDeviation="2.2"/>
    </filter>
  </defs>"""


def eye(cx, cy, r):
    return f"""
  <circle cx="{cx}" cy="{cy}" r="{r}" fill="{EYE}"/>
  <circle cx="{cx + r*0.35:.1f}" cy="{cy - r*0.38:.1f}" r="{r*0.38:.1f}" fill="#FFFFFF"/>
  <circle cx="{cx - r*0.3:.1f}" cy="{cy + r*0.35:.1f}" r="{r*0.16:.1f}" fill="#FFFFFF" opacity="0.7"/>"""


def branch(y):
    return f"""
  <rect x="40" y="{y}" width="176" height="12" rx="6" fill="{BRANCH}"/>
  <rect x="40" y="{y}" width="176" height="4" rx="2" fill="#DCC2A8" opacity="0.8"/>"""


def feet(xs, y):
    s = ""
    for x in xs:
        s += f"""
  <path d="M{x-8} {y+2} Q{x-7} {y-5} {x} {y-6} Q{x+7} {y-5} {x+8} {y+2}" fill="none" stroke="{FEET}" stroke-width="4.5" stroke-linecap="round"/>"""
    return s


def shadow(cx, y, rx):
    return f'<ellipse cx="{cx}" cy="{y}" rx="{rx}" ry="5" fill="#5B4A3A" opacity="0.12"/>'


# ---------------------------------------------------------------- A: Puffball
def design_a():
    p = "a"
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">
{defs(p)}
  <clipPath id="aclip"><circle cx="124" cy="146" r="72"/></clipPath>
  {shadow(124, 226, 60)}
  <!-- tail -->
  <path d="M70 186 Q40 214 34 240 Q56 232 84 204 Z" fill="{TAIL_DEEP}"/>
  <path d="M80 190 Q58 222 58 246 Q76 232 94 204 Z" fill="{TAIL}"/>
  {branch(220)}
  {feet([108, 136], 222)}
  <!-- body -->
  <circle cx="124" cy="146" r="72" fill="url(#abody)"/>
  <!-- face -->
  <g clip-path="url(#aclip)">
    <ellipse cx="166" cy="118" rx="52" ry="48" fill="url(#aface)"/>
    <!-- crown waves -->
    <g fill="none" stroke="{GREEN_DARK}" stroke-width="2.6" stroke-linecap="round" opacity="0.55">
      <path d="M92 92 q8 -7 16 0"/>
      <path d="M106 84 q8 -7 16 0"/>
      <path d="M96 104 q8 -7 16 0"/>
    </g>
  </g>
  <!-- wing -->
  <path d="M74 130 Q86 108 112 116 Q140 128 138 168 Q132 196 104 200 Q76 196 70 168 Q66 146 74 130 Z" fill="url(#awing)"/>
  <g fill="none" stroke="{YELLOW}" stroke-width="2.4" stroke-linecap="round" opacity="0.8">
    <path d="M84 142 q10 8 20 0"/>
    <path d="M96 158 q10 8 20 0"/>
    <path d="M86 172 q10 8 20 0"/>
    <path d="M100 186 q9 7 18 0"/>
  </g>
  <!-- blush, cheek spot -->
  <ellipse cx="178" cy="140" rx="14" ry="10" fill="url(#ablush)"/>
  <ellipse cx="174" cy="146" rx="5" ry="3.6" fill="{BLUE_CHEEK}"/>
  {eye(162, 112, 9)}
  <!-- cere + beak -->
  <ellipse cx="186" cy="113" rx="7" ry="5" fill="{CERE}"/>
  <path d="M182 116 Q198 114 198 128 Q196 138 186 136 Q184 126 182 116 Z" fill="{BEAK}"/>
  <path d="M186 132 Q192 136 196 130" fill="none" stroke="{BEAK_DEEP}" stroke-width="1.6" stroke-linecap="round"/>
</svg>"""


# --------------------------------------------------------- B: Classic budgie
def design_b():
    p = "b"
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">
{defs(p)}
  {shadow(126, 226, 46)}
  <!-- long tail -->
  <path d="M96 182 Q62 226 40 250 Q70 240 108 196 Z" fill="{TAIL_DEEP}"/>
  <path d="M104 186 Q80 232 70 254 Q94 236 116 198 Z" fill="{TAIL}"/>
  {branch(220)}
  {feet([116, 140], 222)}
  <!-- body -->
  <ellipse cx="128" cy="158" rx="50" ry="62" transform="rotate(-16 128 158)" fill="url(#bbody)"/>
  <g transform="translate(-4 10)">
  <!-- head -->
  <circle cx="152" cy="88" r="42" fill="url(#bbody)"/>
  <clipPath id="bhead"><circle cx="152" cy="88" r="42"/></clipPath>
  <g clip-path="url(#bhead)">
    <ellipse cx="178" cy="98" rx="40" ry="50" fill="url(#bface)"/>
    <!-- head bars -->
    <g fill="none" stroke="#5E7A4C" stroke-width="2.6" stroke-linecap="round" opacity="0.55">
      <path d="M118 66 q7 -6 14 0"/>
      <path d="M126 56 q7 -6 14 0"/>
      <path d="M114 80 q7 -6 14 0"/>
      <path d="M122 92 q7 -6 14 0"/>
      <path d="M112 102 q7 -6 14 0"/>
    </g>
  </g>
  <!-- throat dots -->
  <g fill="#3F4A3A" opacity="0.5">
    <circle cx="168" cy="126" r="2.6"/><circle cx="180" cy="124" r="2.6"/><circle cx="156" cy="124" r="2.4"/>
  </g>
  </g>
  <!-- wing -->
  <path d="M94 128 Q110 112 132 122 Q152 136 146 172 Q138 200 112 206 Q88 202 84 176 Q80 148 94 128 Z" fill="url(#bwing)"/>
  <g fill="none" stroke="{YELLOW}" stroke-width="2.6" stroke-linecap="round" opacity="0.9">
    <path d="M98 144 q10 9 20 0"/><path d="M116 140 q9 8 18 0"/>
    <path d="M94 162 q10 9 20 0"/><path d="M114 158 q10 9 20 0"/>
    <path d="M100 180 q10 9 20 0"/><path d="M120 176 q9 8 18 0"/>
  </g>
  <g fill="none" stroke="#4E6B40" stroke-width="1.6" stroke-linecap="round" opacity="0.45">
    <path d="M98 148 q10 9 20 0"/><path d="M94 166 q10 9 20 0"/><path d="M100 184 q10 9 20 0"/>
  </g>
  <g transform="translate(-4 10)">
  <!-- cheek spot -->
  <ellipse cx="174" cy="110" rx="6" ry="4.5" fill="#8DA7E6"/>
  {eye(160, 80, 7.5)}
  <!-- cere + beak -->
  <ellipse cx="184" cy="84" rx="7" ry="5" fill="{CERE}"/>
  <path d="M180 87 Q196 86 196 100 Q194 110 184 107 Q182 97 180 87 Z" fill="{BEAK}"/>
  <path d="M184 104 Q190 108 194 102" fill="none" stroke="{BEAK_DEEP}" stroke-width="1.6" stroke-linecap="round"/>
  </g>
</svg>"""


# ------------------------------------------------------------- C: Mochi
def design_c():
    p = "c"
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">
{defs(p)}
  {shadow(128, 226, 62)}
  <!-- stub tail -->
  <path d="M66 190 Q44 206 40 222 Q60 220 80 204 Z" fill="{TAIL}"/>
  {branch(220)}
  {feet([112, 144], 222)}
  <!-- egg body -->
  <path d="M128 64 C178 64 198 120 198 160 C198 200 168 220 128 220 C88 220 58 200 58 160 C58 120 78 64 128 64 Z" fill="url(#cbody)"/>
  <clipPath id="cclip"><path d="M128 64 C178 64 198 120 198 160 C198 200 168 220 128 220 C88 220 58 200 58 160 C58 120 78 64 128 64 Z"/></clipPath>
  <g clip-path="url(#cclip)">
    <ellipse cx="150" cy="122" rx="56" ry="50" fill="url(#cface)"/>
  </g>
  <!-- feather tuft -->
  <path d="M120 68 Q114 48 126 44 Q124 56 132 66 Z" fill="{GREEN_DEEP}"/>
  <path d="M130 66 Q132 50 144 50 Q136 58 138 68 Z" fill="{GREEN}"/>
  <!-- tiny wing -->
  <path d="M74 150 Q82 132 100 140 Q112 152 106 176 Q98 192 82 186 Q68 172 74 150 Z" fill="url(#cwing)"/>
  <!-- blush -->
  <ellipse cx="108" cy="140" rx="14" ry="9" fill="url(#cblush)"/>
  <ellipse cx="184" cy="140" rx="12" ry="9" fill="url(#cblush)"/>
  {eye(132, 116, 11)}
  {eye(172, 116, 9)}
  <!-- beak -->
  <path d="M146 128 Q154 126 160 128 Q158 140 153 142 Q148 140 146 128 Z" fill="{BEAK}"/>
</svg>"""


DESIGNS = [
    ("A", "Puffball", "round, chubby, soft face", design_a),
    ("B", "Classic budgie", "most realistic: head bars, throat dots", design_b),
    ("C", "Mochi", "simplest, egg-shaped, big eyes", design_c),
]


def render(svg_path, png_path, size):
    subprocess.run(["rsvg-convert", "-w", str(size), "-h", str(size), "-o", str(png_path), str(svg_path)], check=True)


def main():
    pngs = []
    for key, name, _, fn in DESIGNS:
        svg = OUT / f"riko_{key}.svg"
        svg.write_text(fn())
        big = OUT / f"riko_{key}_256.png"
        small = OUT / f"riko_{key}_64.png"
        render(svg, big, 320)
        render(svg, small, 64)
        pngs.append((key, big, small))

    # Comparison sheet
    W, H = 1200, 640
    sheet = Image.new("RGB", (W, H), "#FBF8F3")
    d = ImageDraw.Draw(sheet)
    f_title = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-SemiBold.otf", 34)
    f_name = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-SemiBold.otf", 26)
    f_small = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-Regular.otf", 17)
    d.text((48, 32), "Riko: pick a design", font=f_title, fill="#2F2D38")
    col_w = W // 3
    for i, ((key, name, desc, _), (_, big, small)) in enumerate(zip(DESIGNS, pngs)):
        x0 = i * col_w
        card = (x0 + 24, 96, x0 + col_w - 24, H - 28)
        d.rounded_rectangle(card, radius=24, fill="#FFFFFF", outline="#ECE6DC", width=2)
        im = Image.open(big).convert("RGBA")
        sheet.paste(im, (x0 + (col_w - im.width) // 2, 104), im)
        d.text((x0 + 48, 430), f"{key}  {name}", font=f_name, fill="#2F2D38")
        d.text((x0 + 48, 466), desc, font=f_small, fill="#6B6776")
        # actual size preview on a fake window edge
        edge_y = 580
        d.rounded_rectangle((x0 + 48, edge_y - 52, x0 + col_w - 48, edge_y + 10), radius=10, fill="#EEF1F6")
        d.rectangle((x0 + 48, edge_y - 52, x0 + col_w - 48, edge_y - 36), fill="#DCE2EC")
        sm = Image.open(small).convert("RGBA")
        sheet.paste(sm, (x0 + col_w - 48 - 90, edge_y - 52 - 50), sm)
        d.text((x0 + 60, edge_y - 26), "real size, on a window", font=f_small, fill="#8A8696")
    sheet.save(OUT / "riko_concepts.png")
    print("saved", OUT / "riko_concepts.png")


if __name__ == "__main__":
    main()
