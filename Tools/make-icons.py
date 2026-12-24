# アイコンのなかったツールのアイコンを作る。 使い方: py -3 make-icons.py <出力フォルダ> [名前…]
# <名前>.ico(9つの大きさ入り)と、確認用の <名前>.png(256x256)ができる。
import math
import sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024  # 大きく描いて縮める(輪郭がなめらかになる)
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
WHITE = (255, 255, 255, 255)


def tile(top, bottom):
    """上から下へ色が変わる、角の丸い土台"""
    strip = Image.new("RGBA", (1, S))
    for y in range(S):
        t = y / (S - 1)
        strip.putpixel((0, y), tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((24, 24, S - 24, S - 24), radius=210, fill=255)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    img.paste(strip.resize((S, S)), (0, 0), mask)
    return img


def layer(img, draw_fn, shadow=True):
    """絵を1枚重ねる。shadow なら、下にやわらかい影をつける"""
    top = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(top))
    if shadow:
        dark = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        dark.paste((0, 0, 0, 90), (0, 16), top.split()[3])
        img.alpha_composite(dark.filter(ImageFilter.GaussianBlur(16)))
    img.alpha_composite(top)


def line(d, points, width, fill):
    """端と角を丸くした太い線"""
    d.line(points, fill=fill, width=width, joint="curve")
    for x, y in points:
        d.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=fill)


def polar(cx, cy, r, degree):
    a = math.radians(degree)
    return cx + r * math.cos(a), cy + r * math.sin(a)


def picture(d, box, sky, hill, sun):
    """山と太陽の「写真」(白いふちつき)"""
    x1, y1, x2, y2 = box
    w, h = x2 - x1, y2 - y1
    d.rounded_rectangle(box, radius=int(w * .09), fill=WHITE)
    m = w * .07
    d.rounded_rectangle((x1 + m, y1 + m, x2 - m, y2 - m), radius=int(w * .05), fill=sky)
    r = w * .085
    d.ellipse((x1 + w * .68 - r, y1 + h * .32 - r, x1 + w * .68 + r, y1 + h * .32 + r), fill=sun)
    base = y2 - m
    d.polygon([(x1 + m, base), (x1 + m, y1 + h * .72), (x1 + w * .36, y1 + h * .40), (x1 + w * .60, y1 + h * .70),
               (x1 + w * .72, y1 + h * .58), (x2 - m, y1 + h * .78), (x2 - m, base)], fill=hill)


