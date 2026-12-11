"""Generates the Apache Strike mission previews and lobby tile.
Run from the project root: python Tools/generate_apache_art.py
"""
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageFont
import math, random, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_MAPS = os.path.join(ROOT, "Assets", "MayhemVR", "Resources", "ApacheMaps")
OUT_TILES = os.path.join(ROOT, "Assets", "MayhemVR", "Resources", "ArcadeTiles")
os.makedirs(OUT_MAPS, exist_ok=True)
os.makedirs(OUT_TILES, exist_ok=True)

FONT_BOLD = "C:/Windows/Fonts/arialbd.ttf"
FONT = "C:/Windows/Fonts/arial.ttf"
FONT_COND = "C:/Windows/Fonts/bahnschrift.ttf"
if not os.path.exists(FONT_COND): FONT_COND = FONT_BOLD

def font(path, size):
    try: return ImageFont.truetype(path, size)
    except Exception: return ImageFont.load_default()

THEMES = [
    dict(id="coral", name="CORAL REACH", code="AO-01", threat="EASY", silos=4, towers=4,
         sky1=(255,206,146), sky2=(41,103,173), sea1=(12,78,102), sea2=(24,166,166),
         sand=(242,220,167), grass=(74,132,80), rock=(128,135,118), rock2=(88,95,79),
         base=(196,188,166), metal=(74,87,95), accent=(255,209,102), hot=(255,82,46), night=False),
    dict(id="obsidian", name="OBSIDIAN FORGE", code="AO-02", threat="MEDIUM", silos=5, towers=4,
         sky1=(255,94,53), sky2=(30,12,31), sea1=(7,11,17), sea2=(24,50,58),
         sand=(44,42,44), grass=(74,58,49), rock=(43,32,38), rock2=(21,16,19),
         base=(60,58,59), metal=(90,74,69), accent=(255,122,47), hot=(255,207,58), night=True),
    dict(id="whiteout", name="WHITEOUT FJORD", code="AO-03", threat="MEDIUM", silos=5, towers=4,
         sky1=(232,244,255), sky2=(111,168,216), sea1=(18,59,87), sea2=(74,161,181),
         sand=(216,221,224), grass=(207,216,211), rock=(119,138,149), rock2=(78,95,105),
         base=(185,196,200), metal=(106,123,131), accent=(111,220,255), hot=(255,138,61), night=False),
    dict(id="dune", name="DUNE CITADEL", code="AO-04", threat="HARD", silos=5, towers=5,
         sky1=(255,208,138), sky2=(46,107,176), sea1=(27,88,112), sea2=(44,183,176),
         sand=(231,194,123), grass=(165,139,78), rock=(183,142,85), rock2=(124,94,55),
         base=(210,180,125), metal=(109,102,88), accent=(255,179,71), hot=(255,90,46), night=False),
    dict(id="emerald", name="EMERALD VEIL", code="AO-05", threat="VETERAN", silos=6, towers=5,
         sky1=(155,211,168), sky2=(32,76,85), sea1=(7,61,62), sea2=(39,160,138),
         sand=(201,187,134), grass=(45,107,61), rock=(95,113,99), rock2=(57,72,62),
         base=(125,139,119), metal=(69,88,82), accent=(141,255,157), hot=(255,106,61), night=False),
]

def gradient(w, h, top, bottom):
    img = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
        d.line([(0, y), (w, y)], fill=c)
    return img

def radial_glow(size, color, strength=255):
    img = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(img)
    steps = 28
    for i in range(steps, 0, -1):
        r = size * 0.5 * i / steps
        a = int(strength * (1 - i / steps) ** 2)
        d.ellipse([size/2-r, size/2-r, size/2+r, size/2+r], fill=a)
    glow = Image.new("RGB", (size, size), color)
    glow.putalpha(img)
    return glow

