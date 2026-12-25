# アイコンのなかったツールのアイコンを作る。 使い方: py -3 make-icons.py <出力フォルダ> [名前…]
# <名前>.ico(9つの大きさ入り)と、確認用の <名前>.png(256x256)ができる。
import math
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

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

# ここから下は、部品サンプル(ComboBox など)のアイコン
INK = (40, 46, 70, 255)
GRAY = (200, 208, 224, 255)
RED, ORANGE, YELLOW = (232, 74, 74, 255), (250, 150, 50, 255), (255, 210, 80, 255)
GREEN, BLUE, PURPLE = (50, 180, 110, 255), (60, 120, 230, 255), (150, 90, 220, 255)


def art(top, bottom, *layers):
    """土台の色と、下から順に重ねる絵"""
    def make():
        img = tile(top, bottom)
        for fn in layers:
            layer(img, fn)
        return img
    return make


def text(d, x, y, s, size, fill, font="consolab.ttf"):
    """(x, y) を中心にした文字"""
    d.text((x, y), s, font=ImageFont.truetype(font, size), fill=fill, anchor="mm")


def box(d, x1, y1, x2, y2, fill, r=30, outline=None, width=0):
    d.rounded_rectangle((x1, y1, x2, y2), radius=r, fill=fill, outline=outline, width=width)


def window(d, x1, y1, x2, y2, bar=BLUE):
    """題名の帯がついた窓"""
    box(d, x1, y1, x2, y2, WHITE, 44)
    box(d, x1, y1, x2, y1 + 120, bar, 44)
    d.rectangle((x1, y1 + 70, x2, y1 + 120), fill=bar)
    for i in range(3):
        d.ellipse((x2 - 60 - i * 58, y1 + 42, x2 - 24 - i * 58, y1 + 78), fill=WHITE)


def paper(d, x1, y1, x2, y2, rows=0, color=GRAY):
    """文字の行が並んだ紙"""
    box(d, x1, y1, x2, y2, WHITE, 44)
    for i in range(rows):
        y = y1 + (y2 - y1) * (i + 1) / (rows + 1)
        box(d, x1 + 60, y - 18, x2 - (60 if i % 2 == 0 else 150), y + 18, color, 18)


def arrow(d, x1, y1, x2, y2, fill, width=60, head=110):
    """まっすぐな矢印"""
    a = math.degrees(math.atan2(y2 - y1, x2 - x1))
    line(d, [(x1, y1), polar(x2, y2, head, a + 180)], width, fill)
    d.polygon([(x2, y2), polar(x2, y2, head * 1.5, a + 150), polar(x2, y2, head * 1.5, a + 210)], fill=fill)


def gear(d, cx, cy, r, fill, hole):
    for i in range(8):
        line(d, [(cx, cy), polar(cx, cy, r, i * 45)], int(r * .36), fill)
    d.ellipse((cx - r * .78, cy - r * .78, cx + r * .78, cy + r * .78), fill=fill)
    d.ellipse((cx - r * .34, cy - r * .34, cx + r * .34, cy + r * .34), fill=hole)


def cells(d, x, y, w, h, gap, colors):
    """横一列のます目"""
    for i, c in enumerate(colors):
        box(d, x + i * (w + gap), y, x + i * (w + gap) + w, y + h, c, 22)


def tab_control(d):
    box(d, 130, 200, 380, 400, WHITE, 40)
    box(d, 400, 230, 630, 400, (190, 215, 250, 255), 40)
    box(d, 650, 230, 880, 400, (150, 190, 240, 255), 40)
    box(d, 130, 320, 894, 840, WHITE, 40)
    for i, w in enumerate((800, 640, 720)):
        box(d, 210, 430 + i * 120, w, 480 + i * 120, GRAY, 24)


def combo_box(d):
    box(d, 130, 200, 894, 390, WHITE, 44)
    box(d, 700, 200, 894, 390, GREEN, 44)
    d.polygon([(745, 260), (850, 260), (797, 340)], fill=WHITE)
    text(d, 320, 292, "abc", 150, INK)


def combo_list(d):
    paper(d, 130, 440, 894, 850, 3)


def data_grid(d):
    box(d, 120, 160, 904, 864, WHITE, 50)
    box(d, 120, 160, 904, 320, BLUE, 50)
    d.rectangle((120, 260, 904, 330), fill=BLUE)
    for y in (330, 508, 686):
        d.rectangle((120, y, 904, y + 16), fill=GRAY)
    for x in (380, 640):
        d.rectangle((x, 160, x + 16, 864), fill=GRAY)
    d.rectangle((396, 524, 640, 686), fill=YELLOW)


