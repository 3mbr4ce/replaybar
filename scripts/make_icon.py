"""Generates src/ReplayBar/app.ico (run once; output is committed)."""
import sys
from PIL import Image, ImageDraw

S = 256
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
d.rounded_rectangle((8, 8, S - 8, S - 8), radius=56, fill=(24, 24, 30, 255))
# replay ring
d.arc((40, 40, S - 40, S - 40), start=-60, end=240, fill=(235, 235, 240, 255), width=18)
# arrow head at the ring's open end
d.polygon([(178, 38), (214, 92), (154, 98)], fill=(235, 235, 240, 255))
# red record dot
d.ellipse((92, 92, S - 92, S - 92), fill=(235, 52, 52, 255))
img.save(sys.argv[1], sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
