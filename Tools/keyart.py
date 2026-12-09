"""Poster-style key art for the arcade game tiles (768x432). Drawn at 2x and scaled down for smooth edges.
The bottom ~28% is covered by the tile's title strip in game, so the subject sits in the upper part."""
import math, random, sys, os
from PIL import Image, ImageDraw, ImageFilter, ImageChops

W, H = 1536, 864
OUT = sys.argv[1]

def grad(top, bottom, w=W, h=H):
    im = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / (h - 1)
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)))
    return im

def radial(im, cx, cy, r, col, strength=1.0):
    glow = Image.new("RGB", im.size, (0, 0, 0))
    d = ImageDraw.Draw(glow)
    steps = 40
    for i in range(steps, 0, -1):
        rr = r * i / steps
        a = (1 - i / steps) ** 1.6 * strength
        d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=tuple(int(c * a) for c in col))
    glow = glow.filter(ImageFilter.GaussianBlur(r * 0.08))
    return ImageChops.add(im, glow)

def layer():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def paste(im, lay, blur=0):
    if blur:
        lay = lay.filter(ImageFilter.GaussianBlur(blur))
    im.paste(lay, (0, 0), lay)

def glow_shape(im, draw_fn, col, blur=25, times=1):
    g = layer()
    draw_fn(ImageDraw.Draw(g), col)
    g = g.filter(ImageFilter.GaussianBlur(blur))
    for _ in range(times):
        im.paste(g, (0, 0), g)

def rays(im, cx, cy, n, col, alpha=40, rot=0):
    lay = layer(); d = ImageDraw.Draw(lay)
    for i in range(n):
        a0 = rot + i * 2 * math.pi / n; a1 = a0 + math.pi / n
        R = 3000
        d.polygon([(cx, cy), (cx + R * math.cos(a0), cy + R * math.sin(a0)), (cx + R * math.cos(a1), cy + R * math.sin(a1))], fill=col + (alpha,))
    paste(im, lay)

def splat(d, cx, cy, r, col, seed, drips=True):
    rnd = random.Random(seed)
    pts = []
    n = 26
    for i in range(n):
        a = i * 2 * math.pi / n
        rr = r * (0.75 + 0.35 * rnd.random()) * (1.35 if rnd.random() < 0.25 else 1)
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    d.polygon(pts, fill=col)
    for i in range(9):
        a = rnd.random() * 2 * math.pi; dist = r * (1.3 + rnd.random() * 0.7); rr = r * (0.06 + rnd.random() * 0.12)
        x, y = cx + dist * math.cos(a), cy + dist * math.sin(a)
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col)
    if drips:
        for i in range(3):
            x = cx + (rnd.random() - 0.5) * r * 1.1; w = r * (0.07 + rnd.random() * 0.06); L = r * (0.6 + rnd.random() * 1.0)
            d.rectangle([x - w, cy, x + w, cy + L], fill=col)
            d.ellipse([x - w * 1.4, cy + L - w * 1.4, x + w * 1.4, cy + L + w * 1.4], fill=col)

def finish(im, name):
    # vignette
    v = Image.new("L", (W, H), 0); d = ImageDraw.Draw(v)
    for i in range(30):
        t = i / 30
        d.rectangle([t * 140, t * 90, W - t * 140, H - t * 90], fill=int(255 * t))
    v = v.filter(ImageFilter.GaussianBlur(60))
    dark = Image.new("RGB", (W, H), (0, 0, 0))
    im = Image.composite(im, Image.blend(dark, im, 0.45), v)
    im = im.resize((768, 432), Image.LANCZOS)
    im.save(os.path.join(OUT, name + ".png"))