def polygon_ring(cx, cy, radius, points, noise, seed, squash=1.0):
    rng = random.Random(seed)
    out = []
    for i in range(points):
        a = i / points * math.tau
        n = 1 + (rng.random() - 0.5) * noise + math.sin(a * 5 + seed) * noise * 0.22
        out.append((cx + math.cos(a) * radius * n, cy + math.sin(a) * radius * n * squash))
    return out

def draw_frame(img, draw, theme, W, H):
    # Tactical overlay: grid, brackets, scanlines, labels.
    grid = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid)
    step = W // 22
    for x in range(0, W, step):
        gd.line([(x, 0), (x, H)], fill=(150, 240, 230, 16), width=1)
    for y in range(0, H, step):
        gd.line([(0, y), (W, y)], fill=(150, 240, 230, 16), width=1)
    img.alpha_composite(grid)
    d = ImageDraw.Draw(img)
    accent = theme["accent"] + (220,)
    # Corner brackets
    m, l, w = W*0.035, W*0.055, 3
    for sx, sy in [(1,1),(-1,1),(1,-1),(-1,-1)]:
        x = m if sx > 0 else W-m
        y = m if sy > 0 else H-m
        d.line([(x, y), (x + sx*l, y)], fill=accent, width=w)
        d.line([(x, y), (x, y + sy*l)], fill=accent, width=w)
    # Top-left title
    f1 = font(FONT_COND, 40)
    f2 = font(FONT, 22)
    f3 = font(FONT_BOLD, 20)
    d.text((m + 18, m + 12), f"{theme['code']}  //  {theme['name']}", font=f1, fill=(240,255,250,235))
    d.text((m + 20, m + 58), "SATELLITE INTERCEPT   /   APACHE STRIKE", font=f2, fill=(180,235,225,190))
    # Bottom labels
    d.text((m + 20, H - m - 74), f"THREAT  {theme['threat']}", font=f3, fill=accent)
    d.text((m + 20, H - m - 44), f"FUEL SILOS  {theme['silos']:02d}     RIDGE TOWERS  {theme['towers']:02d}", font=f2, fill=(230,245,240,210))
    d.text((W - m - 270, H - m - 44), "SAT INT // 05:42Z", font=f2, fill=(180,210,205,180))
    # center reticle
    cx, cy = W*0.55, H*0.52
    d.ellipse([cx-24, cy-24, cx+24, cy+24], outline=(255,255,255,90), width=2)
    d.line([(cx-40, cy), (cx+40, cy)], fill=(255,255,255,90), width=2)
    d.line([(cx, cy-40), (cx, cy+40)], fill=(255,255,255,90), width=2)

