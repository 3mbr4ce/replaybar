"""Generates src/ReplayBar/app.ico following the MYSUITE logo rules (run once; output is committed).

Rounded square #121214 (radius 22%), "RB" mark in #F2F3F5 centred at (50%, 55%),
brand dot #8BE5F3 centred at (80%, 20%) with diameter 14%.
Usage: python make_icon.py OUT.ico BOLD_FONT.ttf
"""
import sys
from PIL import Image, ImageDraw, ImageFont

S = 1024
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
d.rounded_rectangle((0, 0, S - 1, S - 1), radius=224, fill=(0x12, 0x12, 0x14, 255))
font = ImageFont.truetype(sys.argv[2], 440)
d.text((S * 0.5, S * 0.55), "RB", font=font, fill=(0xF2, 0xF3, 0xF5, 255), anchor="mm")
r = S * 0.07
d.ellipse((S * 0.8 - r, S * 0.2 - r, S * 0.8 + r, S * 0.2 + r), fill=(0x8B, 0xE5, 0xF3, 255))
img.save(sys.argv[1], sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