# ---------------------------------------------------------------- PAINTBALL
def paintball():
    im = grad((18, 38, 52), (8, 16, 24))
    im = radial(im, 768, 330, 700, (255, 140, 40), 0.55)
    rays(im, 768, 330, 18, (255, 170, 80), 18)
    lay = layer(); d = ImageDraw.Draw(lay)
    splat(d, 380, 260, 150, (255, 120, 20), 1)
    splat(d, 1180, 230, 170, (40, 150, 255), 2)
    splat(d, 820, 170, 90, (255, 60, 170), 3)
    splat(d, 1300, 520, 80, (120, 230, 60), 4, False)
    splat(d, 220, 560, 70, (255, 220, 40), 5, False)
    paste(im, lay)
    # two paintball markers crossing, black with coloured hoppers
    def marker(cx, cy, ang, hop):
        g = layer(); gd = ImageDraw.Draw(g)
        ca, sa = math.cos(ang), math.sin(ang)
        def P(x, y): return (cx + x * ca - y * sa, cy + x * sa + y * ca)
        body = [(-260, -40), (180, -40), (200, -20), (420, -20), (420, 20), (200, 20), (180, 40), (-120, 40), (-150, 170), (-215, 170), (-190, 40), (-260, 40)]
        gd.polygon([P(*p) for p in body], fill=(28, 30, 36))
        gd.polygon([P(*p) for p in [(-60, 40), (-10, 40), (-30, 110), (-75, 110)]], fill=(28, 30, 36))
        gd.polygon([P(*p) for p in [(-240, -30), (170, -30), (170, -18), (-240, -18)]], fill=(90, 95, 110))
        hx, hy = P(0, -110)
        gd.ellipse([hx - 95, hy - 75, hx + 95, hy + 75], fill=hop)
        gd.ellipse([hx - 60, hy - 55, hx + 10, hy - 10], fill=tuple(min(255, c + 90) for c in hop))
        gd.polygon([P(*p) for p in [(-40, -50), (40, -50), (30, -38), (-30, -38)]], fill=(28, 30, 36))
        return g
    for g in (marker(560, 430, -0.42, (255, 120, 20)), marker(980, 430, math.pi + 0.42, (40, 150, 255))):
        sh = g.filter(ImageFilter.GaussianBlur(18)); sh = Image.composite(Image.new("RGBA", (W, H), (0, 0, 0, 150)), Image.new("RGBA", (W, H), (0, 0, 0, 0)), sh.split()[3])
        im.paste(sh, (14, 22), sh); im.paste(g, (0, 0), g)
    # flying paintballs with trails
    lay = layer(); d = ImageDraw.Draw(lay)
    for (x, y, c, dx) in [(250, 120, (255, 120, 20), -1), (1330, 110, (40, 150, 255), 1), (700, 80, (255, 60, 170), -1), (1040, 90, (120, 230, 60), 1)]:
        for k in range(14):
            t = k / 14
            r = 26 * (1 - t * 0.8)
            d.ellipse([x + dx * k * 22 - r, y + k * 5 - r, x + dx * k * 22 + r, y + k * 5 + r], fill=c + (int(220 * (1 - t)),))
        d.ellipse([x - 30, y - 30, x + 30, y + 30], fill=c)
        d.ellipse([x - 18, y - 22, x - 2, y - 8], fill=(255, 255, 255, 160))
    paste(im, lay)
    finish(im, "paintball")

