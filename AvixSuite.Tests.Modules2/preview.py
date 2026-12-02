#!/usr/bin/env python3
"""Apercu PNG des LED du dash (3 situations) a partir du JSON produit par le moteur C# : dotnet Modules2.Tests.dll --preview out.json
usage : python3 -I preview.py out.json out.png"""
import json, sys
from PIL import Image, ImageDraw, ImageFont

data = json.load(open(sys.argv[1])); out = sys.argv[2]
top, left, right = data["top"], data["left"], data["right"]
scenes = data["scenes"]
D, GAP, PAD = 34, 8, 40            # diametre LED, ecart, marge
W = PAD * 2 + max(len(top), 1) * (D + GAP) + 2 * (D + GAP)
H_SCENE = PAD + (D + GAP) + 18 + max(len(left), len(right)) * (D + GAP) + 60
img = Image.new("RGB", (W, H_SCENE * len(scenes)), (10, 10, 10))
dr = ImageDraw.Draw(img)
try:
    font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 17)
    small = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 13)
except Exception:
    font = small = ImageFont.load_default()

def col(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))
def led(x, y, c):
    r = D // 2
    if c != (0, 0, 0):                                   # halo
        for k in (10, 6, 3):
            dr.ellipse([x - r - k, y - r - k, x + r + k, y + r + k], fill=tuple(int(v * 0.12) for v in c))
    dr.ellipse([x - r, y - r, x + r, y + r], fill=c if c != (0, 0, 0) else (32, 32, 32), outline=(60, 60, 60))

for s_i, sc in enumerate(scenes):
    y0 = s_i * H_SCENE
    colors = [col(c) for c in sc["colors"]]
    dr.text((PAD, y0 + 12), "%s  |  phase %s  |  shift %s %%" % (sc["name"], sc["phase"], sc["shift"]), fill=(193, 193, 7), font=font)
    ytop = y0 + PAD + 22
    x_first = PAD + (D + GAP)                             # le haut est decale d'une colonne (les cotes sont dehors)
    for k, idx in enumerate(top):
        led(x_first + k * (D + GAP) + D // 2, ytop + D // 2, colors[idx])
    ysd = ytop + (D + GAP) + 6
    for k, idx in enumerate(reversed(left)):              # gauche : bas -> haut, on dessine le haut en premier
        led(PAD + D // 2, ysd + k * (D + GAP) + D // 2, colors[idx])
    for k, idx in enumerate(right):                       # droite : haut -> bas
        led(W - PAD - D // 2, ysd + k * (D + GAP) + D // 2, colors[idx])
    dr.text((PAD, y0 + H_SCENE - 28), "actif : " + (sc["active"] or "-"), fill=(150, 150, 150), font=small)
img.save(out)
print("ecrit", out, img.size)