def dock_panel(d):
    box(d, 120, 130, 904, 290, YELLOW, 30)
    box(d, 120, 320, 330, 704, ORANGE, 30)
    box(d, 694, 320, 904, 704, GREEN, 30)
    box(d, 120, 734, 904, 894, BLUE, 30)
    box(d, 360, 320, 664, 704, WHITE, 30)


def lightning(d):
    d.polygon([(590, 100), (240, 570), (480, 570), (410, 924), (780, 420), (540, 420)], fill=YELLOW)


def grid(d):
    colors = (WHITE, YELLOW, (170, 220, 255, 255), GREEN, WHITE, ORANGE, (170, 220, 255, 255), RED, WHITE)
    for i in range(3):
        cells(d, 130, 130 + i * 264, 236, 236, 28, colors[i * 3:i * 3 + 3])


def list_box(d):
    box(d, 150, 130, 874, 894, WHITE, 50)
    box(d, 150, 400, 874, 580, BLUE, 0)
    for y, c in ((260, GRAY), (490, WHITE), (700, GRAY)):
        box(d, 230, y - 28, 740, y + 28, c, 28)


def list_view(d):
    box(d, 120, 130, 904, 894, WHITE, 50)
    for i, c in enumerate((RED, GREEN, BLUE)):
        y = 260 + i * 252
        box(d, 190, y - 80, 350, y + 80, c, 34)
        box(d, 410, y - 60, 820, y - 16, INK, 22)
        box(d, 410, y + 20, 700, y + 64, GRAY, 22)


def funnel(d):
    d.polygon([(440, 440), (944, 440), (764, 660), (764, 900), (620, 820), (620, 660)], fill=ORANGE)


def resource(d):
    d.polygon([(512, 120), (874, 300), (512, 480), (150, 300)], fill=YELLOW)
    d.polygon([(150, 340), (490, 510), (490, 910), (150, 730)], fill=ORANGE)
    d.polygon([(874, 340), (534, 510), (534, 910), (874, 730)], fill=RED)


def database(d):
    for y in (640, 440, 240):
        d.ellipse((190, y + 80, 834, y + 280), fill=(90, 160, 230, 255))
        d.rectangle((190, y, 834, y + 180), fill=(90, 160, 230, 255))
        d.ellipse((190, y - 100, 834, y + 100), fill=WHITE)


def floppy(d):
    box(d, 150, 150, 874, 874, BLUE, 70)
    box(d, 310, 150, 714, 400, GRAY, 20)
    box(d, 580, 190, 664, 360, INK, 14)
    box(d, 270, 520, 754, 874, WHITE, 20)


def restore(d):
    d.arc((380, 560, 640, 820), 300, 210, fill=GREEN, width=52)
    x, y = polar(510, 690, 104, 300)
    d.polygon([polar(x, y, 100, 205), polar(x, y, 86, 295), polar(x, y, 86, 115)], fill=GREEN)


def text_box(d):
    box(d, 110, 330, 914, 694, WHITE, 60, BLUE, 34)
    text(d, 400, 512, "Aa", 280, INK)
    line(d, [(660, 420), (660, 604)], 34, RED)


ICONS.update({
    "ComboBox": art((90, 190, 150), (30, 120, 100), combo_box, combo_list),
    "DataGrid": art((110, 140, 200), (50, 70, 140), data_grid),
    "DockPanel": art((90, 96, 130), (40, 44, 70), dock_panel),
    "Event": art((130, 110, 220), (70, 50, 160), lightning),
    "Grid": art((90, 110, 170), (40, 50, 110), grid),
    "ListBox": art((110, 190, 220), (40, 110, 160), list_box),
    "ListView": art((130, 140, 160), (70, 78, 100), list_view),
    "ListViewFilter": art((110, 150, 220), (50, 70, 160), list_view, funnel),
    "Resource": art((130, 170, 220), (60, 90, 160), resource),
    "SQLite": art((60, 110, 170), (20, 50, 100), database),
    "SaveRestore": art((150, 200, 240), (70, 120, 190), floppy, restore),
    "TabControl": art((90, 140, 220), (40, 70, 160), tab_control),
    "TextBox": art((130, 180, 230), (60, 100, 180), text_box),
})

if __name__ == "__main__":
    run(ICONS)