# ---------------------------------------------------------------- ALIEN ATTACK
def aliens():
    im = grad((14, 6, 38), (60, 20, 80))
    rnd = random.Random(7)
    d = ImageDraw.Draw(im)
    for i in range(260):
        x, y = rnd.random() * W, rnd.random() * H * 0.7; r = rnd.random() * 2.6 + 0.6
        d.ellipse([x - r, y - r, x + r, y + r], fill=(220, 220, 255))
    im = radial(im, 1180, 150, 220, (255, 245, 210), 0.5)
    d = ImageDraw.Draw(im); d.ellipse([1130, 100, 1230, 200], fill=(240, 236, 220)); d.ellipse([1150, 120, 1175, 145], fill=(215, 210, 195))
    # tractor beam
    lay = layer(); ld = ImageDraw.Draw(lay)
    ld.polygon([(690, 300), (846, 300), (1040, 900), (500, 900)], fill=(120, 255, 140, 90))
    paste(im, lay, 10)
    im = radial(im, 768, 640, 420, (80, 255, 120), 0.45)
    # city skyline
    lay = layer(); ld = ImageDraw.Draw(lay)
    x = -20; rnd = random.Random(3)
    while x < W:
        w = rnd.randint(70, 160); h = rnd.randint(150, 420)
        ld.rectangle([x, H - h, x + w, H], fill=(24, 12, 44))
        for wy in range(H - h + 25, H - 20, 34):
            for wx in range(x + 14, x + w - 20, 28):
                if rnd.random() < 0.35:
                    ld.rectangle([wx, wy, wx + 12, wy + 16], fill=(255, 210, 90))
        if rnd.random() < 0.3:
            ld.rectangle([x + w / 2 - 3, H - h - 60, x + w / 2 + 3, H - h], fill=(24, 12, 44))
        x += w + rnd.randint(-10, 20)
    paste(im, lay)
    # abducted car in beam
    lay = layer(); ld = ImageDraw.Draw(lay)
    ld.rounded_rectangle([700, 470, 860, 520], 16, fill=(230, 60, 60)); ld.rounded_rectangle([735, 440, 825, 480], 14, fill=(230, 60, 60))
    ld.rectangle([748, 450, 812, 472], fill=(160, 220, 255)); ld.ellipse([715, 505, 755, 545], fill=(30, 30, 30)); ld.ellipse([805, 505, 845, 545], fill=(30, 30, 30))
    lay = lay.rotate(12, center=(780, 490), resample=Image.BICUBIC)
    paste(im, lay)
    # saucers
    def saucer(cx, cy, s, glow=True):
        nonlocal im
        if glow:
            im = radial(im, cx, cy + 20 * s, 300 * s, (90, 255, 130), 0.35)
        lay = layer(); ld = ImageDraw.Draw(lay)
        ld.ellipse([cx - 110 * s, cy - 120 * s, cx + 110 * s, cy + 40 * s], fill=(140, 230, 255, 200))
        ld.ellipse([cx - 70 * s, cy - 100 * s, cx - 10 * s, cy - 50 * s], fill=(255, 255, 255, 120))
        ld.ellipse([cx - 270 * s, cy - 40 * s, cx + 270 * s, cy + 70 * s], fill=(150, 160, 185))
        ld.ellipse([cx - 270 * s, cy - 40 * s, cx + 270 * s, cy + 40 * s], fill=(200, 210, 230))
        ld.ellipse([cx - 120 * s, cy + 40 * s, cx + 120 * s, cy + 90 * s], fill=(90, 95, 120))
        for i in range(7):
            lx = cx - 210 * s + i * 70 * s
            ld.ellipse([lx - 14 * s, cy + 18 * s, lx + 14 * s, cy + 46 * s], fill=(120, 255, 140) if i % 2 else (255, 230, 90))
        paste(im, lay)
    saucer(768, 260, 1.0)
    saucer(300, 170, 0.42, False)
    saucer(1320, 330, 0.34, False)
    finish(im, "aliens")

# ---------------------------------------------------------------- CAPTURE THE FLAG
def flag():
    im = grad((255, 160, 80), (120, 60, 120))
    im = radial(im, 768, 520, 600, (255, 230, 150), 0.7)
    rays(im, 768, 520, 22, (255, 240, 200), 26, 0.05)
    lay = layer(); ld = ImageDraw.Draw(lay)
    # hills
    ld.ellipse([-500, 560, 900, 1400], fill=(70, 120, 90)); ld.ellipse([600, 600, 2100, 1400], fill=(60, 105, 85))
    ld.ellipse([-300, 680, 1900, 1500], fill=(40, 80, 65))
    paste(im, lay)
    def waving(px, py, h, w, col, dark, seed, flip=False):
        lay = layer(); ld = ImageDraw.Draw(lay)
        ld.rectangle([px - 9, py - h, px + 9, py], fill=(60, 50, 50)); ld.ellipse([px - 18, py - h - 26, px + 18, py - h + 10], fill=(255, 215, 80))
        sgn = -1 if flip else 1
        top = []; bot = []
        for i in range(31):
            t = i / 30; x = px + sgn * (14 + t * w); wave = math.sin(t * 5.2 + seed) * 34 * t
            top.append((x, py - h + 20 + wave)); bot.append((x, py - h + 20 + w * 0.62 + wave * 1.1))
        ld.polygon(top + bot[::-1], fill=col)
        # shading bands
        for i in range(30):
            t = i / 30
            if math.cos(t * 5.2 + seed) < -0.2:
                ld.polygon([top[i], top[i + 1], bot[i + 1], bot[i]], fill=dark)
        # star emblem
        ci = 15; cx = (top[ci][0] + bot[ci][0]) / 2; cy = (top[ci][1] + bot[ci][1]) / 2
        r = w * 0.15; pts = []
        for k in range(10):
            a = -math.pi / 2 + k * math.pi / 5; rr = r if k % 2 == 0 else r * 0.45
            pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        ld.polygon(pts, fill=(255, 255, 255))
        return lay
    paste(im, waving(1250, 610, 300, 240, (60, 120, 255), (40, 85, 200), 1.3, True))
    paste(im, waving(560, 720, 600, 520, (235, 50, 50), (175, 30, 40), 0.2))
    finish(im, "flag")