def make_map(theme, W=1920, H=1080):
    base = Image.new("RGBA", (W, H))
    sky = gradient(W, int(H*0.58), theme["sky1"], theme["sky2"])
    base.paste(sky, (0,0))
    sea = gradient(W, H-int(H*0.58), theme["sea2"], theme["sea1"])
    base.paste(sea, (0,int(H*0.58)))
    # sun glow
    sun = radial_glow(900, tuple(int(c*0.9+40) for c in theme["sky1"]), 210)
    base.alpha_composite(sun, (int(W*0.72)-450, int(H*0.10)-450))
    # horizon haze
    haze = Image.new("RGBA", (W, H), (0,0,0,0))
    hd = ImageDraw.Draw(haze)
    for i in range(80):
        y = int(H*0.55) + i
        a = int(70 * (1 - i/80))
        hd.line([(0,y),(W,y)], fill=(255,255,255,a))
    base.alpha_composite(haze)
    # island
    cx, cy, R = W*0.55, H*0.54, W*0.34
    rng = random.Random(theme["id"])
    # beach/reef
    reef = polygon_ring(cx, cy, R*1.10, 80, 0.13, 11, 0.62)
    rd = ImageDraw.Draw(base)
    rd.polygon(reef, fill=theme["sand"] + (255,))
    # lush island
    inner = polygon_ring(cx, cy, R*0.92, 90, 0.10, 23, 0.62)
    rd.polygon(inner, fill=theme["grass"] + (255,))
    # shore line
    rd.line(reef + [reef[0]], fill=theme["sand"] + (255,), width=7)
    rd.line(inner + [inner[0]], fill=tuple(int(c*0.75) for c in theme["grass"]) + (255,), width=4)
    # Mountain ring with a pass at the bottom (south)
    ridge = Image.new("RGBA", (W, H), (0,0,0,0))
    rdraw = ImageDraw.Draw(ridge)
    for i in range(38):
        a = i / 38 * math.tau
        deg = (math.degrees(a) + 90) % 360
        pass_gap = 1 - math.exp(-((((deg-180+180)%360)-180)**2)/(2*12**2))
        if pass_gap < 0.24: continue
        r = R * (0.55 + rng.random()*0.11)
        px = cx + math.cos(a) * r
        py = cy + math.sin(a) * r * 0.58
        peak_h = R * (0.14 + rng.random()*0.17) * pass_gap
        half = R * (0.08 + rng.random()*0.07)
        tip = (px + (rng.random()-0.5)*R*0.08, py - peak_h)
        base_l = (px-half, py + R*0.09)
        base_r = (px+half, py + R*0.09)
        col = theme["rock"] if i % 3 else theme["rock2"]
        rdraw.polygon([base_l, tip, base_r], fill=col + (255,))
        rdraw.line([base_l, tip], fill=tuple(min(255,int(c*1.25)) for c in col) + (255,), width=3)
    # snow caps for arctic
    if theme["id"] == "whiteout":
        snow = Image.new("RGBA", (W,H), (0,0,0,0))
        sd = ImageDraw.Draw(snow)
        for i in range(50):
            a = i/50*math.tau
            r = R*(0.42+rng.random()*0.12)
            px = cx + math.cos(a)*r; py = cy + math.sin(a)*r*0.58
            peak_h = R*(0.12+rng.random()*0.12)
            sd.polygon([(px-R*0.055, py-peak_h*0.62), (px, py-peak_h), (px+R*0.055, py-peak_h*0.62)], fill=(245,250,255,210))
        ridge.alpha_composite(snow)
    base.alpha_composite(ridge.filter(ImageFilter.GaussianBlur(1.2)))
    # pass corridor: a lighter runway from the south beach to base
    pass_layer = Image.new("RGBA",(W,H),(0,0,0,0))
    pd = ImageDraw.Draw(pass_layer)
    pd.polygon([(cx-45, cy+R*0.62), (cx+45, cy+R*0.62), (cx+24, cy+R*0.12), (cx-24, cy+R*0.12)], fill=theme["sand"]+(90,))
    base.alpha_composite(pass_layer.filter(ImageFilter.GaussianBlur(8)))
    # Base complex
    d = ImageDraw.Draw(base)
    bx, by = cx, cy + R*0.02
    # runway
    rw, rh = R*0.07, R*0.42
    d.rounded_rectangle([bx-rw/2, by-rh/2, bx+rw/2, by+rh/2], radius=8, fill=theme["base"]+(255,))
    for i in range(-5,6):
        d.rectangle([bx-3, by+i*rh/12-7, bx+3, by+i*rh/12+7], fill=(250,250,240,220))
    # apron
    d.rectangle([bx-R*0.22, by-R*0.10, bx-R*0.06, by+R*0.10], fill=tuple(int(c*0.9) for c in theme["base"])+(255,))
    # hangars
    for i in range(3):
        hx = bx - R*0.30
        hy = by - R*0.25 + i*R*0.11
        d.rounded_rectangle([hx, hy, hx+R*0.11, hy+R*0.07], radius=4, fill=theme["metal"]+(255,))
        d.line([hx+R*0.11, hy+2, hx+R*0.11, hy+R*0.07-2], fill=theme["accent"]+(210,), width=2)
    # control tower
    d.rectangle([bx+R*0.16, by-R*0.18, bx+R*0.20, by-R*0.02], fill=theme["base"]+(255,))
    d.rectangle([bx+R*0.145, by-R*0.22, bx+R*0.215, by-R*0.17], fill=theme["metal"]+(255,))
    # fuel tanks
    for i,(tx,ty,tr) in enumerate([(0.16,0.05,0.045),(0.22,0.11,0.035),(0.24,-0.01,0.05)]):
        x0=bx+R*tx; y0=by+R*ty; rr=R*tr
        d.ellipse([x0-rr,y0-rr,x0+rr,y0+rr], fill=tuple(int(c*0.85) for c in theme["metal"])+(255,))
        d.ellipse([x0-rr*0.65,y0-rr*0.65,x0+rr*0.65,y0+rr*0.65], outline=theme["hot"]+(160,), width=2)
    # Silos (red glow)
    silo_pos = [(-0.02,0.20),(0.08,0.22),(-0.12,0.30),(0.15,0.31),(-0.25,-0.08),(0.02,-0.25)]
    glow = Image.new("RGBA",(W,H),(0,0,0,0))
    gd = ImageDraw.Draw(glow)
    for i,(sx,sy) in enumerate(silo_pos[:theme["silos"]]):
        px,py = bx+R*sx, by+R*sy
        gd.ellipse([px-R*0.035,py-R*0.035,px+R*0.035,py+R*0.035], fill=theme["hot"]+(140,))
        d.ellipse([px-R*0.011,py-R*0.011,px+R*0.011,py+R*0.011], fill=(255,245,225,255))
    base.alpha_composite(glow.filter(ImageFilter.GaussianBlur(14)))
    d = ImageDraw.Draw(base)
    # perimeter guard towers
    for ang in [45,135,225,315]:
        a = math.radians(ang)
        px = bx + math.cos(a)*R*0.33; py = by + math.sin(a)*R*0.33*0.62
        d.rectangle([px-5,py-5,px+5,py+5], fill=theme["accent"]+(255,))
        d.ellipse([px-12,py-12,px+12,py+12], outline=theme["hot"]+(130,), width=2)
    # searchlight beams
    beams = Image.new("RGBA",(W,H),(0,0,0,0))
    bd = ImageDraw.Draw(beams)
    for side in [-1,1]:
        ox = bx+side*R*0.22; oy=by+R*0.12
        bd.polygon([(ox,oy),(ox+side*R*0.38, oy-R*0.54),(ox+side*R*0.52, oy-R*0.5)], fill=theme["accent"]+(24,))
    base.alpha_composite(beams.filter(ImageFilter.GaussianBlur(10)))
    # explosion plumes / smoke from a couple of silos for drama
    smoke = Image.new("RGBA",(W,H),(0,0,0,0))
    sd = ImageDraw.Draw(smoke)
    for i,(sx,sy) in enumerate(silo_pos[:2]):
        px,py = bx+R*sx, by+R*sy
        for k in range(10):
            rr = R*(0.012+k*0.012)
            a = max(0, 90-k*9)
            sd.ellipse([px-rr+(k*8), py-rr-(k*13), px+rr+(k*8), py+rr-(k*13)], fill=(30,26,24,a))
    base.alpha_composite(smoke.filter(ImageFilter.GaussianBlur(9)))
    # haze over horizon and vignette
    vig = Image.new("L",(W,H),0)
    vd = ImageDraw.Draw(vig)
    vd.ellipse([-W*0.2,-H*0.3,W*1.2,H*1.3], fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(W*0.12))
    dark = Image.new("RGBA",(W,H),(0,8,12,0)); dark.putalpha(ImageChops.invert(vig).point(lambda v:int(v*0.5)))
    base.alpha_composite(dark)
    draw_frame(base, ImageDraw.Draw(base), theme, W, H)
    # subtle scan lines
    scan = Image.new("RGBA",(W,H),(0,0,0,0)); scd=ImageDraw.Draw(scan)
    for y in range(0,H,4): scd.line([(0,y),(W,y)], fill=(0,0,0,16))
    base.alpha_composite(scan)
    return base.convert("RGB").resize((960,540), Image.LANCZOS)

