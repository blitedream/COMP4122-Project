# -*- coding: utf-8 -*-
import os, math, random
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'VFX', 'Textures'))
os.makedirs(OUT, exist_ok=True)
S = 128

def canvas():
    return Image.new('RGBA', (S, S), (255, 255, 255, 0))

def save(name, img):
    img.save(os.path.join(OUT, name + '.png'))
    a = np.asarray(img)[:, :, 3]
    print('%-18s alpha max %3d cover %.2f' % (name, a.max(), (a > 8).mean()))

def soft_dot():
    y, x = np.mgrid[0:S, 0:S]
    r = np.sqrt((x - S / 2) ** 2 + (y - S / 2) ** 2) / (S * .5)
    a = np.clip(1 - r, 0, 1) ** 2.2
    px = np.zeros((S, S, 4), dtype=np.uint8)
    px[:, :, :3] = 255; px[:, :, 3] = (a * 255).astype(np.uint8)
    save('soft_dot', Image.fromarray(px, 'RGBA'))

def dust():
    rng = random.Random(11)
    img = canvas(); d = ImageDraw.Draw(img)
    for _ in range(9):
        cx = S / 2 + rng.uniform(-22, 22); cy = S / 2 + rng.uniform(-18, 18)
        rx = rng.uniform(14, 34); ry = rx * rng.uniform(.65, 1.25)
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(255, 255, 255, 90))
    img = img.filter(ImageFilter.GaussianBlur(9))
    a = np.asarray(img)[:, :, 3].astype(np.float32)
    a = np.clip(a / max(a.max(), 1) * 255 * 1.25, 0, 255).astype(np.uint8)
    px = np.zeros((S, S, 4), dtype=np.uint8); px[:, :, :3] = 255; px[:, :, 3] = a
    save('dust', Image.fromarray(px, 'RGBA'))

def smoke():
    rng = random.Random(22)
    img = canvas(); d = ImageDraw.Draw(img)
    for _ in range(7):
        cx = S / 2 + rng.uniform(-24, 24); cy = S / 2 + rng.uniform(-20, 18)
        rx = rng.uniform(16, 38); ry = rx * rng.uniform(.8, 1.15)
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(255, 255, 255, 70))
    img = img.filter(ImageFilter.GaussianBlur(12))
    a = np.asarray(img)[:, :, 3].astype(np.float32)
    # Let the blurred lobes fade out before they reach the billboard boundary.
    y, x = np.mgrid[0:S, 0:S]
    radius = np.hypot((x + .5 - S / 2) / (S / 2), (y + .5 - S / 2) / (S / 2))
    fade = np.clip((.98 - radius) / .32, 0, 1)
    fade = fade * fade * (3 - 2 * fade)
    a = np.clip(a / max(a.max(), 1) * 235 * fade, 0, 255).astype(np.uint8)
    px = np.zeros((S, S, 4), dtype=np.uint8); px[:, :, :3] = 255; px[:, :, 3] = a
    save('smoke_puff', Image.fromarray(px, 'RGBA'))

def heat():
    y, x = np.mgrid[0:S, 0:S]
    nx = (x - S / 2) / (S * .5); ny = (y - S / 2) / (S * .5)
    wave = np.sin(nx * 9 + ny * 2) * .06
    body = np.exp(-((nx * 1.5 + wave) ** 2 + (ny * .9) ** 2) * 3.8)
    vertical = np.clip(1 - (y / S) * .35, 0, 1)
    a = np.clip(body * vertical, 0, 1) ** 1.4 * .85
    px = np.zeros((S, S, 4), dtype=np.uint8); px[:, :, :3] = 255; px[:, :, 3] = (a * 255).astype(np.uint8)
    save('heat_wave', Image.fromarray(px, 'RGBA'))

def crumb():
    rng = random.Random(33)
    img = canvas(); d = ImageDraw.Draw(img)
    cx = cy = S / 2
    pts = []
    for i in range(11):
        ang = i / 11 * math.tau
        rad = rng.uniform(22, 42)
        pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    d.polygon(pts, fill=(255, 255, 255, 255))
    for _ in range(6):
        x = cx + rng.uniform(-25, 25); y = cy + rng.uniform(-25, 25)
        r = rng.uniform(3, 8); d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 255, 255, 0))
    img = img.filter(ImageFilter.GaussianBlur(.6))
    save('crumb', img)