# ---------------------------------------------------------------- RACING
def racing():
    im = grad((40, 120, 200), (255, 150, 70))
    im = radial(im, 768, 420, 650, (255, 220, 140), 0.6)
    rays(im, 768, 420, 26, (255, 255, 255), 22)
    lay = layer(); ld = ImageDraw.Draw(lay)
    # road in perspective
    ld.polygon([(560, 470), (976, 470), (1700, 900), (-160, 900)], fill=(55, 55, 62))
    for i in range(8):
        t0 = (i / 8) ** 1.8; t1 = ((i + 0.5) / 8) ** 1.8
        y0 = 470 + 430 * t0; y1 = 470 + 430 * t1; w0 = 6 + 30 * t0; w1 = 6 + 30 * t1
        ld.polygon([(768 - w0, y0), (768 + w0, y0), (768 + w1, y1), (768 - w1, y1)], fill=(250, 240, 200))
    # kerbs
    for side in (-1, 1):
        for i in range(14):
            t0 = i / 14; t1 = (i + 1) / 14
            y0 = 470 + 430 * t0; y1 = 470 + 430 * t1
            x0 = 768 + side * (208 + 720 * t0); x1 = 768 + side * (208 + 720 * t1)
            ld.polygon([(x0, y0), (x1, y1), (x1 + side * 40 * t1 + side * 8, y1), (x0 + side * 40 * t0 + side * 8, y0)], fill=(230, 40, 40) if i % 2 else (245, 245, 245))
    paste(im, lay)
    # checkered banner
    lay = layer(); ld = ImageDraw.Draw(lay)
    ld.rectangle([300, 120, 314, 470], fill=(40, 40, 40)); ld.rectangle([1222, 120, 1236, 470], fill=(40, 40, 40))
    for i in range(30):
        for j in range(3):
            ld.rectangle([314 + i * 30.3, 120 + j * 30, 314 + (i + 1) * 30.3, 150 + j * 30], fill=(20, 20, 20) if (i + j) % 2 else (245, 245, 245))
    paste(im, lay)
    # car, front-on, low and wide
    lay = layer(); ld = ImageDraw.Draw(lay)
    cx, cy = 768, 600
    ld.ellipse([cx - 360, cy + 110, cx + 360, cy + 190], fill=(0, 0, 0, 120))
    for sx in (-1, 1):
        ld.rounded_rectangle([cx + sx * 250 - 60, cy + 20, cx + sx * 250 + 60, cy + 170], 26, fill=(25, 25, 28))
    ld.polygon([(cx - 300, cy + 140), (cx - 330, cy + 50), (cx - 200, cy - 20), (cx + 200, cy - 20), (cx + 330, cy + 50), (cx + 300, cy + 140)], fill=(225, 35, 40))
    ld.polygon([(cx - 170, cy - 20), (cx - 120, cy - 110), (cx + 120, cy - 110), (cx + 170, cy - 20)], fill=(190, 25, 35))
    ld.polygon([(cx - 140, cy - 28), (cx - 105, cy - 95), (cx + 105, cy - 95), (cx + 140, cy - 28)], fill=(120, 190, 240))
    ld.polygon([(cx - 120, cy - 40), (cx - 95, cy - 88), (cx - 40, cy - 88), (cx - 80, cy - 40)], fill=(200, 235, 255))
    ld.rectangle([cx - 340, cy + 120, cx + 340, cy + 150], fill=(30, 30, 34))
    for sx in (-1, 1):
        ld.ellipse([cx + sx * 220 - 50, cy + 30, cx + sx * 220 + 50, cy + 80], fill=(255, 250, 200))
    ld.rectangle([cx - 110, cy + 50, cx + 110, cy + 100], fill=(30, 30, 34))
    for k in range(5):
        ld.rectangle([cx - 100 + k * 44, cy + 58, cx - 76 + k * 44, cy + 92], fill=(70, 70, 76))
    ld.rectangle([cx - 30, cy - 18, cx + 30, cy + 130], fill=(255, 255, 255))
    paste(im, lay)
    im = radial(im, cx - 220, cy + 55, 120, (255, 250, 200), 0.6); im = radial(im, cx + 220, cy + 55, 120, (255, 250, 200), 0.6)
    # speed lines
    lay = layer(); ld = ImageDraw.Draw(lay); rnd = random.Random(5)
    for i in range(40):
        a = rnd.random() * 2 * math.pi; r0 = 420 + rnd.random() * 200; r1 = r0 + 200 + rnd.random() * 400
        ld.line([(768 + r0 * math.cos(a), 420 + r0 * math.sin(a) * 0.7), (768 + r1 * math.cos(a), 420 + r1 * math.sin(a) * 0.7)], fill=(255, 255, 255, 90), width=4)
    paste(im, lay)
    finish(im, "racing")