def make_tile(W=2048, H=1152):
    theme = THEMES[0]
    img = gradient(W, H, (255,188,112), (20,46,71)).convert("RGBA")
    # sun
    sun = radial_glow(1200, (255,224,166), 230)
    img.alpha_composite(sun, (int(W*0.78)-600, int(H*0.05)-600))
    # sea
    sea = gradient(W, int(H*0.42), (23,111,122), (5,37,54))
    img.paste(sea, (0,int(H*0.58)))
    # distant mountains
    d = ImageDraw.Draw(img)
    for layer, col in [(0,(31,52,58,255)),(1,(25,38,43,255))]:
        pts=[(0,H*0.62)]
        rng=random.Random(100+layer)
        for i in range(14):
            x=W*i/13
            y=H*(0.50+rng.random()*0.09 - layer*0.005)
            pts.append((x,y))
        pts += [(W,H*0.62)]
        d.polygon(pts, fill=col)
    # base glow and explosions
    glow = Image.new("RGBA",(W,H),(0,0,0,0)); gd=ImageDraw.Draw(glow)
    bx,by = W*0.54, H*0.62
    gd.ellipse([bx-W*0.16,by-H*0.05,bx+W*0.16,by+H*0.04], fill=(255,150,55,130))
    gd.ellipse([W*0.35,H*0.55,W*0.48,H*0.65], fill=(255,120,40,180))
    gd.ellipse([W*0.70,H*0.52,W*0.83,H*0.63], fill=(255,100,30,160))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(40)))
    d = ImageDraw.Draw(img)
    # runway lights on island
    for i in range(9):
        x = bx-W*0.12+i*W*0.03
        d.line([(x,by+H*0.05),(x,by+H*0.10)], fill=(255,210,120,140), width=3)
    # smoke columns
    smoke = Image.new("RGBA",(W,H),(0,0,0,0)); sd=ImageDraw.Draw(smoke)
    for cx,cy,scale in [(W*0.38,H*0.55,1.0),(W*0.74,H*0.53,1.35)]:
        for k in range(16):
            rr=W*0.012*scale*(1+k*0.22)
            a=max(0,105-k*6)
            sd.ellipse([cx-rr-k*W*0.004,cy-rr-k*H*0.02,cx+rr-k*W*0.004,cy+rr-k*H*0.02], fill=(38,30,25,a))
    img.alpha_composite(smoke.filter(ImageFilter.GaussianBlur(18)))
    d = ImageDraw.Draw(img)
    # Apache silhouette, banked
    cx, cy = W*0.50, H*0.70
    s = W*0.115
    dark=(13,18,17,255); rim=(180,210,190,255)
    # fuselage
    fuse=[(cx-0.9*s,cy),(cx-0.35*s,cy-0.35*s),(cx+0.9*s,cy-0.18*s),(cx+1.4*s,cy+0.02*s),(cx+0.8*s,cy+0.24*s),(cx-0.5*s,cy+0.22*s)]
    d.polygon(fuse, fill=dark)
    # tail boom
    d.polygon([(cx-0.55*s,cy+0.02*s),(cx-2.6*s,cy+0.12*s),(cx-2.7*s,cy+0.22*s),(cx-0.45*s,cy+0.18*s)], fill=dark)
    d.polygon([(cx-2.6*s,cy+0.08*s),(cx-2.95*s,cy-0.25*s),(cx-2.72*s,cy-0.25*s),(cx-2.48*s,cy+0.1*s)], fill=dark)
    # rotor blur
    for i in range(3):
        d.arc([cx-2.8*s,cy-0.55*s,cx+2.8*s,cy+0.35*s], 200+i*8, 340-i*8, fill=(230,240,230,70), width=6)
    # mast and rotor hub
    d.line([(cx,cy-0.18*s),(cx,cy-0.55*s)], fill=dark, width=14)
    d.ellipse([cx-0.16*s,cy-0.62*s,cx+0.16*s,cy-0.46*s], fill=(20,26,24,255))
    # stub wings and rocket pods
    d.polygon([(cx-0.2*s,cy+0.02*s),(cx-1.5*s,cy-0.02*s),(cx-1.5*s,cy+0.12*s),(cx-0.1*s,cy+0.16*s)], fill=dark)
    d.polygon([(cx+0.2*s,cy+0.04*s),(cx+1.45*s,cy-0.02*s),(cx+1.48*s,cy+0.12*s),(cx+0.2*s,cy+0.16*s)], fill=dark)
    for side in [-1,1]:
        px=cx+side*1.25*s; py=cy+0.12*s
        d.rounded_rectangle([px-0.28*s,py-0.13*s,px+0.28*s,py+0.13*s], radius=8, fill=(24,28,26,255))
        d.ellipse([px-0.22*s,py-0.09*s,px+0.22*s,py+0.09*s], fill=(7,9,8,255))
    # cockpit canopy
    d.polygon([(cx+0.45*s,cy-0.13*s),(cx+0.95*s,cy-0.12*s),(cx+1.1*s,cy+0.03*s),(cx+0.55*s,cy+0.08*s)], fill=(36,72,74,255))
    d.line([(cx+0.45*s,cy-0.12*s),(cx+1.05*s,cy+0.02*s)], fill=(130,210,200,130), width=3)
    # chin gun
    d.rounded_rectangle([cx+0.9*s,cy+0.22*s,cx+1.18*s,cy+0.34*s], radius=6, fill=(20,24,22,255))
    d.line([(cx+1.12*s,cy+0.28*s),(cx+1.75*s,cy+0.36*s)], fill=(18,20,19,255), width=10)
    # muzzle flash
    flash=radial_glow(int(1.2*s),(255,190,90),255)
    img.alpha_composite(flash,(int(cx+1.6*s-0.6*s),int(cy+0.32*s-0.6*s)))
    # navigation lights
    d.ellipse([cx-1.45*s-3,cy+0.05*s-3,cx-1.45*s+3,cy+0.05*s+3], fill=(255,60,45,255))
    d.ellipse([cx+1.45*s-3,cy+0.05*s-3,cx+1.45*s+3,cy+0.05*s+3], fill=(50,255,90,255))
    # subtle rim highlight
    d.line(fuse+[fuse[0]], fill=rim, width=3)
    # title
    f1=font(FONT_COND, 120); f2=font(FONT_BOLD, 34); f3=font(FONT,26)
    title="APACHE STRIKE"
    tw=d.textlength(title,font=f1)
    d.text(((W-tw)/2, H*0.11), title, font=f1, fill=(240,255,245,245))
    sub="ISLAND SIEGE  /  FIVE FORTIFIED ATOLS"
    sw=d.textlength(sub,font=f2)
    d.text(((W-sw)/2, H*0.11+132), sub, font=f2, fill=(255,196,105,240))
    d.text((W*0.36,H*0.91), "AH-64D  //  TALON 01", font=f3, fill=(200,235,225,190))
    d.text((W*0.72,H*0.91), "COCKPIT VR  /  90 HZ", font=f3, fill=(200,235,225,190))
    # frame
    theme_frame=dict(theme); theme_frame["accent"]=(255,205,120)
    draw_frame(img, ImageDraw.Draw(img), theme_frame, W, H)
    # vignette
    vig=Image.new("L",(W,H),0); vd=ImageDraw.Draw(vig)
    vd.ellipse([-W*0.15,-H*0.3,W*1.15,H*1.3], fill=255)
    vig=vig.filter(ImageFilter.GaussianBlur(W*0.10))
    dark=Image.new("RGBA",(W,H),(0,5,8,0)); dark.putalpha(ImageChops.invert(vig).point(lambda v:int(v*0.55)))
    img.alpha_composite(dark)
    return img.convert("RGB").resize((1024,576), Image.LANCZOS)

if __name__ == "__main__":
    for theme in THEMES:
        make_map(theme).save(os.path.join(OUT_MAPS, theme["id"] + ".png"))
        print("wrote", theme["id"])
    make_tile().save(os.path.join(OUT_TILES, "apache.png"))
    print("wrote apache tile")
