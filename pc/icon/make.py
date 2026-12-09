from PIL import Image, ImageDraw
import os
here = os.path.dirname(os.path.abspath(__file__))
S = 1024
g = Image.new("RGBA", (S, S))
dg = ImageDraw.Draw(g)
for y in range(S):
    t = y / S
    dg.line([(0, y), (S, y)], fill=(int(166 + (78 - 166) * t), int(224 + (143 - 224) * t), int(74 * (1 - t)), 255))
m = Image.new("L", (S, S), 0)
ImageDraw.Draw(m).rounded_rectangle([40, 40, S - 40, S - 40], radius=220, fill=255)
im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
im.paste(g, (0, 0), m)
d = ImageDraw.Draw(im)
# 프린터 몸통
d.rounded_rectangle([190, 380, 834, 700], radius=70, fill=(255, 255, 255, 255))
# 나오는 종이
d.rectangle([300, 180, 724, 400], fill=(255, 255, 255, 235))
for i, y in enumerate([230, 285, 340]):
    d.rounded_rectangle([340, y, 684 - i * 80, y + 22], radius=11, fill=(95, 168, 0, 255))
# 종이 나오는 틈
d.rounded_rectangle([280, 470, 744, 500], radius=15, fill=(78, 143, 0, 255))
# 블루투스 점
d.ellipse([700, 600, 760, 660], fill=(95, 168, 0, 255))
im.resize((256, 256), Image.LANCZOS).save(os.path.join(here, "huprint.png"))
im.save(os.path.join(here, "huprint.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