# ---------------------------------------------------------------- PADDLE BALL
def paddle():
    im = grad((10, 20, 50), (20, 40, 80))
    for x in (250, 1286):
        lay = layer(); ld = ImageDraw.Draw(lay)
        ld.polygon([(x - 30, 60), (x + 30, 60), (768 + (x - 768) * 0.1 + 260, 900), (768 + (x - 768) * 0.1 - 260, 900)], fill=(255, 255, 230, 40))
        paste(im, lay, 12)
        im = radial(im, x, 60, 160, (255, 255, 230), 0.8)
        d = ImageDraw.Draw(im)
        for i in range(3):
            for j in range(2):
                d.ellipse([x - 48 + i * 34, 40 + j * 26, x - 28 + i * 34, 60 + j * 26], fill=(255, 255, 240))
    lay = layer(); ld = ImageDraw.Draw(lay)
    ld.polygon([(300, 470), (1236, 470), (1700, 900), (-160, 900)], fill=(40, 150, 70))
    for i in range(6):
        t0 = i / 6; t1 = (i + 1) / 6
        if i % 2:
            ld.polygon([(300 - 460 * t0, 470 + 430 * t0), (1236 + 464 * t0, 470 + 430 * t0), (1236 + 464 * t1, 470 + 430 * t1), (300 - 460 * t1, 470 + 430 * t1)], fill=(50, 165, 80))
    ld.line([(768, 470), (768, 900)], fill=(240, 255, 240), width=6)
    ld.ellipse([600, 560, 936, 700], outline=(240, 255, 240), width=6)
    # goal
    ld.rectangle([640, 380, 896, 476], outline=(250, 250, 250), width=10)
    for gx in range(650, 890, 22): ld.line([(gx, 385), (gx, 472)], fill=(220, 220, 230, 120), width=2)
    paste(im, lay)
    # two paddles
    def pad(cx, cy, ang, col):
        g = layer(); gd = ImageDraw.Draw(g)
        gd.rounded_rectangle([cx - 20, cy, cx + 20, cy + 260], 14, fill=(90, 60, 40))
        gd.ellipse([cx - 130, cy - 300, cx + 130, cy + 20], fill=col)
        gd.ellipse([cx - 110, cy - 280, cx + 110, cy], fill=tuple(min(255, c + 40) for c in col))
        return g.rotate(ang, center=(cx, cy + 100), resample=Image.BICUBIC)
    paste(im, pad(420, 520, 28, (40, 120, 255)))
    paste(im, pad(1116, 520, -28, (235, 55, 55)))
    # ball with trail
    lay = layer(); ld = ImageDraw.Draw(lay)
    for k in range(18):
        t = k / 18; x = 768 - k * 26; y = 250 + k * 10 - math.sin(t * 3) * 30
        r = 70 * (1 - t * 0.7)
        ld.ellipse([x - r, y - r, x + r, y + r], fill=(255, 230, 90, int(140 * (1 - t))))
    paste(im, lay, 6)
    im = radial(im, 768, 250, 240, (255, 220, 90), 0.7)
    d = ImageDraw.Draw(im)
    d.ellipse([698, 180, 838, 320], fill=(255, 235, 110)); d.arc([698, 180, 838, 320], 200, 340, fill=(230, 170, 40), width=10)
    d.ellipse([725, 200, 770, 235], fill=(255, 255, 220))
    finish(im, "paddle")

