#!/usr/bin/env python3
"""Icona di YA-PROP: il globo di YA-GT con la ionosfera e un salto del segnale (al posto del fumetto degli spot).
Uso: tools/icona.py  -> assets/ya-prop-512.png, ya-prop-256.png, ya-prop.ico (servono cairocffi e Pillow)."""
import io, math, os
import cairocffi as cairo
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'assets')
CX, CY, R, RI = 256, 312, 176, 256          # Terra e ionosfera, su una tela di 512


def rgb(h, a=1.0):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)) + (a,)


def pt(deg, r):
    t = math.radians(deg)
    return CX + r * math.sin(t), CY - r * math.cos(t)


def draw(n):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, n, n)
    c = cairo.Context(s)
    c.scale(n / 512, n / 512)
    small = n <= 48
    # Terra: lato del giorno e della notte, reticolo
    c.arc(CX, CY, R, 0, 2 * math.pi); c.set_source_rgba(*rgb('#1e293b')); c.fill()
    c.save()
    c.arc(CX, CY, R, 0, 2 * math.pi); c.clip()
    a = math.radians(-30)
    c.move_to(CX + 400 * math.sin(a), CY - 400 * math.cos(a)); c.line_to(CX - 400 * math.sin(a), CY + 400 * math.cos(a))
    c.line_to(CX - 600, CY + 400); c.line_to(CX - 600, CY - 400); c.close_path(); c.set_source_rgba(*rgb('#0f1623')); c.fill()
    c.set_source_rgba(*rgb('#93c5fd', 0.75 if small else 0.6)); c.set_line_width(9 if small else 5)
    for k in ((0,) if small else (-2, -1, 0, 1, 2)):
        c.move_to(CX - R, CY + k * 60); c.line_to(CX + R, CY + k * 60); c.stroke()
    c.move_to(CX, CY - R); c.line_to(CX, CY + R); c.stroke()
    for f in ((0.55,) if small else (0.36, 0.71)):
        c.save(); c.translate(CX, CY); c.scale(f, 1); c.arc(0, 0, R, 0, 2 * math.pi); c.restore(); c.stroke()
    c.restore()
    c.arc(CX, CY, R, 0, 2 * math.pi); c.set_source_rgba(*rgb('#1f6fd1')); c.set_line_width(22 if small else 12); c.stroke()
    # ionosfera
    c.set_line_cap(cairo.LINE_CAP_ROUND); c.set_line_join(cairo.LINE_JOIN_ROUND)
    c.arc(CX, CY, RI, math.radians(-90 - 58), math.radians(-90 + 58)); c.set_source_rgba(*rgb('#5fa8f5')); c.set_line_width(20 if small else 11); c.stroke()
    # un salto: dalla stazione (punto bianco) alla ionosfera e giù alla destinazione
    path = [pt(-52, R), pt(0, RI), pt(52, R)]
    for col, w in (('#ffffff', 46 if small else 34), ('#d97b00', 30 if small else 20)):
        c.move_to(*path[0])
        for p in path[1:]: c.line_to(*p)
        c.set_source_rgba(*rgb(col)); c.set_line_width(w); c.stroke()
    for p, col in ((path[0], '#ffffff'), (path[-1], '#d97b00')):
        c.arc(p[0], p[1], 25 if small else 21, 0, 2 * math.pi); c.set_source_rgba(*rgb('#ffffff')); c.fill_preserve()
        c.set_source_rgba(*rgb('#d97b00')); c.set_line_width(12 if small else 9); c.stroke()
        if col != '#ffffff':
            c.arc(p[0], p[1], 12, 0, 2 * math.pi); c.set_source_rgba(*rgb(col)); c.fill()
    b = io.BytesIO(); s.write_to_png(b); b.seek(0)
    return Image.open(b).convert('RGBA')


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    draw(512).save(os.path.join(OUT, 'ya-prop-512.png'))
    draw(256).save(os.path.join(OUT, 'ya-prop-256.png'))
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    imgs = [draw(n) for n in sizes]
    imgs[-1].save(os.path.join(OUT, 'ya-prop.ico'), sizes=[(n, n) for n in sizes], append_images=imgs[:-1])
    print('icone scritte in', os.path.normpath(OUT))