def magic_circle(d, cx, cy, r, color, width):
    """二重の円に、三角を2つ重ねた星"""
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=color, width=width)
    q = r * .80
    d.ellipse((cx - q, cy - q, cx + q, cy + q), outline=color, width=max(1, width // 2))
    for start in (-90, 90):
        p = [polar(cx, cy, q * .97, start + i * 120) for i in range(3)]
        line(d, p + [p[0]], int(width * .8), color)


def save(name, img, folder):
    img.resize((256, 256), Image.LANCZOS).save("%s/%s.ico" % (folder, name), format="ICO", sizes=[(s, s) for s in SIZES])


def run(icons):
    out = sys.argv[1]
    for name in sys.argv[2:] or icons:
        img = icons[name]()
        save(name, img, out)
        img.resize((256, 256), Image.LANCZOS).save("%s/%s.png" % (out, name))


def chat():
    img = tile((120, 220, 130), (32, 150, 96))

    def back(d):
        d.rounded_rectangle((330, 150, 900, 540), radius=130, fill=(255, 240, 150, 255))
        d.polygon([(720, 500), (860, 500), (850, 640)], fill=(255, 240, 150, 255))
    layer(img, back)

    def front(d):
        d.rounded_rectangle((120, 380, 720, 790), radius=140, fill=WHITE)
        d.polygon([(200, 740), (350, 760), (190, 900)], fill=WHITE)
        for x in (270, 420, 570):
            d.ellipse((x - 46, 540, x + 46, 632), fill=(32, 150, 96, 255))
    layer(img, front)
    return img


def color_convert():
    img = tile((64, 68, 92), (26, 28, 44))

    def wheel(d):
        colors = [(240, 80, 80), (250, 160, 60), (250, 220, 80), (110, 200, 100), (80, 180, 240), (110, 110, 230), (180, 90, 210), (240, 110, 170)]
        for i, c in enumerate(colors):
            d.pieslice((130, 130, 894, 894), i * 45 - 90, i * 45 - 44, fill=c + (255,))
    layer(img, wheel)

    def swap(d):
        d.ellipse((322, 322, 702, 702), fill=WHITE)
        ink = (44, 48, 70, 255)
        line(d, [(410, 464), (606, 464)], 38, ink)
        line(d, [(550, 408), (606, 464), (550, 520)], 38, ink)
        line(d, [(614, 572), (418, 572)], 38, ink)
        line(d, [(474, 516), (418, 572), (474, 628)], 38, ink)
    layer(img, swap)
    return img


def control_gallery():
    img = tile((120, 150, 250), (70, 70, 200))

    def parts(d):
        d.rounded_rectangle((130, 160, 894, 864), radius=60, fill=WHITE)
        blue, gray = (70, 100, 230, 255), (206, 212, 232, 255)
        d.rounded_rectangle((200, 240, 500, 390), radius=46, fill=blue)       # ボタン
        d.rounded_rectangle((570, 250, 700, 380), radius=30, fill=(60, 190, 130, 255))  # チェック
        line(d, [(604, 318), (630, 346), (670, 290)], 24, WHITE)
        d.ellipse((740, 262, 846, 368), outline=blue, width=26)               # 丸い選択
        d.ellipse((772, 294, 814, 336), fill=blue)
        d.rounded_rectangle((200, 500, 824, 536), radius=18, fill=gray)       # つまみ
        d.rounded_rectangle((200, 500, 540, 536), radius=18, fill=blue)
        d.ellipse((480, 458, 600, 578), fill=blue, outline=WHITE, width=16)
        d.rounded_rectangle((200, 650, 824, 780), radius=30, outline=gray, width=24)  # 選ぶ欄
        d.polygon([(700, 690), (790, 690), (745, 748)], fill=blue)
        d.rounded_rectangle((250, 698, 520, 732), radius=17, fill=gray)
    layer(img, parts)
    return img


def cub_notice():
    img = tile((255, 214, 90), (240, 150, 40))

    def paper(d):
        d.rounded_rectangle((210, 130, 814, 894), radius=50, fill=WHITE)
        d.rounded_rectangle((280, 330, 744, 380), radius=25, fill=(60, 110, 200, 255))
        for y, w in ((460, 744), (550, 744), (640, 620), (730, 690)):
            d.rounded_rectangle((280, y, w, y + 38), radius=19, fill=(200, 208, 224, 255))
    layer(img, paper)
    layer(img, lambda d: d.ellipse((442, 80, 582, 220), fill=(232, 70, 70, 255)))

    def bell(d):
        gold = (250, 176, 40, 255)
        d.ellipse((700, 820, 790, 910), fill=(190, 110, 20, 255))
        d.pieslice((590, 540, 900, 900), 180, 360, fill=gold)
        d.rectangle((590, 718, 900, 810), fill=gold)
        d.rounded_rectangle((540, 790, 950, 856), radius=33, fill=gold)
        d.ellipse((712, 500, 778, 566), fill=gold)
    layer(img, bell)
    return img


def rotate_scale():
    img = tile((190, 130, 250), (104, 60, 190))
    layer(img, lambda d: picture(d, (290, 330, 734, 720), (150, 210, 255, 255), (80, 170, 110, 255), (255, 214, 92, 255)))

    def arrows(d):
        d.arc((120, 120, 904, 904), 200, 340, fill=WHITE, width=62)
        d.arc((120, 120, 904, 904), 20, 160, fill=WHITE, width=62)
        for deg, turn in ((340, 1), (160, 1)):
            x, y = polar(512, 512, 361, deg)
            tip = polar(x, y, 130, deg + 90)
            a, b = polar(x, y, 105, deg), polar(x, y, 105, deg + 180)
            d.polygon([tip, a, b], fill=WHITE)
    layer(img, arrows)
    return img


def image_viewer():
    img = tile((110, 190, 250), (36, 104, 200))
    layer(img, lambda d: picture(d, (120, 200, 904, 824), (170, 224, 255, 255), (70, 170, 110, 255), (255, 206, 70, 255)))
    return img


def web_camera():
    img = tile((240, 110, 110), (170, 40, 70))

    def body(d):
        line(d, [(512, 700), (512, 830)], 90, (60, 60, 76, 255))
        d.rounded_rectangle((300, 800, 724, 890), radius=45, fill=(60, 60, 76, 255))
        d.ellipse((172, 110, 852, 790), fill=(248, 248, 252, 255))
        d.ellipse((282, 220, 742, 680), fill=(44, 46, 64, 255))
        d.ellipse((372, 310, 652, 590), fill=(80, 150, 230, 255))
        d.ellipse((430, 350, 520, 440), fill=(210, 236, 255, 255))
        d.ellipse((720, 190, 780, 250), fill=(70, 210, 110, 255))
    layer(img, body)
    return img


ICONS = {
    "ChotChotChat": chat,
    "ColorConvert": color_convert,
    "ControlGallery": control_gallery,
    "CubNotice": cub_notice,
    "ImageRotateScale": rotate_scale,
    "ImageViewer": image_viewer,
    "WebCamera": web_camera,
}

if __name__ == "__main__":
    run(ICONS)