# ---------------------------------------------------------------- DEATHMATCH
def deathmatch():
    im = grad((40, 6, 10), (10, 2, 4))
    im = radial(im, 768, 330, 620, (255, 70, 30), 0.8)
    rays(im, 768, 330, 14, (255, 120, 60), 26, 0.1)
    # explosion burst
    lay = layer(); ld = ImageDraw.Draw(lay); rnd = random.Random(9)
    for (r, col) in [(330, (255, 90, 20)), (250, (255, 160, 40)), (170, (255, 220, 90)), (90, (255, 250, 210))]:
        pts = []
        for i in range(36):
            a = i * 2 * math.pi / 36; rr = r * (0.7 + 0.5 * (i % 2)) * (0.9 + 0.2 * rnd.random())
            pts.append((768 + rr * math.cos(a), 330 + rr * math.sin(a) * 0.85))
        ld.polygon(pts, fill=col)
    paste(im, lay)
    # crosshair
    lay = layer(); ld = ImageDraw.Draw(lay)
    for r, w in [(250, 16), (150, 10)]:
        ld.ellipse([768 - r, 330 - r, 768 + r, 330 + r], outline=(20, 10, 10), width=w)
    for dx, dy in [(1, 0), (-1, 0), (0, 1), (0, -1)]:
        ld.line([(768 + dx * 80, 330 + dy * 80), (768 + dx * 330, 330 + dy * 330)], fill=(20, 10, 10), width=16)
    ld.ellipse([756, 318, 780, 342], fill=(20, 10, 10))
    paste(im, lay)
    # two blasters pointing at each other
    def blaster(cx, cy, flip, col):
        g = layer(); gd = ImageDraw.Draw(g); s = -1 if flip else 1
        def P(x, y): return (cx + s * x, cy + y)
        gd.polygon([P(*p) for p in [(-200, -50), (120, -50), (160, -30), (300, -30), (300, 10), (160, 10), (130, 50), (-60, 50), (-100, 190), (-170, 190), (-150, 50), (-200, 50)]], fill=(25, 25, 30))
        gd.polygon([P(*p) for p in [(-180, -40), (110, -40), (110, -20), (-180, -20)]], fill=col)
        gd.polygon([P(*p) for p in [(290, -40), (320, -40), (320, 20), (290, 20)]], fill=col)
        return g
    paste(im, blaster(220, 500, False, (60, 200, 255)))
    paste(im, blaster(1316, 500, True, (255, 70, 70)))
    # laser bolts
    lay = layer(); ld = ImageDraw.Draw(lay)
    ld.line([(560, 490), (700, 430)], fill=(120, 230, 255, 255), width=14)
    ld.line([(976, 490), (836, 430)], fill=(255, 120, 120, 255), width=14)
    glow = lay.filter(ImageFilter.GaussianBlur(14)); im.paste(glow, (0, 0), glow); paste(im, lay)
    # sparks
    lay = layer(); ld = ImageDraw.Draw(lay)
    for i in range(70):
        a = rnd.random() * 2 * math.pi; r0 = 200 + rnd.random() * 300; L = 20 + rnd.random() * 50
        x0, y0 = 768 + r0 * math.cos(a), 330 + r0 * math.sin(a) * 0.85
        ld.line([(x0, y0), (x0 + L * math.cos(a), y0 + L * math.sin(a) * 0.85)], fill=(255, 210, 120, 200), width=5)
    paste(im, lay)
    finish(im, "deathmatch")

for f in (paintball, aliens, flag, racing, paddle, deathmatch):
    f()
print("ok")
