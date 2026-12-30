"""Genera App/eito.ico: una tecla oscura con la marca EITO en oro. Requiere Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

def icon(size):
    n = 1024
    image = Image.new("RGBA", (n, n))
    draw = ImageDraw.Draw(image)
    # Luz del LED bajo la tecla, en los colores de la firma y de WASD.
    glow = Image.new("RGBA", (n, n))
    g = ImageDraw.Draw(glow)
    for x in range(40, n - 40):
        t = (x - 40) / (n - 80)
        a, b = ((255, 24, 46), (255, 189, 49)) if t < .5 else ((255, 189, 49), (0, 213, 255))
        f = t * 2 if t < .5 else t * 2 - 1
        g.line([(x, 60), (x, n - 20)], fill=tuple(round(p + (q - p) * f) for p, q in zip(a, b)) + (255,))
    mask = Image.new("L", (n, n))
    ImageDraw.Draw(mask).rounded_rectangle((40, 60, n - 40, n - 20), 200, fill=255)
    image.paste(glow, mask=mask)
    draw.rounded_rectangle((78, 30, n - 78, n - 118), 170, fill="#1d2027")
    if size > 24:
        draw.rounded_rectangle((140, 74, n - 140, n - 210), 130, fill="#282c35")
    k, ox, oy = (19, 208, 150) if size > 24 else (25, 112, 78)
    for shape in ("8 2 32 2 28 8 4 8", "4 12 25 12 21 18 0 18", "8 22 27 22 23 28 4 28"):
        v = [float(p) for p in shape.split()]
        draw.polygon([(ox + v[i] * k, oy + v[i + 1] * k) for i in range(0, 8, 2)], fill="#ffd352")
    return image.resize((size, size), Image.LANCZOS)

sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
frames = [icon(s) for s in sizes]
out = Path(__file__).resolve().parent.parent / "App" / "eito.ico"
frames[-1].save(out, format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])
print(out.name, out.stat().st_size)