def cheese_strip():
    rng = random.Random(44)
    img = canvas(); d = ImageDraw.Draw(img)
    # Short, slightly curved strip with rounded ends. The RGB colours are baked
    # into the texture so the pale fibres, darker edge and holes survive tinting.
    p0 = (18, 76); p1 = (48, 58); p2 = (80, 62); p3 = (108, 48)
    edge = (198, 151, 44, 255)
    body = (239, 201, 75, 255)
    light = (249, 222, 126, 255)
    fibre = (255, 236, 164, 220)
    hole = (207, 164, 51, 230)
    # darker outline: draw a thick line then the body slightly thinner
    d.line([p0, p1, p2, p3], fill=edge, width=32, joint='curve')
    d.ellipse([p0[0]-16, p0[1]-16, p0[0]+16, p0[1]+16], fill=edge)
    d.ellipse([p3[0]-16, p3[1]-16, p3[0]+16, p3[1]+16], fill=edge)
    d.line([p0, p1, p2, p3], fill=body, width=25, joint='curve')
    d.ellipse([p0[0]-13, p0[1]-13, p0[0]+13, p0[1]+13], fill=body)
    d.ellipse([p3[0]-13, p3[1]-13, p3[0]+13, p3[1]+13], fill=body)
    # soft upper highlight
    d.line([(28, 68), (52, 54), (78, 58), (98, 48)], fill=light, width=6, joint='curve')
    # pale cheese fibres running along the strip
    for off in (-5, 0, 6):
        d.line([(24, 74 + off), (50, 58 + off), (78, 62 + off), (103, 50 + off)], fill=fibre, width=2)
    # small holes / colour variation
    for x, y, r in [(44, 74, 3), (68, 56, 2), (88, 64, 2)]:
        d.ellipse([x-r, y-r, x+r, y+r], fill=hole)
    img = img.filter(ImageFilter.GaussianBlur(.45))
    save('cheese_strip', img)

def droplet():
    img = canvas(); d = ImageDraw.Draw(img)
    # Compact water-drop silhouette: round bulb plus a short point, no long tail.
    d.ellipse([34, 44, 94, 102], fill=(255, 255, 255, 255))
    d.polygon([(52, 60), (64, 22), (76, 60)], fill=(255, 255, 255, 255))
    img = img.filter(ImageFilter.GaussianBlur(.55))
    save('droplet', img)

def seed():
    img = canvas(); d = ImageDraw.Draw(img)
    # flat oval seed, slightly pointed at one end
    d.ellipse([28, 44, 100, 88], fill=(255, 255, 255, 255))
    d.polygon([(92, 56), (106, 66), (92, 76)], fill=(255, 255, 255, 255))
    d.ellipse([44, 50, 68, 64], fill=(255, 255, 255, 150))
    img = img.filter(ImageFilter.GaussianBlur(.6))
    save('seed', img)

def oil_droplet():
    img = canvas(); d = ImageDraw.Draw(img)
    body = (244, 210, 120, 225)
    rim = (209, 164, 58, 245)
    hi = (255, 246, 199, 180)
    d.ellipse([30, 34, 96, 100], fill=body)
    d.polygon([(52, 88), (63, 118), (76, 88)], fill=body)
    d.ellipse([30, 34, 96, 100], outline=rim, width=4)
    d.ellipse([42, 44, 66, 62], fill=hi)
    d.arc([44, 50, 84, 88], 200, 320, fill=(255, 250, 214, 150), width=3)
    img = img.filter(ImageFilter.GaussianBlur(.7))
    save('oil_droplet', img)

def star():
    img = canvas(); d = ImageDraw.Draw(img)
    cx = cy = S / 2
    pts = []
    for i in range(8):
        ang = -math.pi / 2 + i * math.pi / 4
        rad = 46 if i % 2 == 0 else 12
        pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    d.polygon(pts, fill=(255, 255, 255, 255))
    glow = canvas(); gd = ImageDraw.Draw(glow)
    gd.ellipse([24, 24, 104, 104], fill=(255, 255, 255, 90))
    glow = glow.filter(ImageFilter.GaussianBlur(10))
    img = Image.alpha_composite(glow, img)
    save('star', img)

def bubble():
    img = canvas(); d = ImageDraw.Draw(img)
    d.ellipse([26, 26, 102, 102], outline=(255, 255, 255, 255), width=10)
    d.arc([38, 38, 90, 90], 200, 320, fill=(255, 255, 255, 150), width=5)
    img = img.filter(ImageFilter.GaussianBlur(.8))
    save('bubble', img)

def ring():
    img = canvas(); d = ImageDraw.Draw(img)
    d.ellipse([16, 16, 112, 112], outline=(255, 255, 255, 255), width=12)
    img = img.filter(ImageFilter.GaussianBlur(5))
    save('ring', img)

if __name__ == '__main__':
    soft_dot(); dust(); smoke(); heat(); crumb(); cheese_strip(); droplet(); seed(); oil_droplet(); star(); bubble(); ring()
    print('textures in', OUT)
